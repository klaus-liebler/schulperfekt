using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Fachregeln;
using Bestaetigungsregel = SchulPerfekt.Domain.Kommunikation.Bestaetigungsregel;

namespace SchulPerfekt.Application.Kommunikation;

public sealed record Kindzeile(Guid KindId, string Name, string? Klasse, Guid SchuleId, string Schule);

public sealed record Meldungszeile(Guid Id, Guid KindId, string Kind, string? Klasse, string Zeitraum, string Art, string? Bemerkung, string GemeldetUm, bool Kenntnis, bool Zurueckziehbar);

/// <summary>Vorschau eines Versands (FK-00 R11): Kinder, Haushalte, Empfänger je Kanal, Familien ohne Portal, Kinder ohne zustellbare Person.</summary>
public sealed record Versandvorschau(int Kinder, int Haushalte, int Empfaenger, int Portal, int Mail, int Papier, IReadOnlyList<string> NichtZustellbar);

/// <summary>Bestätigungsstand je Kind (berechnet, R6) mit den Antworten.</summary>
public sealed record Standzeile(Guid KindId, string Kind, string? Klasse, Bestaetigungsstand Stand, IReadOnlyList<string> Antworten);

public sealed record Nachrichtzeile(Nachricht Nachricht, int Kinder, int Erfuellt, int Offen, int Lesequote, string An = "");

/// <summary>Krankmeldung, Beurlaubung, Nachrichten mit Bestätigung, Einwilligungen, Kontaktänderung (FK-08).</summary>
public sealed class KommunikationDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Familienmodell familie,
    Personenverzeichnis verzeichnis, Schulregeln regeln, AufgabenDienst aufgaben, Postausgang postausgang, Signaturdienst signatur, Dokumentdienst dokumente,
    StundenplanDienst plan, Briefdarstellung darstellung)
{
    // ---------- Kinder der angemeldeten Person ----------

    /// <summary>Kinder, für die die Person eine Befugnis hat, über alle Schulen der Installation (FA-216).</summary>
    public async Task<IReadOnlyList<Kindzeile>> MeineKinderAsync(Befugnis befugnis = Befugnis.Auskunft, CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var kinder = await familie.KinderVonAsync(ausfuehrung.Person, befugnis, tag, abbruch);
        var kurz = await verzeichnis.KurzAsync(kinder, tag, abbruch);
        var schulen = await (from z in db.Gueltig<Zugehoerigkeit>(tag).Where(z => kinder.Contains(z.PersonId) && z.Art == Zugehoerigkeitsart.Schueler)
                             join a in db.Gueltig<Domain.Mandanten.Schulangaben>(tag) on z.SchuleId equals a.SchuleId
                             select new { z.PersonId, z.SchuleId, a.Name }).ToListAsync(abbruch);
        return schulen.Select(s => new Kindzeile(s.PersonId, kurz[s.PersonId].Anzeigename, kurz[s.PersonId].Klasse, s.SchuleId, s.Name)).ToList();
    }

    // ---------- Krankmeldung (UC-801) ----------

    /// <summary>Kind krankmelden in höchstens drei Schritten (wer, wann, absenden). R1: Befugnis Krankmeldung; Sekretariat erfasst für Eltern (Telefon).</summary>
    public async Task<NaechsteSchritte> KrankmeldenAsync(IReadOnlyList<Guid> kinder, DateOnly von, DateOnly bis, int? abStunde, string? bemerkung,
        Schuelerabwesenheitsart art = Schuelerabwesenheitsart.Krank, CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var verwaltung = await rechte.HatRolleAsync(Rolle.Sekretariat, Rolle.Schulleitung);
        if (verwaltung && ausfuehrung.Kanal == Kanal.Verwaltung)
        {
            ausfuehrung.Kanal = Kanal.Telefon;
        }

        var gemeldet = new List<string>();
        foreach (var kind in kinder)
        {
            var (darf, grund) = await familie.DarfAsync(ausfuehrung.Person, kind, Befugnis.Krankmeldung, tag, abbruch);
            if (!darf && !verwaltung)
            {
                var name = await verzeichnis.NameAsync(kind, tag, abbruch);
                throw new FachlicherFehler("KEINE_BEFUGNIS", $"Kind kann nicht krankgemeldet werden: Sie haben für {name} keine Befugnis zur Krankmeldung. Bitte wenden Sie sich an das Sekretariat.");
            }

            // je Schule eine Meldung (Kind an mehreren Schulen der Installation)
            var schulen = await db.Gueltig<Zugehoerigkeit>(von).Where(z => z.PersonId == kind && z.Art == Zugehoerigkeitsart.Schueler).Select(z => z.SchuleId).ToListAsync(abbruch);
            foreach (var schule in schulen)
            {
                var v = vorgaenge.Neu("Krankmeldung erfasst", Umkehrbarkeit.Umkehrbar, schuleId: schule);
                var m = new Schuelerabwesenheit { SchuleId = schule, KindId = kind, GemeldetDurchId = v.Id };
                db.Add(m);
                db.Add(Zeitachse.Erfassen(new Schuelerabwesenheitszeitraum { SchuelerabwesenheitId = m.Id, Art = art, AbStunde = abStunde, Bemerkung = bemerkung }, von, bis.AddDays(1), v));
                vorgaenge.Bezug(v, "Person", kind);
                vorgaenge.Ereignis(v, Ereignisarten.SchuelerabwesenheitGemeldet, "Schuelerabwesenheit", m.Id, von);
                // eine offene Nachfrage-Aufgabe schließt sich, sobald eine Erklärung eingeht (FK-07 R6, FK-09)
                await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.UnerklaertesFehlen, kind, abbruch);
            }

            gemeldet.Add(await verzeichnis.NameAsync(kind, tag, abbruch));
        }

        await db.SaveChangesAsync(abbruch);
        var uhr = Schulzeit.Lokal(ausfuehrung.Jetzt);
        var genuegt = (await regeln.WertAsync(ausfuehrung.SchuleId ?? (await MeineKinderAsync(abbruch: abbruch)).Select(k => k.SchuleId).FirstOrDefault(),
            Regelschluessel.KrankmeldungEntschuldigt, tag, abbruch)).AlsJaNein;
        return NaechsteSchritte.Mit($"Krankmeldung für {string.Join(", ", gemeldet)} ist eingegangen ({uhr:HH:mm} Uhr). Gute Besserung!" +
                                    (genuegt ? " Eine Entschuldigung ist nicht nötig, wenn die Meldung vor Unterrichtsbeginn vorlag." : ""),
            new Folgeschritt("Zur Startseite", "app/", true), new Folgeschritt("Krankmeldung verlängern", "app/krankmeldung"));
    }

    /// <summary>Verlängern oder früher gesund (R3): Änderung des Zeitraums; zurückziehen nur bis zur ersten betroffenen Stunde.</summary>
    public async Task<NaechsteSchritte> MeldungAendernAsync(Guid meldungId, DateOnly? neuesBis, bool zurueckziehen, CancellationToken abbruch = default)
    {
        var m = await db.Q<Schuelerabwesenheit>().SingleAsync(x => x.Id == meldungId, abbruch);
        var (darf, _) = await familie.DarfAsync(ausfuehrung.Person, m.KindId, Befugnis.Krankmeldung, ausfuehrung.Heute, abbruch);
        if (!darf && !await rechte.HatRolleAsync(Rolle.Sekretariat, Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEINE_BEFUGNIS", "Keine Befugnis zur Krankmeldung für dieses Kind.");
        }

        var alle = await db.Q<Schuelerabwesenheitszeitraum>().Where(z => z.SchuelerabwesenheitId == meldungId).ToListAsync(abbruch);
        var aktuell = alle.Single(z => z.IstAktuell);
        Vorgang v;
        if (zurueckziehen)
        {
            if (!await ZurueckziehbarAsync(m, aktuell, abbruch))
            {
                throw new FachlicherFehler("SCHON_BEGONNEN", "Zurückziehen ist nur möglich, bis die erste betroffene Stunde begonnen hat. Bitte stattdessen „früher gesund“ wählen.");
            }

            v = vorgaenge.Neu("Krankmeldung zurückgezogen", Umkehrbarkeit.Umkehrbar, "zurückgezogen", m.SchuleId);
            db.Anwenden(Zeitachse.Setzen<Schuelerabwesenheitszeitraum>(alle, null, aktuell.GueltigVon, aktuell.GueltigBis, v, Erfassungsart.Korrektur));
        }
        else
        {
            v = vorgaenge.Neu("Krankmeldung geändert", Umkehrbarkeit.Umkehrbar, $"bis {neuesBis:dd.MM.yyyy}", m.SchuleId);
            db.Anwenden(Zeitachse.Setzen(alle, new Schuelerabwesenheitszeitraum { SchuelerabwesenheitId = meldungId, Art = aktuell.Art, AbStunde = aktuell.AbStunde, Bemerkung = aktuell.Bemerkung },
                aktuell.GueltigVon, neuesBis!.Value.AddDays(1), v, Erfassungsart.Korrektur));
        }

        vorgaenge.Ereignis(v, Ereignisarten.SchuelerabwesenheitGeaendert, "Schuelerabwesenheit", meldungId, aktuell.GueltigVon);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(zurueckziehen ? "Krankmeldung zurückgezogen." : $"Krankmeldung gilt bis {neuesBis:dd.MM.yyyy}.", new Folgeschritt("Zur Startseite", "app/", true));
    }

    private async Task<bool> ZurueckziehbarAsync(Schuelerabwesenheit m, Schuelerabwesenheitszeitraum z, CancellationToken abbruch)
    {
        var zeiten = await plan.ZeitfensterAsync(m.SchuleId, z.GueltigVon, abbruch);
        var erste = zeiten.GetValueOrDefault(z.AbStunde ?? 1).Beginn;
        return ausfuehrung.Jetzt < Schulzeit.AlsUtc(z.GueltigVon, erste == default ? new TimeOnly(8, 0) : erste);
    }

    /// <summary>Meldungen des Tages für Sekretariat, Klassenleitung (eigene Klassen) und Eltern (eigene Kinder) mit Kenntnisnahme (FA-818).</summary>
    public async Task<IReadOnlyList<Meldungszeile>> MeldungenAsync(DateOnly tag, bool nurEigeneKinder, CancellationToken abbruch = default)
    {
        var zeilen = await (from m in db.Q<Schuelerabwesenheit>()
                            join z in db.Gueltig<Schuelerabwesenheitszeitraum>(tag) on m.Id equals z.SchuelerabwesenheitId
                            join v in db.Q<Vorgang>() on m.GemeldetDurchId equals v.Id
                            select new { m, z, v.Zeitpunkt }).ToListAsync(abbruch);
        IReadOnlyCollection<Guid> sichtbar;
        if (nurEigeneKinder)
        {
            sichtbar = await familie.KinderVonAsync(ausfuehrung.Person, Befugnis.Auskunft, tag, abbruch);
        }
        else
        {
            zeilen = zeilen.Where(z => z.m.SchuleId == ausfuehrung.Schule).ToList();
            var rollen = await rechte.EigeneRollenAsync(abbruch);
            var kl = rollen.Where(r => r.Rolle == Rolle.Klassenleitung).SelectMany(r => r.Bereich).ToHashSet();
            var alle = rollen.Any(r => r.Rolle is Rolle.Sekretariat or Rolle.Schulleitung);
            var klassen = await verzeichnis.KlassenAsync(zeilen.Select(z => z.m.KindId).ToList(), tag, abbruch);
            sichtbar = zeilen.Select(z => z.m.KindId).Where(k => alle || (klassen.TryGetValue(k, out var x) && kl.Contains(x.Id))).ToHashSet();
        }

        var kurz = await verzeichnis.KurzAsync(zeilen.Select(z => z.m.KindId), tag, abbruch);
        var kenntnis = await db.Q<Meldungskenntnisnahme>().Select(k => k.SchuelerabwesenheitId).ToListAsync(abbruch);
        var darfGrund = nurEigeneKinder || (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Fehlzeitgruende, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch)).Erlaubt;
        var liste = new List<Meldungszeile>();
        foreach (var z in zeilen.Where(z => sichtbar.Contains(z.m.KindId)))
        {
            liste.Add(new(z.m.Id, z.m.KindId, kurz[z.m.KindId].Anzeigename, kurz[z.m.KindId].Klasse,
                $"{z.z.GueltigVon:dd.MM.}{(z.z.AbStunde is { } ab ? $" ab {ab}. Std." : "")} – {z.z.LetzterTag:dd.MM.}", z.z.Art == Schuelerabwesenheitsart.Krank ? "krank" : "abwesend",
                darfGrund ? z.z.Bemerkung : null, Schulzeit.Lokal(z.Zeitpunkt).ToString("dd.MM. HH:mm"), kenntnis.Contains(z.m.Id), await ZurueckziehbarAsync(z.m, z.z, abbruch)));
        }

        return liste.OrderBy(l => l.Klasse, StringComparer.Ordinal).ThenBy(l => l.Kind, StringComparer.Ordinal).ToList();
    }

    public async Task KenntnisnehmenAsync(Guid meldungId, CancellationToken abbruch = default)
    {
        if (!await db.Q<Meldungskenntnisnahme>().AnyAsync(k => k.SchuelerabwesenheitId == meldungId && k.PersonId == ausfuehrung.PersonId, abbruch))
        {
            vorgaenge.Neu("Krankmeldung zur Kenntnis genommen");
            db.Add(new Meldungskenntnisnahme { SchuelerabwesenheitId = meldungId, PersonId = ausfuehrung.Person, Zeitpunkt = ausfuehrung.Jetzt });
            await db.SaveChangesAsync(abbruch);
        }
    }

    // ---------- Beurlaubung (UC-802) ----------

    public async Task<Ergebnis<Guid>> BeurlaubungBeantragenAsync(Guid kindId, DateOnly von, DateOnly bis, string anlass, string? text, CancellationToken abbruch = default)
    {
        var (darf, grund) = await familie.DarfAsync(ausfuehrung.Person, kindId, Befugnis.Krankmeldung, ausfuehrung.Heute, abbruch);
        if (!darf && !await rechte.HatRolleAsync(Rolle.Sekretariat, Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEINE_BEFUGNIS", $"Antrag nicht möglich: {grund}.");
        }

        var schule = await db.Gueltig<Zugehoerigkeit>(von).Where(z => z.PersonId == kindId && z.Art == Zugehoerigkeitsart.Schueler).Select(z => z.SchuleId).FirstAsync(abbruch);
        var profil = await regeln.ProfilAsync(schule, abbruch);
        var grenze = await regeln.WertAsync(schule, Regelschluessel.BeurlaubungKlassenleitungTage, von, abbruch);
        var tage = 0;
        for (var d = von; d <= bis; d = d.AddDays(1))
        {
            if ((await plan.KalendertagAsync(schule, d, null, abbruch)).Unterricht)
            {
                tage++;
            }
        }

        var zust = Beurlaubungsregel.Bestimmen(von, bis, tage, grenze.AlsZahl, profil.Ferien.Select(f => (f.Von, f.Bis)).ToList());
        var v = vorgaenge.Neu("Beurlaubung beantragt", Umkehrbarkeit.Umkehrbar, schuleId: schule);
        var a = new Beurlaubungsantrag { SchuleId = schule, KindId = kindId, Von = von, Bis = bis, Anlass = anlass, Text = text,
            ZustaendigeRolle = zust.Klassenleitung ? Rolle.Klassenleitung : Rolle.Schulleitung, Zustaendigkeitsgrund = $"{zust.Grund} ({grenze.Begruendung})", VorgangId = v.Id };
        db.Add(a);
        var klasse = (await verzeichnis.KlassenAsync([kindId], von, abbruch)).GetValueOrDefault(kindId);
        await aufgaben.AnlegenAsync(v, Aufgabenregeln.BeurlaubungEntscheiden, $"Beurlaubung:{a.Id:N}", "Beurlaubungsantrag", a.Id, a.ZustaendigeRolle,
            zust.Klassenleitung ? klasse.Id : null, $"Beurlaubung entscheiden ({klasse.Name}, {von:dd.MM.}–{bis:dd.MM.})", ausfuehrung.Jetzt.AddDays(5), "beurlaubungen", abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return new(a.Id, NaechsteSchritte.Mit($"Antrag gestellt. Zuständig: {(zust.Klassenleitung ? "Klassenleitung" : "Schulleitung")} – {zust.Grund}.",
            new Folgeschritt("Zur Startseite", "app/", true)));
    }

    public async Task<IReadOnlyList<(Beurlaubungsantrag Antrag, string Kind, string? Klasse, bool? Genehmigt)>> BeurlaubungenAsync(CancellationToken abbruch = default)
    {
        var antraege = await db.Q<Beurlaubungsantrag>().Where(a => a.SchuleId == ausfuehrung.Schule).OrderByDescending(a => a.Von).Take(200).ToListAsync(abbruch);
        var ids = antraege.Select(a => a.Id).ToList();
        var entscheidungen = await db.Q<Beurlaubungsentscheidung>().Where(e => ids.Contains(e.AntragId)).ToDictionaryAsync(e => e.AntragId, e => e.Genehmigt, abbruch);
        var kurz = await verzeichnis.KurzAsync(antraege.Select(a => a.KindId), ausfuehrung.Heute, abbruch);
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var kl = rollen.Where(r => r.Rolle == Rolle.Klassenleitung).SelectMany(r => r.Bereich).ToHashSet();
        var alle = rollen.Any(r => r.Rolle is Rolle.Schulleitung or Rolle.Sekretariat);
        return antraege.Where(a => alle || (kurz[a.KindId].KlasseId is { } k && kl.Contains(k)))
            .Select(a => (a, kurz[a.KindId].Anzeigename, kurz[a.KindId].Klasse, entscheidungen.TryGetValue(a.Id, out var g) ? (bool?)g : null)).ToList();
    }

    /// <summary>
    /// Entscheidung vorbereiten: Bescheid als eingefrorenes Dokument; der Prüfwert wird im Browser persönlich signiert (R11). Zuständig ist die
    /// berechnete Rolle; die Schulleitung darf immer.
    /// </summary>
    public async Task<(Guid DokumentId, string Pruefwert)> BeurlaubungBescheidVorbereitenAsync(Guid antragId, bool genehmigt, string begruendung, CancellationToken abbruch = default)
    {
        var a = await db.Q<Beurlaubungsantrag>().SingleAsync(x => x.Id == antragId, abbruch);
        await ZustaendigAsync(a, abbruch);
        if (await db.Q<Beurlaubungsentscheidung>().AnyAsync(e => e.AntragId == antragId, abbruch))
        {
            throw new FachlicherFehler("SCHON_ENTSCHIEDEN", "Über diesen Antrag ist bereits entschieden.");
        }

        var kind = await verzeichnis.KurzAsync(a.KindId, ausfuehrung.Heute, abbruch);
        var v = vorgaenge.Neu("Bescheid Beurlaubung erstellt", Umkehrbarkeit.NurKorrigierbar);
        var text = $"Antrag auf Beurlaubung für {kind.Anzeigename} (Klasse {kind.Klasse}) vom {a.Von:dd.MM.yyyy} bis {a.Bis:dd.MM.yyyy}, Anlass: {a.Anlass}.\n\n" +
                   (genehmigt ? "Die Beurlaubung wird genehmigt." : "Die Beurlaubung wird abgelehnt.") + $"\n\nBegründung: {begruendung}\n\nZuständigkeit: {a.Zustaendigkeitsgrund}";
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.BescheidBeurlaubung, "Beurlaubungsantrag", a.Id, ausfuehrung.Heute, genehmigt ? "Bescheid: Beurlaubung genehmigt" : "Bescheid: Beurlaubung abgelehnt",
            text, "Persönlich signiert. Keine qualifizierte elektronische Signatur, kein Ersatz der Schriftform (FA-2113).", abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return (d.Id, d.Pruefsumme);
    }

    private async Task ZustaendigAsync(Beurlaubungsantrag a, CancellationToken abbruch)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var klasse = (await verzeichnis.KlassenAsync([a.KindId], a.Von, abbruch)).GetValueOrDefault(a.KindId).Id;
        var ok = rollen.Any(r => r.Rolle == Rolle.Schulleitung) || (a.ZustaendigeRolle == Rolle.Klassenleitung && rollen.Any(r => r.Rolle == Rolle.Klassenleitung && r.Bereich.Contains(klasse)));
        if (!ok)
        {
            throw new FachlicherFehler("NICHT_ZUSTAENDIG", $"Zuständig ist die {(a.ZustaendigeRolle == Rolle.Klassenleitung ? "Klassenleitung" : "Schulleitung")}: {a.Zustaendigkeitsgrund}.",
                a.ZustaendigeRolle == Rolle.Klassenleitung ? "Klassenleitung, Schulleitung" : "Schulleitung");
        }
    }

    /// <summary>Entscheidung abschließen: Signatur prüfen, Bescheid an alle Zustellberechtigten (Postausgang), Erklärung „beurlaubt“ fürs Klassenbuch.</summary>
    public async Task<NaechsteSchritte> BeurlaubungEntscheidenAsync(Guid antragId, bool genehmigt, string begruendung, Guid dokumentId, Guid zertifikatId, byte[] signaturwert,
        CancellationToken abbruch = default)
    {
        var a = await db.Q<Beurlaubungsantrag>().SingleAsync(x => x.Id == antragId, abbruch);
        await ZustaendigAsync(a, abbruch);
        var d = await db.Q<Dokument>().SingleAsync(x => x.Id == dokumentId, abbruch);
        var funktion = a.ZustaendigeRolle == Rolle.Klassenleitung ? "Klassenleitung" : "Schulleitung";
        var sig = await signatur.PersoenlichAsync(zertifikatId, "Dokument", d.Id, d.Pruefsumme, signaturwert, funktion, abbruch);
        var v = vorgaenge.Neu(genehmigt ? "Beurlaubung genehmigt" : "Beurlaubung abgelehnt", Umkehrbarkeit.NachAussenWirksam, begruendung);
        db.Add(new Beurlaubungsentscheidung { AntragId = a.Id, Genehmigt = genehmigt, Begruendung = begruendung, BescheidId = d.Id, VorgangId = v.Id });
        foreach (var b in await familie.BefugteAsync(a.KindId, Befugnis.Zustellung, ausfuehrung.Heute, abbruch))
        {
            await postausgang.SendenAsync(v, Ausgangskanal.Mail, b.PersonId, b.PersonId is { } p ? Pseudonym.Person(p) : "Organisation", d.Titel, d.Inhalt, sig, d.Id, abbruch);
        }

        await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.BeurlaubungEntscheiden, a.Id, abbruch);
        if (genehmigt)
        {
            vorgaenge.Ereignis(v, Ereignisarten.BeurlaubungGenehmigt, "Beurlaubungsantrag", a.Id, a.Von);
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(genehmigt ? "Genehmigt; Bescheid ist versandt, das Klassenbuch ist vorgemerkt." : "Abgelehnt; Bescheid ist versandt.",
            new Folgeschritt("Nächster Antrag", "beurlaubungen", true), new Folgeschritt("Bescheid prüfen", $"pruefen/{d.Pruefcode}"));
    }

    // ---------- Nachrichten mit Bestätigung (UC-803, UC-807, UC-812, UC-813) ----------

    public async Task<Guid> EntwurfAsync(string titel, string inhalt, IReadOnlyList<Nachrichtenziel> ziele, Wichtigkeit wichtigkeit, Bestaetigungsregel regel,
        Bestaetigungsart art, DateOnly? frist, int? erinnerungNachTagen, IReadOnlyList<string>? optionen = null, Guid? einwilligungstextId = null, CancellationToken abbruch = default,
        Briefgestaltung gestaltung = Briefgestaltung.Schlicht)
    {
        await DarfSendenAsync(ziele, abbruch);
        if (ziele.Count == 0)
        {
            throw new FachlicherFehler("ZIEL_FEHLT", "Bitte mindestens eine Zielgruppe wählen (Schule, Jahrgang oder Klasse).");
        }

        var v = vorgaenge.Neu("Nachricht entworfen");
        // Rich-Text aus dem Editor wird beim Speichern bereinigt (nur erlaubte Auszeichnung, keine Skripte)
        var sauber = HtmlBereinigung.IstHtml(inhalt) ? HtmlBereinigung.Bereinigen(inhalt) : inhalt;
        var n = new Nachricht { SchuleId = ausfuehrung.Schule, AbsenderPersonId = ausfuehrung.PersonId, Titel = titel, Inhalt = sauber, Wichtigkeit = wichtigkeit, Gestaltung = gestaltung,
            Bestaetigungsregel = regel, Bestaetigungsart = art, Frist = frist, ErinnerungNachTagen = erinnerungNachTagen, EinwilligungstextId = einwilligungstextId, VorgangId = v.Id };
        db.Add(n);
        foreach (var z in ziele)
        {
            z.NachrichtId = n.Id;
            db.Add(z);
        }

        var nr = 1;
        foreach (var o in optionen ?? [])
        {
            db.Add(new Antwortoption { NachrichtId = n.Id, Nummer = nr++, Text = o });
        }

        await db.SaveChangesAsync(abbruch);
        return n.Id;
    }

    /// <summary>Nicht versendeten eigenen Entwurf verwerfen (z. B. vor einer neuen Vorschau), damit keine Entwurfsleichen bleiben.</summary>
    public async Task EntwurfVerwerfenAsync(Guid nachrichtId, CancellationToken abbruch = default)
    {
        var n = await db.Q<Nachricht>().SingleOrDefaultAsync(x => x.Id == nachrichtId && x.SchuleId == ausfuehrung.Schule && x.Versandzeitpunkt == null
                                                                  && x.AbsenderPersonId == ausfuehrung.PersonId, abbruch);
        if (n is null)
        {
            return;
        }

        db.RemoveRange(await db.Q<Nachrichtenziel>().Where(z => z.NachrichtId == n.Id).ToListAsync(abbruch));
        db.RemoveRange(await db.Q<Antwortoption>().Where(o => o.NachrichtId == n.Id).ToListAsync(abbruch));
        db.Remove(n);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Wer darf an wen schreiben (FK-08 „Rollen und Rechte“): Lehrkraft eigene Lerngruppen, Klassenleitung Klasse, Sekretariat/Schulleitung Schule.</summary>
    private async Task DarfSendenAsync(IReadOnlyList<Nachrichtenziel> ziele, CancellationToken abbruch)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        if (rollen.Any(r => r.Rolle is Rolle.Schulleitung or Rolle.Sekretariat) || ausfuehrung.Kanal == Kanal.Automatik)
        {
            return;
        }

        // Gremienämter (Vorsitz der Klassenpflegschaft) schreiben an ihre Gruppe, ohne Adressen zu sehen (FA-3306)
        var gruppen = rollen.Where(r => r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend or Rolle.Gremienamt).SelectMany(r => r.Bereich).ToHashSet();
        // einzelne Kinder der eigenen Lerngruppen (z. B. Warnung bei Versetzungsgefährdung, FA-607)
        var kinder = ziele.Where(z => z.Art == Zielart.Kind && z.KindId is not null).Select(z => z.KindId!.Value).ToList();
        var eigeneKinder = kinder.Count == 0 ? [] : await db.Gueltig<Lerngruppenmitgliedschaft>(ausfuehrung.Heute)
            .Where(m => kinder.Contains(m.PersonId) && gruppen.Contains(m.LerngruppeId)).Select(m => m.PersonId).ToListAsync(abbruch);
        if (ziele.Any(z => z.Art == Zielart.Kind ? z.KindId is not { } k || !eigeneKinder.Contains(k) : z.Art != Zielart.Lerngruppe || z.LerngruppeId is not { } g || !gruppen.Contains(g)))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Lehrkräfte schreiben an eigene Lerngruppen, Klassenleitungen an ihre Klasse; an Jahrgänge und die ganze Schule schreiben Sekretariat und Schulleitung.",
                "Sekretariat, Schulleitung");
        }
    }

    /// <summary>Kinder der Zielgruppe zum Stichtag.</summary>
    private async Task<IReadOnlyList<Guid>> KinderDerZieleAsync(Guid nachrichtId, Guid schuleId, DateOnly tag, CancellationToken abbruch)
    {
        var ziele = await db.Q<Nachrichtenziel>().Where(z => z.NachrichtId == nachrichtId).ToListAsync(abbruch);
        var kinder = new HashSet<Guid>();
        var schueler = await db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == schuleId && z.Art == Zugehoerigkeitsart.Schueler).Select(z => z.PersonId).ToListAsync(abbruch);
        foreach (var z in ziele)
        {
            switch (z.Art)
            {
                case Zielart.Kind when z.KindId is { } k:
                    kinder.Add(k);
                    break;
                case Zielart.Lerngruppe when z.LerngruppeId is { } g:
                    kinder.UnionWith(await plan.MitgliederAsync(g, tag, abbruch));
                    break;
                case Zielart.Jahrgang:
                    var gruppen = await db.Gueltig<Lerngruppenangaben>(tag).Where(a => a.Jahrgang == z.Jahrgang).Select(a => a.LerngruppeId).ToListAsync(abbruch);
                    // nur Kinder dieser Schule (Jahrgänge gibt es an jeder Schule der Installation)
                    kinder.UnionWith((await db.Gueltig<Lerngruppenmitgliedschaft>(tag).Where(m => gruppen.Contains(m.LerngruppeId)).Select(m => m.PersonId).ToListAsync(abbruch))
                        .Where(schueler.Contains));
                    break;
                case Zielart.Schule:
                    kinder.UnionWith(schueler);
                    break;
            }
        }

        kinder.IntersectWith(schueler);
        return kinder.ToList();
    }

    private sealed record Empfaenger(Guid KindId, Guid? PersonId, Guid? OrganisationId, string Grundlage, Guid? HaushaltId, bool Pflichtig, Zustellkanal Kanal);

    /// <summary>Empfänger je Kind aus dem Familienmodell zum Zeitpunkt (F6), Pflicht nach Regel, Kanal nach Erreichbarkeit.</summary>
    private async Task<List<Empfaenger>> EmpfaengerBerechnenAsync(Nachricht n, IReadOnlyList<Guid> kinder, DateOnly tag, CancellationToken abbruch)
    {
        var liste = new List<Empfaenger>();
        var konten = await db.Q<Konto>().Select(k => k.PersonId).ToListAsync(abbruch);
        foreach (var kind in kinder)
        {
            var empfaenger = await familie.BefugteAsync(kind, Befugnis.Zustellung, tag, abbruch);
            var pflichtBefugnis = n.Bestaetigungsart == Bestaetigungsart.Einwilligung ? Befugnis.Einwilligung : Befugnis.Zustellung;
            var mitPflicht = n.Bestaetigungsregel switch
            {
                Bestaetigungsregel.Keine => [],
                Bestaetigungsregel.SchuelerSelbst => [kind],
                _ => (await familie.BefugteAsync(kind, pflichtBefugnis, tag, abbruch)).Where(b => b.PersonId is not null).Select(b => b.PersonId!.Value).ToList(),
            };
            foreach (var e in empfaenger)
            {
                var haushalt = e.PersonId is { } p
                    ? await db.Gueltig<Haushaltsmitgliedschaft>(tag).Where(h => h.PersonId == p).Select(h => (Guid?)h.HaushaltId).FirstOrDefaultAsync(abbruch)
                    : null;
                var mail = e.PersonId is { } pm && await db.Gueltig<Kontaktweg>(tag).AnyAsync(k => k.PersonId == pm && k.Art == Kontaktart.Mail, abbruch);
                var kanal = e.PersonId is { } pk && konten.Contains(pk) ? Zustellkanal.Portal : mail ? Zustellkanal.Mail : Zustellkanal.Papier;
                liste.Add(new(kind, e.PersonId, e.OrganisationId, e.Grundlage, haushalt, e.PersonId is { } pp && mitPflicht.Contains(pp), kanal));
            }

            if (n.Bestaetigungsregel == Bestaetigungsregel.SchuelerSelbst && liste.All(l => l.PersonId != kind))
            {
                liste.Add(new(kind, kind, null, "Schüler/in selbst", null, true, konten.Contains(kind) ? Zustellkanal.Portal : Zustellkanal.Papier));
            }
        }

        return liste;
    }

    /// <summary>Vorschau (FK-00 R11) ohne zu versenden.</summary>
    public async Task<Versandvorschau> VorschauAsync(Guid nachrichtId, CancellationToken abbruch = default)
    {
        var n = await db.Q<Nachricht>().SingleAsync(x => x.Id == nachrichtId, abbruch);
        var kinder = await KinderDerZieleAsync(n.Id, n.SchuleId, ausfuehrung.Heute, abbruch);
        var e = await EmpfaengerBerechnenAsync(n, kinder, ausfuehrung.Heute, abbruch);
        var ohne = kinder.Where(k => e.All(x => x.KindId != k)).ToList();
        var namen = await verzeichnis.KurzAsync(ohne, ausfuehrung.Heute, abbruch);
        var personen = e.GroupBy(x => (x.PersonId, x.OrganisationId)).Select(g => g.First()).ToList();
        return new(kinder.Count, e.Select(x => x.HaushaltId).Distinct().Count(), personen.Count, personen.Count(x => x.Kanal == Zustellkanal.Portal),
            personen.Count(x => x.Kanal == Zustellkanal.Mail), personen.Count(x => x.Kanal == Zustellkanal.Papier), ohne.Select(k => $"{namen[k].Anzeigename} ({namen[k].Klasse})").ToList());
    }

    /// <summary>
    /// Versand (F6): Empfänger je Kind eingefroren, Zustellung je Person zusammengefasst (FA-815), Postausgang je Zustellung. Nachrichten bleiben in
    /// SchulPerfekt (App, Portal) und werden nicht signiert (Klaus, 23.11.2026); nur Dokumente, die das System verlassen, tragen Signatur oder Siegel.
    /// </summary>
    public async Task<NaechsteSchritte> VersendenAsync(Guid nachrichtId, CancellationToken abbruch = default)
    {
        var n = await db.Q<Nachricht>().SingleAsync(x => x.Id == nachrichtId, abbruch);
        if (n.Versandzeitpunkt is not null)
        {
            throw new FachlicherFehler("SCHON_VERSENDET", "Diese Nachricht ist bereits versendet.");
        }

        var v = vorgaenge.Neu(n.IstNachfrage ? "Nachfrage versendet" : "Nachricht versendet", Umkehrbarkeit.NachAussenWirksam, schuleId: n.SchuleId);
        n.Versandzeitpunkt = ausfuehrung.Jetzt;
        n.VersandVorgangId = v.Id;
        var kinder = await KinderDerZieleAsync(n.Id, n.SchuleId, ausfuehrung.Heute, abbruch);
        var empfaenger = await EmpfaengerBerechnenAsync(n, kinder, ausfuehrung.Heute, abbruch);
        var zuordnungen = empfaenger.Select(e => new Empfaengerzuordnung { NachrichtId = n.Id, KindId = e.KindId, PersonId = e.PersonId, OrganisationId = e.OrganisationId,
            Befugnisgrundlage = e.Grundlage, HaushaltId = e.HaushaltId, Pflichtig = e.Pflichtig, VorgangId = v.Id }).ToList();
        db.AddRange(zuordnungen);
        var gruppen = zuordnungen.Zip(empfaenger).GroupBy(x => (x.First.PersonId, x.First.OrganisationId));
        foreach (var g in gruppen)
        {
            var kanal = g.First().Second.Kanal;
            var zustellung = new Zustellung { NachrichtId = n.Id, PersonId = g.Key.PersonId, OrganisationId = g.Key.OrganisationId, Kanal = kanal, Zeitpunkt = ausfuehrung.Jetzt };
            db.Add(zustellung);
            foreach (var (zo, _) in g)
            {
                db.Add(new ZustellungEmpfaenger { ZustellungId = zustellung.Id, EmpfaengerzuordnungId = zo.Id });
            }

            var ausgangskanal = kanal switch { Zustellkanal.Portal => Ausgangskanal.Push, Zustellkanal.Mail => Ausgangskanal.Mail, _ => Ausgangskanal.Druck };
            // Brief je Person mit ihren Kindern dieses Versands (Platzhalter, Gestaltung); Push und Papier bekommen den Text ohne HTML
            var brief = await darstellung.HtmlAsync(n, g.Key.PersonId, g.Select(x => x.First.KindId).Distinct().ToList(), abbruch);
            var text = ausgangskanal == Ausgangskanal.Mail ? brief : HtmlBereinigung.AlsText(brief);
            var p = await postausgang.SendenAsync(v, ausgangskanal, g.Key.PersonId, g.Key.PersonId is { } pid ? Pseudonym.Person(pid) : "Organisation", n.Titel, text, null, null, abbruch);
            zustellung.PostausgangId = p.Id;
            db.Add(new Zustellstatuswechsel { ZustellungId = zustellung.Id, Status = kanal == Zustellkanal.Papier ? Zustellstatus.Gedruckt : Zustellstatus.Zugestellt, Zeitpunkt = ausfuehrung.Jetzt });
        }

        vorgaenge.Bezug(v, "Nachricht", n.Id);
        vorgaenge.Ereignis(v, Ereignisarten.NachrichtVersendet, "Nachricht", n.Id);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Versendet an {gruppen.Count()} Empfänger für {kinder.Count} Kinder.",
            new Folgeschritt("Kinder ohne gültige Bestätigung", $"nachrichten/{n.Id}", true), new Folgeschritt("Papier drucken", $"nachrichten/{n.Id}?papier=1"));
    }

    /// <summary>Bestätigen je Kind (Portal) bzw. Papierrücklauf/Telefonnotiz durch Lehrkraft oder Sekretariat (R10).</summary>
    public async Task<NaechsteSchritte> BestaetigenAsync(Guid nachrichtId, Guid kindId, string antwort, Guid? fuerPersonId = null, Rueckkanal kanal = Rueckkanal.Portal,
        CancellationToken abbruch = default)
    {
        var person = fuerPersonId ?? ausfuehrung.Person;
        var n = await db.Q<Nachricht>().SingleAsync(x => x.Id == nachrichtId, abbruch);
        if (fuerPersonId is not null && fuerPersonId != ausfuehrung.PersonId)
        {
            if (n.AbsenderPersonId != ausfuehrung.PersonId && !await rechte.HatRolleAsync(Rolle.Sekretariat, Rolle.Schulleitung, Rolle.Klassenleitung))
            {
                throw new FachlicherFehler("KEIN_RECHT", "Rückläufe tragen der Absender, die Klassenleitung oder das Sekretariat nach.");
            }

            if (kanal == Rueckkanal.Telefon && n.Bestaetigungsart == Bestaetigungsart.Einwilligung)
            {
                var zweck = await db.Q<Einwilligungstext>().Where(t => t.Id == n.EinwilligungstextId).Join(db.Q<Einwilligungszweck>(), t => t.ZweckId, z => z.Id, (t, z) => z).SingleAsync(abbruch);
                if (!zweck.TelefonErlaubt)
                {
                    throw new FachlicherFehler("TELEFON_UNZULAESSIG", $"Für „{zweck.Name}“ ist eine telefonische Einwilligung nicht zulässig (R10).");
                }
            }
        }

        var zuordnung = await db.Q<Empfaengerzuordnung>().FirstOrDefaultAsync(e => e.NachrichtId == nachrichtId && e.KindId == kindId && e.PersonId == person && e.EntfallenDurchId == null, abbruch)
                        ?? throw new FachlicherFehler("NICHT_EMPFAENGER", "Für dieses Kind sind Sie nicht Empfänger dieser Nachricht.");
        var v = vorgaenge.Neu("Bestätigung eingegangen", Umkehrbarkeit.NurKorrigierbar, schuleId: n.SchuleId);
        db.Add(new Bestaetigung { NachrichtId = nachrichtId, KindId = kindId, PersonId = person, Antwort = antwort, Kanal = kanal, Befugnisgrundlage = zuordnung.Befugnisgrundlage, VorgangId = v.Id });
        var zustellungen = await db.Q<ZustellungEmpfaenger>().Where(z => z.EmpfaengerzuordnungId == zuordnung.Id).Select(z => z.ZustellungId).ToListAsync(abbruch);
        foreach (var z in zustellungen)
        {
            db.Add(new Zustellstatuswechsel { ZustellungId = z, Status = Zustellstatus.Gelesen, Zeitpunkt = ausfuehrung.Jetzt });
        }

        if (n.Bestaetigungsart == Bestaetigungsart.Einwilligung && n.EinwilligungstextId is { } tid)
        {
            var text = await db.Q<Einwilligungstext>().SingleAsync(t => t.Id == tid, abbruch);
            var alle = await db.Q<Einwilligung>().Where(e => e.KindId == kindId && e.ZweckId == text.ZweckId && e.ErteiltDurchId == person).ToListAsync(abbruch);
            db.Anwenden(Zeitachse.Setzen(alle, new Einwilligung { KindId = kindId, ZweckId = text.ZweckId, TextId = text.Id, Erteilt = antwort == "einwilligung", ErteiltDurchId = person, Kanal = kanal },
                ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
        }

        if (n.IstNachfrage)
        {
            await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.UnerklaertesFehlen, kindId, abbruch);
        }

        vorgaenge.Ereignis(v, Ereignisarten.BestaetigungEingegangen, "Nachricht", nachrichtId);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Danke, Ihre Antwort ist eingegangen.", new Folgeschritt("Zur Startseite", "app/", true));
    }

    /// <summary>Bestätigungsstand je Kind (berechnet, R6, R7).</summary>
    public async Task<IReadOnlyList<Standzeile>> StandAsync(Guid nachrichtId, CancellationToken abbruch = default)
    {
        var n = await db.Q<Nachricht>().SingleAsync(x => x.Id == nachrichtId, abbruch);
        var zuordnungen = await db.Q<Empfaengerzuordnung>().Where(e => e.NachrichtId == nachrichtId).ToListAsync(abbruch);
        var bestaetigungen = await db.Q<Bestaetigung>().Where(b => b.NachrichtId == nachrichtId).ToListAsync(abbruch);
        var zustellung = await (from z in db.Q<Zustellung>().Where(z => z.NachrichtId == nachrichtId) select new { z.PersonId, z.Kanal }).ToListAsync(abbruch);
        var kurz = await verzeichnis.KurzAsync(zuordnungen.Select(z => z.KindId).Concat(bestaetigungen.Select(b => b.PersonId)), ausfuehrung.Heute, abbruch);
        var regel = (Bestaetigungspflicht)(int)n.Bestaetigungsregel;
        return zuordnungen.GroupBy(z => z.KindId).Select(g =>
        {
            var pflichtige = g.Where(z => z.Pflichtig && z.EntfallenDurchId == null && z.PersonId is not null)
                .Select(z => new Pflichtige(z.PersonId!.Value, zustellung.Any(x => x.PersonId == z.PersonId && x.Kanal != Zustellkanal.Papier))).ToList();
            var antworten = bestaetigungen.Where(b => b.KindId == g.Key).Select(b => new Antwort(b.PersonId, b.Antwort)).ToList();
            var stand = Fachregeln.Bestaetigungsregel.Stand(regel, pflichtige, antworten);
            return new Standzeile(g.Key, kurz[g.Key].Anzeigename, kurz[g.Key].Klasse, stand,
                bestaetigungen.Where(b => b.KindId == g.Key).Select(b => $"{kurz[b.PersonId].Anzeigename}: {b.Antwort} ({b.Kanal})").ToList());
        }).OrderBy(s => s.Klasse, StringComparer.Ordinal).ThenBy(s => s.Kind, StringComparer.Ordinal).ToList();
    }

    /// <summary>Zielgruppen lesbar, z. B. „ganze Schule“ oder „Jahrgang 3, 2a, 2b“.</summary>
    public async Task<string> ZieltextAsync(Guid nachricht, CancellationToken abbruch = default)
    {
        var ziele = await db.Q<Nachrichtenziel>().Where(z => z.NachrichtId == nachricht).ToListAsync(abbruch);
        var gruppen = ziele.Where(z => z.LerngruppeId is not null).Select(z => z.LerngruppeId!.Value).ToList();
        var namen = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => gruppen.Contains(a.LerngruppeId)).ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        var kinder = await verzeichnis.KurzAsync(ziele.Where(z => z.KindId is not null).Select(z => z.KindId!.Value), ausfuehrung.Heute, abbruch);
        return string.Join(", ", ziele.OrderBy(z => z.Art).ThenBy(z => z.Jahrgang).Select(z => z.Art switch
        {
            Zielart.Schule => "ganze Schule",
            Zielart.Kollegium => "Kollegium",
            Zielart.Jahrgang => $"Jahrgang {z.Jahrgang}",
            Zielart.Lerngruppe => namen.GetValueOrDefault(z.LerngruppeId!.Value, "Klasse"),
            Zielart.Kind => kinder.GetValueOrDefault(z.KindId!.Value)?.Anzeigename ?? "Kind",
            _ => "",
        }).OrderBy(x => x, StringComparer.Ordinal));
    }

    /// <summary>
    /// Brief so, wie ihn eine empfangende Person sieht: für einen Entwurf die erste Person des künftigen Versands (Vorschau mit echten Platzhaltern),
    /// sonst mit Musterwerten (Archiv). Nur für Absender, Sekretariat und Schulleitung.
    /// </summary>
    public async Task<(string Html, string Fuer)> BriefAsync(Guid nachrichtId, bool mitErstemEmpfaenger, CancellationToken abbruch = default)
    {
        var n = await db.Q<Nachricht>().SingleOrDefaultAsync(x => x.Id == nachrichtId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Nachricht gibt es nicht.");
        if (n.AbsenderPersonId != ausfuehrung.PersonId && !await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Sekretariat))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Fremde Nachrichten sehen Sekretariat und Schulleitung.");
        }

        if (mitErstemEmpfaenger && n.Versandzeitpunkt is null)
        {
            var kinder = await KinderDerZieleAsync(n.Id, n.SchuleId, ausfuehrung.Heute, abbruch);
            var erster = (await EmpfaengerBerechnenAsync(n, kinder.Take(20).ToList(), ausfuehrung.Heute, abbruch)).FirstOrDefault(e => e.PersonId is not null);
            if (erster is not null)
            {
                var name = await verzeichnis.NameAsync(erster.PersonId!.Value, ausfuehrung.Heute, abbruch);
                return (await darstellung.HtmlAsync(n, erster.PersonId, [erster.KindId], abbruch), $"so sieht es {name} (Beispiel)");
            }
        }

        return (await darstellung.HtmlAsync(n, null, [], abbruch), "mit Musterwerten (Erika Mustermann, Kind Max)");
    }

    public async Task<IReadOnlyList<Nachrichtzeile>> GesendeteAsync(CancellationToken abbruch = default)
    {
        var alle = await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Sekretariat);
        var liste = await db.Q<Nachricht>().Where(n => n.SchuleId == ausfuehrung.Schule && n.Versandzeitpunkt != null && (alle || n.AbsenderPersonId == ausfuehrung.PersonId))
            .OrderByDescending(n => n.Versandzeitpunkt ?? DateTimeOffset.MaxValue).Take(100).ToListAsync(abbruch);
        var ergebnis = new List<Nachrichtzeile>();
        foreach (var n in liste)
        {
            var stand = n.Versandzeitpunkt is null ? [] : await StandAsync(n.Id, abbruch);
            var gelesen = await (from z in db.Q<Zustellung>().Where(z => z.NachrichtId == n.Id)
                                 join s in db.Q<Zustellstatuswechsel>().Where(s => s.Status == Zustellstatus.Gelesen) on z.Id equals s.ZustellungId
                                 join ze in db.Q<ZustellungEmpfaenger>() on z.Id equals ze.ZustellungId
                                 join e in db.Q<Empfaengerzuordnung>() on ze.EmpfaengerzuordnungId equals e.Id
                                 select e.KindId).Distinct().CountAsync(abbruch);
            ergebnis.Add(new(n, stand.Count, stand.Count(s => s.Stand is Bestaetigungsstand.Erfuellt or Bestaetigungsstand.NichtErforderlich),
                stand.Count(s => s.Stand is Bestaetigungsstand.Offen or Bestaetigungsstand.Teilweise or Bestaetigungsstand.NichtZustellbar or Bestaetigungsstand.Konflikt),
                stand.Count == 0 ? 0 : 100 * gelesen / stand.Count, await ZieltextAsync(n.Id, abbruch)));
        }

        return ergebnis;
    }

    /// <summary>Nachrichten an die angemeldete Person (Eltern-App) mit offenen Bestätigungen je Kind.</summary>
    public async Task<IReadOnlyList<(Nachricht Nachricht, Guid KindId, string Kind, bool Pflichtig, string? MeineAntwort, IReadOnlyList<Antwortoption> Optionen, IReadOnlyList<string> AndereAntworten)>>
        PosteingangAsync(CancellationToken abbruch = default)
    {
        var zuordnungen = await db.Q<Empfaengerzuordnung>().Where(e => e.PersonId == ausfuehrung.PersonId && e.EntfallenDurchId == null).ToListAsync(abbruch);
        var nids = zuordnungen.Select(z => z.NachrichtId).Distinct().ToList();
        var nachrichten = await db.Q<Nachricht>().Where(n => nids.Contains(n.Id)).ToDictionaryAsync(n => n.Id, abbruch);
        var optionen = await db.Q<Antwortoption>().Where(o => nids.Contains(o.NachrichtId)).ToListAsync(abbruch);
        var bestaetigungen = await db.Q<Bestaetigung>().Where(b => nids.Contains(b.NachrichtId)).ToListAsync(abbruch);
        var kurz = await verzeichnis.KurzAsync(zuordnungen.Select(z => z.KindId).Concat(bestaetigungen.Select(b => b.PersonId)), ausfuehrung.Heute, abbruch);
        return zuordnungen.OrderByDescending(z => nachrichten[z.NachrichtId].Versandzeitpunkt).Select(z => (nachrichten[z.NachrichtId], z.KindId, kurz[z.KindId].Anzeigename, z.Pflichtig,
            bestaetigungen.Where(b => b.NachrichtId == z.NachrichtId && b.KindId == z.KindId && b.PersonId == ausfuehrung.PersonId).Select(b => b.Antwort).LastOrDefault(),
            (IReadOnlyList<Antwortoption>)optionen.Where(o => o.NachrichtId == z.NachrichtId).OrderBy(o => o.Nummer).ToList(),
            (IReadOnlyList<string>)bestaetigungen.Where(b => b.NachrichtId == z.NachrichtId && b.KindId == z.KindId && b.PersonId != ausfuehrung.PersonId)
                .Select(b => $"{kurz[b.PersonId].Anzeigename}: {b.Antwort}").ToList())).ToList();
    }

    /// <summary>
    /// Familienänderung nach Versand (R8): nur offene Pflichten neu berechnen. Wer keine Befugnis mehr hat, ist nicht mehr pflichtig; neu Befugte
    /// erhalten die Nachricht nachträglich; erteilte Bestätigungen bleiben mit ihrer damaligen Grundlage belegt.
    /// </summary>
    public async Task<int> PflichtenNeuBerechnenAsync(Guid kindId, CancellationToken abbruch = default)
    {
        var offene = await (from z in db.Q<Empfaengerzuordnung>().Where(z => z.KindId == kindId && z.EntfallenDurchId == null)
                            join n in db.Q<Nachricht>() on z.NachrichtId equals n.Id
                            where n.Frist == null || n.Frist >= ausfuehrung.Heute
                            select new { z, n }).ToListAsync(abbruch);
        var bestaetigt = await db.Q<Bestaetigung>().Where(b => b.KindId == kindId).Select(b => new { b.NachrichtId, b.PersonId }).ToListAsync(abbruch);
        var anzahl = 0;
        Vorgang? v = null;
        foreach (var gruppe in offene.GroupBy(o => o.n.Id))
        {
            var n = gruppe.First().n;
            var neu = await EmpfaengerBerechnenAsync(n, [kindId], ausfuehrung.Heute, abbruch);
            foreach (var alt in gruppe.Select(g => g.z).Where(z => !bestaetigt.Any(b => b.NachrichtId == n.Id && b.PersonId == z.PersonId)))
            {
                if (!neu.Any(e => e.PersonId == alt.PersonId && e.OrganisationId == alt.OrganisationId))
                {
                    v ??= vorgaenge.Neu("Bestätigungspflichten neu berechnet", Umkehrbarkeit.NurKorrigierbar);
                    alt.EntfallenDurchId = v.Id;
                    anzahl++;
                }
            }

            foreach (var e in neu.Where(e => !gruppe.Any(g => g.z.PersonId == e.PersonId && g.z.OrganisationId == e.OrganisationId)))
            {
                v ??= vorgaenge.Neu("Bestätigungspflichten neu berechnet", Umkehrbarkeit.NurKorrigierbar);
                db.Add(new Empfaengerzuordnung { NachrichtId = n.Id, KindId = kindId, PersonId = e.PersonId, OrganisationId = e.OrganisationId, Befugnisgrundlage = e.Grundlage,
                    HaushaltId = e.HaushaltId, Pflichtig = e.Pflichtig, VorgangId = v.Id });
                anzahl++;
            }
        }

        return anzahl;
    }

    /// <summary>Erinnerungen nach Plan nur an Pflichtige mit offenem Stand (R9), als Automatik mit Schulsiegel.</summary>
    public async Task<int> ErinnernAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var nachrichten = await db.Q<Nachricht>().Where(n => n.SchuleId == schuleId && n.Versandzeitpunkt != null && n.ErinnerungNachTagen != null && !n.IstNachfrage).ToListAsync(abbruch);
        var anzahl = 0;
        foreach (var n in nachrichten.Where(n => DateOnly.FromDateTime(Schulzeit.Lokal(n.Versandzeitpunkt!.Value)).AddDays(n.ErinnerungNachTagen!.Value) == heute))
        {
            foreach (var s in (await StandAsync(n.Id, abbruch)).Where(s => s.Stand is Bestaetigungsstand.Offen or Bestaetigungsstand.Teilweise))
            {
                var offenePersonen = await db.Q<Empfaengerzuordnung>().Where(z => z.NachrichtId == n.Id && z.KindId == s.KindId && z.Pflichtig && z.EntfallenDurchId == null && z.PersonId != null)
                    .Select(z => z.PersonId!.Value).ToListAsync(abbruch);
                var bestaetigt = await db.Q<Bestaetigung>().Where(b => b.NachrichtId == n.Id && b.KindId == s.KindId).Select(b => b.PersonId).ToListAsync(abbruch);
                foreach (var p in offenePersonen.Except(bestaetigt))
                {
                    var v = vorgaenge.Neu("Erinnerung an Bestätigung", Umkehrbarkeit.NachAussenWirksam, schuleId: schuleId);
                    var titel = $"Erinnerung: {n.Titel}";
                    var text = $"Bitte bestätigen Sie den Elternbrief „{n.Titel}“ für {s.Kind}.";
                    await postausgang.SendenAsync(v, Ausgangskanal.Push, p, Pseudonym.Person(p), titel, text, null, null, abbruch);
                    anzahl++;
                }
            }
        }

        await db.SaveChangesAsync(abbruch);
        return anzahl;
    }

    // ---------- Einwilligungen (UC-810) ----------

    public async Task<IReadOnlyList<(Einwilligungszweck Zweck, Einwilligungstext Text, Guid KindId, string Kind, bool? MeineAntwort, string Stand)>> EinwilligungenAsync(CancellationToken abbruch = default)
    {
        var kinder = await MeineKinderAsync(Befugnis.Einwilligung, abbruch);
        var liste = new List<(Einwilligungszweck, Einwilligungstext, Guid, string, bool?, string)>();
        foreach (var k in kinder)
        {
            var zwecke = await db.Q<Einwilligungszweck>().Where(z => z.SchuleId == k.SchuleId).ToListAsync(abbruch);
            foreach (var z in zwecke)
            {
                var text = await db.Q<Einwilligungstext>().Where(t => t.ZweckId == z.Id && t.GueltigAb <= ausfuehrung.Heute).OrderByDescending(t => t.Version).FirstAsync(abbruch);
                var alle = await db.Gueltig<Einwilligung>(ausfuehrung.Heute).Where(e => e.KindId == k.KindId && e.ZweckId == z.Id && e.TextId == text.Id).ToListAsync(abbruch);
                var meine = alle.FirstOrDefault(e => e.ErteiltDurchId == ausfuehrung.PersonId)?.Erteilt;
                liste.Add((z, text, k.KindId, k.Name, meine, await EinwilligungsstandAsync(k.KindId, z, abbruch)));
            }
        }

        return liste;
    }

    /// <summary>Wirkung einer Einwilligung: gilt nur für die bestätigte Textversion; „alle“ oder „mindestens einer“ je Zweck; ein Widerruf genügt.</summary>
    public async Task<string> EinwilligungsstandAsync(Guid kindId, Einwilligungszweck zweck, CancellationToken abbruch = default)
    {
        var text = await db.Q<Einwilligungstext>().Where(t => t.ZweckId == zweck.Id && t.GueltigAb <= ausfuehrung.Heute).OrderByDescending(t => t.Version).FirstAsync(abbruch);
        var alle = await db.Gueltig<Einwilligung>(ausfuehrung.Heute).Where(e => e.KindId == kindId && e.ZweckId == zweck.Id && e.TextId == text.Id).ToListAsync(abbruch);
        if (alle.Any(e => !e.Erteilt))
        {
            return "widerrufen bzw. abgelehnt";
        }

        var befugte = (await familie.BefugteAsync(kindId, Befugnis.Einwilligung, ausfuehrung.Heute, abbruch)).Where(b => b.PersonId is not null).Select(b => b.PersonId!.Value).ToList();
        var erteilt = alle.Count(e => e.Erteilt && befugte.Contains(e.ErteiltDurchId));
        return zweck.Regel == Bestaetigungsregel.AlleSorgeberechtigten
            ? erteilt >= befugte.Count && befugte.Count > 0 ? "wirksam" : $"{erteilt} von {befugte.Count} Einwilligungen"
            : erteilt > 0 ? "wirksam" : "keine Einwilligung";
    }

    public async Task<NaechsteSchritte> EinwilligenAsync(Guid kindId, Guid textId, bool erteilt, CancellationToken abbruch = default)
    {
        var (darf, grund) = await familie.DarfAsync(ausfuehrung.Person, kindId, Befugnis.Einwilligung, ausfuehrung.Heute, abbruch);
        if (!darf)
        {
            throw new FachlicherFehler("KEINE_BEFUGNIS", $"Keine Befugnis zur Einwilligung: {grund}.");
        }

        var text = await db.Q<Einwilligungstext>().SingleAsync(t => t.Id == textId, abbruch);
        var v = vorgaenge.Neu(erteilt ? "Einwilligung erteilt" : "Einwilligung widerrufen");
        var alle = await db.Q<Einwilligung>().Where(e => e.KindId == kindId && e.ZweckId == text.ZweckId && e.ErteiltDurchId == ausfuehrung.PersonId).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alle, new Einwilligung { KindId = kindId, ZweckId = text.ZweckId, TextId = text.Id, Erteilt = erteilt, ErteiltDurchId = ausfuehrung.Person, Kanal = Rueckkanal.Portal },
            ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(erteilt ? "Einwilligung erteilt. Sie können sie jederzeit widerrufen." : "Einwilligung widerrufen.", new Folgeschritt("Zur Startseite", "app/", true));
    }

    // ---------- Kontaktänderung (UC-809) ----------

    public async Task<NaechsteSchritte> KontaktaenderungBeantragenAsync(Kontaktart art, string wert, Kontaktverwendung verwendung, CancellationToken abbruch = default)
    {
        var v = vorgaenge.Neu("Kontaktänderung beantragt");
        var a = new Kontaktaenderungsantrag { PersonId = ausfuehrung.Person, Art = art, NeuerWert = wert, Verwendung = verwendung, VorgangId = v.Id };
        db.Add(a);
        foreach (var schule in (await MeineKinderAsync(abbruch: abbruch)).Select(k => k.SchuleId).Distinct())
        {
            var vs = vorgaenge.Neu("Kontaktänderung beantragt", schuleId: schule);
            await aufgaben.AnlegenAsync(vs, Aufgabenregeln.KontaktaenderungUebernehmen, $"Kontakt:{a.Id:N}", "Kontaktaenderungsantrag", a.Id, Rolle.Sekretariat, null,
                "Kontaktänderung übernehmen", ausfuehrung.Jetzt.AddDays(3), "kontaktaenderungen", abbruch: abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Danke. Das Sekretariat übernimmt die Änderung; sie gilt dann an allen Schulen Ihrer Kinder.", new Folgeschritt("Zur Startseite", "app/", true));
    }

    public async Task<IReadOnlyList<(Kontaktaenderungsantrag Antrag, string Name)>> KontaktaenderungenAsync(CancellationToken abbruch = default)
    {
        var offen = await db.Q<Kontaktaenderungsantrag>().Where(a => a.Uebernommen == null).ToListAsync(abbruch);
        var kurz = await verzeichnis.KurzAsync(offen.Select(o => o.PersonId), ausfuehrung.Heute, abbruch);
        return offen.Select(o => (o, kurz[o.PersonId].Anzeigename)).ToList();
    }

    public async Task<NaechsteSchritte> KontaktaenderungEntscheidenAsync(Guid antragId, bool uebernehmen, PersonenDienst personen, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kontakt, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var a = await db.Q<Kontaktaenderungsantrag>().SingleAsync(x => x.Id == antragId, abbruch);
        if (uebernehmen)
        {
            await personen.KontaktSetzenAsync(a.PersonId, a.Art, 0, a.NeuerWert, a.Verwendung, ausfuehrung.Heute, abbruch);
        }

        var v = vorgaenge.Neu(uebernehmen ? "Kontaktänderung übernommen" : "Kontaktänderung abgelehnt");
        a.Uebernommen = uebernehmen;
        a.EntscheidungVorgangId = v.Id;
        await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.KontaktaenderungUebernehmen, a.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(uebernehmen ? "Übernommen (an allen Schulen wirksam)." : "Abgelehnt.", new Folgeschritt("Nächster Antrag", "kontaktaenderungen", true));
    }
}
