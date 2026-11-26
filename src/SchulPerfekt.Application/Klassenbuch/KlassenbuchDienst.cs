using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Klassenbuch;

/// <summary>Zeile der Anwesenheitsliste: vorbelegt aus Erklärungen (R2), Hinweise ohne Details (Sperre, Foto nur mit Einwilligung).</summary>
public sealed record Erfassungszeile(Guid PersonId, string Name, Beobachtungsart? Beobachtung, int? Minuten, string? Vorbelegung, bool Besonderheit, bool FotoErlaubt);

public sealed record Erfassungsliste(Planstunde Stunde, IReadOnlyList<Erfassungszeile> Zeilen, Freigabe DarfErfassen, string? Arbeitsauftrag, Stundeneintrag? Eintrag,
    string? Hausaufgabe, bool ZweiErfassungen);

/// <summary>Abweichung bei der Erfassung („alle da“ plus Abweichungen, R1).</summary>
public sealed record Abweichung(Guid PersonId, Beobachtungsart Art, int? Minuten = null);

/// <summary>Fehlzeit einer Person in einer Stunde, berechnet (nie gespeichert).</summary>
public sealed record Fehlzeitzeile(Guid PersonId, DateOnly Datum, int Stunde, string Fach, Fehlzeitergebnis Ergebnis, string? Erklaerung);

/// <summary>Klassenbuch und Anwesenheit (FK-07): Beobachtungen der Lehrkraft, Erklärungen aus anderen Abläufen, Bewertung zur Laufzeit (F2).</summary>
public sealed class KlassenbuchDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, Schulregeln regeln, AufgabenDienst aufgaben)
{
    /// <summary>„Jetzt“: laufende oder nächste Stunde der Lehrkraft (inkl. Vertretungen).</summary>
    public async Task<Planstunde?> JetztAsync(CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var uhr = TimeOnly.FromDateTime(Schulzeit.Lokal(ausfuehrung.Jetzt));
        var eigene = (await plan.PersoenlichAsync(ausfuehrung.Person, heute, abbruch)).Where(s => s.HaltendePersonen.Contains(ausfuehrung.Person)).ToList();
        return eigene.FirstOrDefault(s => s.Beginn.AddMinutes(-15) <= uhr && uhr < s.Ende) ?? eigene.FirstOrDefault(s => s.Beginn > uhr);
    }

    /// <summary>Erfassungsberechtigung (R5): unterrichtend oder Vertretung in Stunde, Klassenleitung, Schulleitung; ab 15 min vorher, bis Folgetag ohne Grund.</summary>
    public async Task<Freigabe> DarfErfassenAsync(Planstunde s, string? grund, CancellationToken abbruch = default)
    {
        var bereich = new Gegenstandsbereich(ausfuehrung.Schule, s.Lerngruppen);
        var halteSie = s.HaltendePersonen.Contains(ausfuehrung.Person);
        var recht = halteSie ? Freigabe.Ja : await rechte.PruefenAsync(Taetigkeit.Erfassen, Datenkategorie.Anwesenheit, bereich, abbruch);
        if (!recht.Erlaubt)
        {
            return Freigabe.Nein("KEIN_RECHT", "Anwesenheit erfassen die Lehrkraft der Stunde, die Vertretung, die Klassenleitung und die Schulleitung.", "Lehrkraft der Stunde");
        }

        if (s.Entfaellt)
        {
            return Freigabe.Nein("ENTFALL", "Diese Stunde entfällt laut Vertretungsplan.");
        }

        var beginn = Schulzeit.AlsUtc(s.Datum, s.Beginn);
        if (ausfuehrung.Jetzt < beginn.AddMinutes(-15))
        {
            return Freigabe.Nein("ZU_FRUEH", $"Erfassen ist ab 15 Minuten vor Beginn möglich ({s.Beginn.AddMinutes(-15):HH\\:mm} Uhr).");
        }

        var tage = (await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.ErfassungOhneGrundTage, s.Datum, abbruch)).AlsZahl;
        if (ausfuehrung.Heute > s.Datum.AddDays(tage) && string.IsNullOrWhiteSpace(grund))
        {
            return Freigabe.Nein("GRUND_FEHLT", $"Anwesenheit kann nicht mehr ohne Grund geändert werden (älter als {tage} Tag).");
        }

        return Freigabe.Ja;
    }

    /// <summary>Erklärungen je Person, die eine Stunde abdecken (Krankmeldung, Beurlaubung, Befreiung, Veranstaltung, Entschuldigung).</summary>
    public async Task<Dictionary<Guid, List<(Erklaerung Erklaerung, string Text)>>> ErklaerungenAsync(IReadOnlyCollection<Guid> personen, DateOnly tag, int stunde,
        CancellationToken abbruch = default)
    {
        var e = personen.ToDictionary(p => p, _ => new List<(Erklaerung, string)>());
        var meldungen = await (from a in db.Q<Schuelerabwesenheit>().Where(a => personen.Contains(a.KindId))
                               join z in db.Gueltig<Schuelerabwesenheitszeitraum>(tag) on a.Id equals z.SchuelerabwesenheitId
                               join v in db.Q<Vorgang>() on a.GemeldetDurchId equals v.Id
                               select new { a.KindId, z.AbStunde, z.Art, v.Zeitpunkt }).ToListAsync(abbruch);
        foreach (var m in meldungen.Where(m => tag > DateOnly.MinValue && (m.AbStunde is null || stunde >= m.AbStunde)))
        {
            e[m.KindId].Add((new Erklaerung(Erklaerungsart.Krankmeldung, m.Zeitpunkt), m.Art == Schuelerabwesenheitsart.Krank ? "krank gemeldet" : "abwesend gemeldet"));
        }

        var urlaub = await (from a in db.Q<Beurlaubungsantrag>().Where(a => personen.Contains(a.KindId) && a.Von <= tag && a.Bis >= tag)
                            join d in db.Q<Beurlaubungsentscheidung>().Where(d => d.Genehmigt) on a.Id equals d.AntragId
                            select a.KindId).ToListAsync(abbruch);
        foreach (var k in urlaub)
        {
            e[k].Add((new Erklaerung(Erklaerungsart.Beurlaubung, DateTimeOffset.MinValue, true), "beurlaubt"));
        }

        foreach (var b in await db.Gueltig<Befreiung>(tag).Where(b => personen.Contains(b.KindId)).ToListAsync(abbruch))
        {
            e[b.KindId].Add((new Erklaerung(Erklaerungsart.Befreiung, DateTimeOffset.MinValue), $"befreit ({b.Art})"));
        }

        var fahrten = await (from t in db.Gueltig<Veranstaltungsteilnahme>(tag).Where(t => personen.Contains(t.PersonId))
                             join v in db.Q<SchulischeVeranstaltung>() on t.VeranstaltungId equals v.Id
                             where v.Von <= tag && v.Bis >= tag select new { t.PersonId, v.Bezeichnung }).ToListAsync(abbruch);
        foreach (var f in fahrten)
        {
            e[f.PersonId].Add((new Erklaerung(Erklaerungsart.SchulischeVeranstaltung, DateTimeOffset.MinValue), f.Bezeichnung));
        }

        var entschuldigungen = await (from x in db.Q<Entschuldigung>().Where(x => personen.Contains(x.KindId) && x.Von <= tag && x.Bis >= tag)
                                      join d in db.Q<Entschuldigungsentscheidung>() on x.Id equals d.EntschuldigungId into dj
                                      from d in dj.DefaultIfEmpty()
                                      join v in db.Q<Vorgang>() on x.VorgangId equals v.Id
                                      select new { x.KindId, x.Attest, Angenommen = d != null && d.Angenommen, v.Zeitpunkt }).ToListAsync(abbruch);
        foreach (var x in entschuldigungen)
        {
            e[x.KindId].Add((new Erklaerung(Erklaerungsart.Entschuldigung, x.Zeitpunkt, x.Angenommen, x.Attest), x.Angenommen ? "entschuldigt" : "Entschuldigung eingereicht"));
        }

        return e;
    }

    /// <summary>Letzte Beobachtung je Person und Stunde: je Person gilt die spätere Gerätezeit (R4).</summary>
    private async Task<Dictionary<(Guid Person, Guid Stunde), (Beobachtung B, DateTimeOffset Zeit)>> BeobachtungenAsync(IReadOnlyCollection<Guid> stunden, CancellationToken abbruch)
    {
        var zeilen = await (from e in db.Q<Anwesenheitserfassung>().Where(e => stunden.Contains(e.StundeninstanzId))
                            join b in db.Q<Beobachtung>() on e.Id equals b.ErfassungId
                            select new { e.StundeninstanzId, e.Geraetezeit, b }).ToListAsync(abbruch);
        return zeilen.GroupBy(z => (z.b.PersonId, z.StundeninstanzId)).ToDictionary(g => g.Key, g => g.OrderBy(z => z.Geraetezeit).Select(z => (z.b, z.Geraetezeit)).Last());
    }

    public async Task<Erfassungsliste> ListeAsync(Guid stundeninstanzId, DateOnly tag, CancellationToken abbruch = default)
    {
        var s = (await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch)).SingleOrDefault(x => x.StundeninstanzId == stundeninstanzId)
                ?? throw new FachlicherFehler("STUNDE_UNBEKANNT", "Diese Stunde gibt es im gültigen Plan nicht (mehr).");
        var darf = await DarfErfassenAsync(s, null, abbruch);
        var mitglieder = new List<Guid>();
        foreach (var g in s.Lerngruppen)
        {
            mitglieder.AddRange(await plan.MitgliederAsync(g, tag, abbruch));
        }

        mitglieder = mitglieder.Distinct().ToList();
        var namen = await verzeichnis.KurzAsync(mitglieder, tag, abbruch);
        var erklaerungen = await ErklaerungenAsync(mitglieder, tag, s.Stunde, abbruch);
        var beobachtungen = await BeobachtungenAsync([stundeninstanzId], abbruch);
        var sperren = await db.Gueltig<Sperre>(tag).Where(x => mitglieder.Contains(x.KindId)).Select(x => x.KindId).Distinct().ToListAsync(abbruch);
        var fotoArt = await db.Q<Merkmalart>().Where(m => m.Schluessel == "fotoeinwilligung").Select(m => m.Id).FirstOrDefaultAsync(abbruch);
        var foto = await db.Gueltig<Merkmal>(tag).Where(m => m.MerkmalartId == fotoArt && m.Wert == "ja" && mitglieder.Contains(m.PersonId)).Select(m => m.PersonId).ToListAsync(abbruch);
        var zeilen = mitglieder.Select(p =>
        {
            var b = beobachtungen.TryGetValue((p, stundeninstanzId), out var x) ? x.B : null;
            var erkl = erklaerungen[p].Select(e => e.Text).FirstOrDefault();
            return new Erfassungszeile(p, namen[p].Nachname + ", " + namen[p].Vorname, b?.Art, b?.Minuten, erkl, sperren.Contains(p), foto.Contains(p));
        }).OrderBy(z => z.Name, StringComparer.Create(new System.Globalization.CultureInfo("de-DE"), true)).ToList();
        var auftrag = await db.Q<Domain.Vertretung.Arbeitsauftrag>().Where(a => a.StundeninstanzId == stundeninstanzId).OrderByDescending(a => a.Id).Select(a => a.Text).FirstOrDefaultAsync(abbruch);
        var eintrag = await db.Q<Stundeneintrag>().Where(e => e.StundeninstanzId == stundeninstanzId).OrderByDescending(e => e.Id).FirstOrDefaultAsync(abbruch);
        var hausaufgabe = await db.Q<AufgabeAnLerngruppe>().Where(a => a.StundeninstanzId == stundeninstanzId).Select(a => a.Text).FirstOrDefaultAsync(abbruch);
        var anzahlErfassungen = await db.Q<Anwesenheitserfassung>().Where(e => e.StundeninstanzId == stundeninstanzId).Select(e => e.PersonId).Distinct().CountAsync(abbruch);
        return new(s, zeilen, darf, auftrag, eintrag, hausaufgabe, anzahlErfassungen > 1);
    }

    /// <summary>
    /// „Alle anderen da“: Erfassung mit Gerätezeit (offline möglich, R4). Wer laut Erklärung fehlt, aber beobachtet anwesend ist, bleibt
    /// erklärt; das Sekretariat bekommt einen Hinweis (R2). Ereignis „Anwesenheit erfasst“.
    /// </summary>
    public async Task<NaechsteSchritte> ErfassenAsync(Guid stundeninstanzId, DateOnly tag, IReadOnlyList<Abweichung> abweichungen, DateTimeOffset? geraetezeit = null,
        string? geraet = null, string? grund = null, CancellationToken abbruch = default)
    {
        var liste = await ListeAsync(stundeninstanzId, tag, abbruch);
        (await DarfErfassenAsync(liste.Stunde, grund, abbruch)).Sicherstellen();
        await plan.InstanzSicherstellenAsync(stundeninstanzId, tag, abbruch);
        var v = vorgaenge.Neu("Anwesenheit erfasst", Umkehrbarkeit.NurKorrigierbar, grund);
        var erfassung = new Anwesenheitserfassung { StundeninstanzId = stundeninstanzId, PersonId = ausfuehrung.Person, Geraet = geraet, Geraetezeit = geraetezeit ?? ausfuehrung.Jetzt,
            Eingangszeit = ausfuehrung.Jetzt, VorgangId = v.Id };
        db.Add(erfassung);
        var mitglieder = liste.Zeilen.Select(z => z.PersonId).ToHashSet();
        foreach (var z in liste.Zeilen)
        {
            var a = abweichungen.FirstOrDefault(x => x.PersonId == z.PersonId);
            // Grundannahme „alle anwesend“: gespeichert werden Abweichungen und Anwesende mit Vorbelegung (damit Hinweis entsteht).
            if (a is not null)
            {
                db.Add(new Beobachtung { ErfassungId = erfassung.Id, PersonId = z.PersonId, Art = a.Art, Minuten = a.Minuten });
            }
            else
            {
                db.Add(new Beobachtung { ErfassungId = erfassung.Id, PersonId = z.PersonId, Art = Beobachtungsart.Anwesend });
                if (z.Vorbelegung is "krank gemeldet" or "abwesend gemeldet")
                {
                    // NFA-21: Beobachtung geht vor Datenstand; der Widerspruch wird angezeigt und an Sekretariat, Klassenleitung und Eltern gemeldet
                    var text = $"{(z.Vorbelegung == "krank gemeldet" ? "Krank" : "Abwesend")} gemeldet, aber anwesend ab {liste.Stunde.Stunde}. Std. ({liste.Stunde.Lerngruppentext})";
                    if (await aufgaben.AnlegenAsync(v, Aufgabenregeln.KrankmeldungPruefen, $"KrankAnwesend:{tag:yyyy-MM-dd}:{z.PersonId:N}", "Person", z.PersonId,
                            Rolle.Sekretariat, null, text, ausfuehrung.Jetzt.AddHours(2), $"personen/{z.PersonId}", abbruch: abbruch) is not null)
                    {
                        var klasse = (await verzeichnis.KurzAsync(z.PersonId, tag, abbruch)).KlasseId;
                        await aufgaben.AnlegenAsync(v, Aufgabenregeln.KrankmeldungPruefen, $"KrankAnwesendKL:{tag:yyyy-MM-dd}:{z.PersonId:N}", "Person", z.PersonId,
                            Rolle.Klassenleitung, klasse, text, ausfuehrung.Jetzt.AddHours(4), $"personen/{z.PersonId}", abbruch: abbruch);
                        vorgaenge.Ereignis(v, Ereignisarten.AnwesenheitWiderspruch, "Person", z.PersonId, tag);
                    }
                }
            }
        }

        foreach (var a in abweichungen.Where(a => !mitglieder.Contains(a.PersonId)))
        {
            throw new FachlicherFehler("NICHT_IN_LERNGRUPPE", "Eine Abweichung betrifft eine Person, die nicht in der Lerngruppe ist.");
        }

        vorgaenge.Bezug(v, "Stundeninstanz", stundeninstanzId);
        vorgaenge.Ereignis(v, Ereignisarten.AnwesenheitErfasst, "Stundeninstanz", stundeninstanzId, tag);
        await db.SaveChangesAsync(abbruch);
        var fehlend = abweichungen.Count(a => a.Art == Beobachtungsart.Abwesend);
        return NaechsteSchritte.Mit(fehlend == 0 ? "Alle da – gespeichert." : $"Gespeichert: {fehlend} fehlen.",
            new Folgeschritt("Thema und Hausaufgabe eintragen", $"klassenbuch/stunde/{stundeninstanzId}?tag={tag:yyyy-MM-dd}#eintrag", true),
            new Folgeschritt("Material hochladen", $"klassenbuch/stunde/{stundeninstanzId}?tag={tag:yyyy-MM-dd}#material"));
    }

    /// <summary>Stundeneintrag mit Thema; Hausaufgabe als eigener Gegenstand „Aufgabe an Lerngruppe“ (R8). Korrektur = neuer Eintrag mit Grund.</summary>
    public async Task<NaechsteSchritte> EintragAsync(Guid stundeninstanzId, DateOnly tag, string thema, string? material, string? hausaufgabe, DateOnly? frist, string? grund,
        CancellationToken abbruch = default)
    {
        var liste = await ListeAsync(stundeninstanzId, tag, abbruch);
        (await DarfErfassenAsync(liste.Stunde, grund ?? (liste.Eintrag is null ? null : "Korrektur"), abbruch)).Sicherstellen();
        await plan.InstanzSicherstellenAsync(stundeninstanzId, tag, abbruch);
        var v = vorgaenge.Neu(liste.Eintrag is null ? "Stundeneintrag" : "Stundeneintrag korrigiert", Umkehrbarkeit.NurKorrigierbar, grund);
        db.Add(new Stundeneintrag { StundeninstanzId = stundeninstanzId, Thema = thema, Material = material, PersonId = ausfuehrung.Person, VorgangId = v.Id, KorrigiertId = liste.Eintrag?.Id });
        if (!string.IsNullOrWhiteSpace(hausaufgabe))
        {
            foreach (var g in liste.Stunde.Lerngruppen)
            {
                db.Add(new AufgabeAnLerngruppe { LerngruppeId = g, StundeninstanzId = stundeninstanzId, Art = Aufgabenart.Hausaufgabe, Text = hausaufgabe, Frist = frist, VorgangId = v.Id });
            }
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Eintrag gespeichert.", new Folgeschritt("Zur nächsten Stunde", "klassenbuch", true));
    }

    // ---------- Fehlzeiten (berechnet) ----------

    /// <summary>Fehlzeiten einer Person im Zeitraum, berechnet nach FK-07 „Bewertung einer Fehlzeit“ mit Schulregeln (E1).</summary>
    public async Task<IReadOnlyList<Fehlzeitzeile>> FehlzeitenAsync(Guid personId, DateOnly von, DateOnly bis, CancellationToken abbruch = default)
    {
        var klasse = (await verzeichnis.KlassenAsync([personId], bis, abbruch)).GetValueOrDefault(personId).Id;
        var bereich = new Gegenstandsbereich(ausfuehrung.Schule, klasse == Guid.Empty ? null : [klasse], personId);
        var darfGruende = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Fehlzeitgruende, bereich, abbruch)).Erlaubt;
        if (!darfGruende)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Anwesenheit, bereich, abbruch);
        }

        var regelwerte = new Bewertungsregeln(
            (await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.KrankmeldungEntschuldigt, bis, abbruch)).AlsJaNein,
            (await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.EntschuldigungsfristTage, bis, abbruch)).AlsZahl,
            (await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.AttestAbTag, bis, abbruch)).AlsZahl);
        var zeilen = new List<Fehlzeitzeile>();
        var gruppen = await plan.LerngruppenVonAsync(personId, bis, abbruch);
        var krankTage = 0;
        for (var tag = von; tag <= bis && tag <= ausfuehrung.Heute; tag = tag.AddDays(1))
        {
            var stunden = (await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch)).Where(s => s.Lerngruppen.Any(gruppen.Contains) && !s.Entfaellt).ToList();
            if (stunden.Count == 0)
            {
                continue;
            }

            var beobachtungen = await BeobachtungenAsync(stunden.Select(s => s.StundeninstanzId).ToList(), abbruch);
            var tagFehlt = false;
            foreach (var s in stunden)
            {
                var erkl = (await ErklaerungenAsync([personId], tag, s.Stunde, abbruch))[personId];
                var beob = beobachtungen.TryGetValue((personId, s.StundeninstanzId), out var b) ? (Beobachtungswert?)(int)b.B.Art : null;
                var beginn = Schulzeit.AlsUtc(tag, s.Beginn);
                var tagNr = krankTage + (erkl.Any(e => e.Erklaerung.Art == Erklaerungsart.Krankmeldung) ? 1 : 0);
                var ergebnis = Fehlzeitregel.Bewerten(beob, erkl.Select(e => e.Erklaerung).ToList(), beginn, Math.Max(1, tagNr),
                    Schulzeit.AlsUtc(tag.AddDays(regelwerte.EntschuldigungsfristTage + 1), TimeOnly.MinValue), ausfuehrung.Jetzt, regelwerte);
                if (ergebnis.IstFehlzeit || ergebnis.Bewertung is Fehlzeitbewertung.SchulischVeranlasst)
                {
                    tagFehlt = true;
                    zeilen.Add(new(personId, tag, s.Stunde, s.Fach, darfGruende ? ergebnis : ergebnis with { Begruendung = ergebnis.Bewertung.ToString() },
                        darfGruende ? erkl.Select(e => e.Text).FirstOrDefault() : null));
                }
            }

            krankTage = tagFehlt ? krankTage + 1 : 0;
        }

        return zeilen;
    }

    // ---------- Entschuldigung (UC-505) ----------

    public async Task<NaechsteSchritte> EntschuldigungEinreichenAsync(Guid kindId, DateOnly von, DateOnly bis, bool attest, string? bemerkung, CancellationToken abbruch = default)
    {
        var familie = new Familienmodell(db);
        var (darf, grund) = await familie.DarfAsync(ausfuehrung.Person, kindId, Befugnis.Krankmeldung, ausfuehrung.Heute, abbruch);
        if (!darf && !await rechte.HatRolleAsync(Rolle.Sekretariat, Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEINE_BEFUGNIS", $"Entschuldigung nicht möglich: {grund}. Bitte wenden Sie sich an das Sekretariat.");
        }

        var v = vorgaenge.Neu("Entschuldigung eingereicht");
        var e = new Entschuldigung { SchuleId = ausfuehrung.Schule, KindId = kindId, Von = von, Bis = bis, Attest = attest, Bemerkung = bemerkung, VorgangId = v.Id };
        db.Add(e);
        var klasse = (await verzeichnis.KlassenAsync([kindId], von, abbruch)).GetValueOrDefault(kindId);
        await aufgaben.AnlegenAsync(v, Aufgabenregeln.EntschuldigungPruefen, $"Entschuldigung:{e.Id:N}", "Entschuldigung", e.Id, Rolle.Klassenleitung, klasse.Id == Guid.Empty ? null : klasse.Id,
            $"Entschuldigung prüfen ({klasse.Name}, {von:dd.MM.}–{bis:dd.MM.})", ausfuehrung.Jetzt.AddDays(3), "klassenbuch/entschuldigungen", abbruch: abbruch);
        vorgaenge.Ereignis(v, Ereignisarten.EntschuldigungEingereicht, "Entschuldigung", e.Id, von);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Entschuldigung eingereicht. Die Klassenleitung prüft sie.", new Folgeschritt("Zur Übersicht", "app/", true));
    }

    public async Task<IReadOnlyList<(Entschuldigung E, string Name, string? Klasse)>> OffeneEntschuldigungenAsync(CancellationToken abbruch = default)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var klassen = rollen.Where(r => r.Rolle == Rolle.Klassenleitung).SelectMany(r => r.Bereich).ToHashSet();
        var alleKlassen = rollen.Any(r => r.Rolle == Rolle.Schulleitung);
        var entschieden = db.Q<Entschuldigungsentscheidung>().Select(d => d.EntschuldigungId);
        var offen = await db.Q<Entschuldigung>().Where(e => e.SchuleId == ausfuehrung.Schule && !entschieden.Contains(e.Id)).ToListAsync(abbruch);
        var kurz = await verzeichnis.KurzAsync(offen.Select(o => o.KindId), ausfuehrung.Heute, abbruch);
        return offen.Where(o => alleKlassen || (kurz[o.KindId].KlasseId is { } k && klassen.Contains(k)))
            .Select(o => (o, kurz[o.KindId].Anzeigename, kurz[o.KindId].Klasse)).ToList();
    }

    public async Task<NaechsteSchritte> EntschuldigungEntscheidenAsync(Guid entschuldigungId, bool annehmen, string? grund, CancellationToken abbruch = default)
    {
        var e = await db.Q<Entschuldigung>().SingleAsync(x => x.Id == entschuldigungId, abbruch);
        var klasse = (await verzeichnis.KlassenAsync([e.KindId], e.Von, abbruch)).GetValueOrDefault(e.KindId).Id;
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Fehlzeitgruende, new Gegenstandsbereich(ausfuehrung.Schule, [klasse], e.KindId), abbruch);
        if (!annehmen && string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("GRUND_FEHLT", "Bitte begründen, warum die Entschuldigung abgelehnt wird.");
        }

        var v = vorgaenge.Neu(annehmen ? "Entschuldigung angenommen" : "Entschuldigung abgelehnt", Umkehrbarkeit.Umkehrbar, grund);
        db.Add(new Entschuldigungsentscheidung { EntschuldigungId = e.Id, Angenommen = annehmen, VorgangId = v.Id });
        await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.EntschuldigungPruefen, e.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(annehmen ? "Entschuldigung angenommen." : "Entschuldigung abgelehnt.", new Folgeschritt("Nächste Entschuldigung", "klassenbuch/entschuldigungen", true));
    }

    // ---------- Klassenbuchkontrolle (UC-508) ----------

    public async Task<(int Stunden, int OhneEintrag, int OhneAnwesenheit, bool Abgezeichnet)> KontrolleAsync(Guid klasseId, DateOnly wochenbeginn, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Klassenbuch, new Gegenstandsbereich(ausfuehrung.Schule, [klasseId]), abbruch);
        var stunden = new List<Planstunde>();
        for (var i = 0; i < 5; i++)
        {
            var tag = wochenbeginn.AddDays(i);
            if (tag > ausfuehrung.Heute)
            {
                break;
            }

            stunden.AddRange((await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch)).Where(s => s.Lerngruppen.Contains(klasseId) && !s.Entfaellt
                                                                                                      && Schulzeit.AlsUtc(tag, s.Ende) < ausfuehrung.Jetzt));
        }

        var ids = stunden.Select(s => s.StundeninstanzId).ToList();
        var mitEintrag = await db.Q<Stundeneintrag>().Where(e => ids.Contains(e.StundeninstanzId)).Select(e => e.StundeninstanzId).Distinct().CountAsync(abbruch);
        var mitAnwesenheit = await db.Q<Anwesenheitserfassung>().Where(e => ids.Contains(e.StundeninstanzId)).Select(e => e.StundeninstanzId).Distinct().CountAsync(abbruch);
        var ab = await db.Q<Abzeichnung>().AnyAsync(a => a.KlasseId == klasseId && a.Wochenbeginn == wochenbeginn, abbruch);
        return (stunden.Count, stunden.Count - mitEintrag, stunden.Count - mitAnwesenheit, ab);
    }

    public async Task<NaechsteSchritte> AbzeichnenAsync(Guid klasseId, DateOnly wochenbeginn, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Klassenbuch, new Gegenstandsbereich(ausfuehrung.Schule, [klasseId]), abbruch);
        var v = vorgaenge.Neu("Klassenbuch abgezeichnet");
        db.Add(new Abzeichnung { KlasseId = klasseId, Wochenbeginn = wochenbeginn, PersonId = ausfuehrung.Person, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Woche ab {wochenbeginn:dd.MM.} abgezeichnet.", new Folgeschritt("Was als Nächstes?", "", true));
    }

    // ---------- Stunden ohne Eintrag (für „Was als Nächstes?“) ----------

    public async Task<IReadOnlyList<Planstunde>> OhneAnwesenheitAsync(int tageZurueck = 4, CancellationToken abbruch = default)
    {
        var liste = new List<Planstunde>();
        for (var i = 0; i <= tageZurueck; i++)
        {
            var tag = ausfuehrung.Heute.AddDays(-i);
            var eigene = (await plan.PersoenlichAsync(ausfuehrung.Person, tag, abbruch)).Where(s => s.HaltendePersonen.Contains(ausfuehrung.Person)
                                                                                                   && Schulzeit.AlsUtc(tag, s.Ende) < ausfuehrung.Jetzt).ToList();
            var ids = eigene.Select(s => s.StundeninstanzId).ToList();
            var erfasst = await db.Q<Anwesenheitserfassung>().Where(e => ids.Contains(e.StundeninstanzId)).Select(e => e.StundeninstanzId).ToListAsync(abbruch);
            liste.AddRange(eigene.Where(s => !erfasst.Contains(s.StundeninstanzId)));
        }

        return liste;
    }
}
