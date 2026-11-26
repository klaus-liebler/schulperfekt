using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Aufnahme;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Schuljahreswechsel;
using SchulPerfekt.Planung;
using SchulPerfekt.Application.Schuljahreswechsel;

namespace SchulPerfekt.Application.Aufnahme;

/// <summary>Angaben einer Anmeldung am Tresen oder online (UC-3402).</summary>
public sealed record Anmeldedaten(
    string Vorname,
    string Nachname,
    DateOnly Geburtsdatum,
    Geschlecht Geschlecht,
    string Strasse,
    string Ort,
    IReadOnlyList<(string Vorname, string Nachname, Sorgeart Art)> Sorgeberechtigte,
    IReadOnlyList<string> Freundeswuensche,
    string? Religionsunterricht,
    bool Ganztag,
    Anmeldekanal Kanal = Anmeldekanal.Sekretariat,
    Guid? DieselbePersonId = null);

public sealed record Anmeldezeile(Guid AnmeldungId, Guid KindId, string Kind, Anmeldestatus Status, IReadOnlyList<string> FehlendeNachweise, string? Geschwister, int? SchulwegMeter,
    IReadOnlyList<string> Freundeswuensche, bool Haertefall);

public sealed record Verfahrensstand(Aufnahmeverfahren Verfahren, Verfahrensstatus Status, int Kapazitaet, (int Mindestens, int Wahrscheinlich, int Hoechstens) Prognose,
    int FreiePlaetze, IReadOnlyList<Anmeldezeile> Anmeldungen, IReadOnlyList<Kriterium> Kette, IReadOnlyList<Entscheidungslauf> Laeufe);

public sealed record Laufzeile(Guid AnmeldungId, string Kind, bool Aufgenommen, int Rang, string Kriterium, string Begruendung);

/// <summary>
/// Schulanmeldung und Aufnahmeverfahren (FK-12), Variante Einschulung (Pilot NRW): Kinder sind Personen der Installation mit Zugehörigkeit
/// „angemeldet“ (F8); freie Plätze werden berechnet (R2); Kriterienkette deterministisch mit Losprotokoll (R3, R6); Trockenläufe beliebig oft,
/// verbindlich genau einer nach Vier-Augen-Freigabe (R7); Bescheide signiert über den Postausgang (R8); Nachrücken als Automatik (R9).
/// </summary>
public sealed class AufnahmeDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, PersonenDienst personen, Familienmodell familie,
    Personenverzeichnis verzeichnis, Schulregeln regeln, IGeokodierer geo, AufgabenDienst aufgaben, Dokumentdienst dokumente, Signaturdienst signatur, Postausgang postausgang)
{
    private Task PflegenAsync(CancellationToken abbruch) =>
        rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Aufnahme, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);

    /// <summary>Verfahren planen (UC-3401): Einschulung zum nächsten Schuljahr, Kapazität aus Zügigkeit, Kriterienkette aus dem Landesprofil.</summary>
    public async Task<Aufnahmeverfahren> VerfahrenAsync(CancellationToken abbruch = default)
    {
        var schule = ausfuehrung.Schule;
        var stichtag = new DateOnly(ausfuehrung.Heute.Month >= 8 ? ausfuehrung.Heute.Year + 1 : ausfuehrung.Heute.Year, 8, 1);
        var vorhanden = await db.Q<Aufnahmeverfahren>().SingleOrDefaultAsync(a => a.SchuleId == schule && a.Stichtag == stichtag, abbruch);
        if (vorhanden is not null)
        {
            return vorhanden;
        }

        await PflegenAsync(abbruch);
        var profil = await regeln.ProfilAsync(schule, abbruch);
        var hoechst = (await regeln.WertAsync(schule, Regelschluessel.Klassenhoechstgroesse, ausfuehrung.Heute, abbruch)).AlsZahl;
        var v = vorgaenge.Neu("Aufnahmeverfahren angelegt");
        var a = new Aufnahmeverfahren { SchuleId = schule, Bezeichnung = $"Einschulung {stichtag.Year}/{(stichtag.Year + 1) % 100:00}", Jahrgang = 1, Stichtag = stichtag,
            AnmeldungVon = new DateOnly(stichtag.Year - 1, 10, 15), AnmeldungBis = new DateOnly(stichtag.Year - 1, 12, 15), Einschulung = true };
        db.Add(a);
        db.Add(new Verfahrensstatuswechsel { VerfahrenId = a.Id, Status = Verfahrensstatus.AnmeldungOffen, VorgangId = v.Id });
        var zuege = await db.Q<Domain.Stundenplan.Lerngruppenangaben>().Where(x => x.ErsetztDurchId == null && x.Jahrgang == 1)
            .Join(db.Q<Domain.Stundenplan.Lerngruppe>().Where(g => g.SchuleId == schule && g.Art == Domain.Stundenplan.Lerngruppenart.Klasse), x => x.LerngruppeId, g => g.Id, (x, g) => x.Name)
            .Distinct().CountAsync(abbruch);
        for (var i = 0; i < Math.Max(1, zuege); i++)
        {
            db.Add(Zeitachse.Erfassen(new Kapazitaetsvorgabe { VerfahrenId = a.Id, Bezeichnung = $"Klasse 1{(char)('a' + i)}", Plaetze = Math.Min(hoechst, 28), Quelle = "Zügigkeit (Schulträger) ⚑ prüfen" },
                ausfuehrung.Heute, null, v));
        }

        db.Add(Zeitachse.Erfassen(new Wiederholerprognose { VerfahrenId = a.Id, Mindestens = 2, Wahrscheinlich = 4, Hoechstens = 6 }, ausfuehrung.Heute, null, v));
        foreach (var k in profil.Aufnahmekriterien)
        {
            db.Add(Zeitachse.Erfassen(new Aufnahmekriterium { VerfahrenId = a.Id, Reihenfolge = k.Reihenfolge, Baustein = k.Baustein, Parameter = k.Parameter, Quelle = k.Quelle },
                ausfuehrung.Heute, null, v));
        }

        await db.SaveChangesAsync(abbruch);
        return a;
    }

    private async Task<Verfahrensstatus> StatusAsync(Guid verfahrenId, CancellationToken abbruch) =>
        await db.Q<Verfahrensstatuswechsel>().Where(s => s.VerfahrenId == verfahrenId).Join(db.Q<Vorgang>(), s => s.VorgangId, v => v.Id, (s, v) => new { s.Status, v.Zeitpunkt })
            .OrderBy(x => x.Zeitpunkt).Select(x => x.Status).LastAsync(abbruch);

    private async Task<Dictionary<Guid, Anmeldestatus>> AnmeldestatusAsync(IReadOnlyCollection<Guid> ids, CancellationToken abbruch) =>
        (await db.Q<Anmeldestatuswechsel>().Where(s => ids.Contains(s.AnmeldungId)).Join(db.Q<Vorgang>(), s => s.VorgangId, v => v.Id, (s, v) => new { s.AnmeldungId, s.Status, v.Zeitpunkt, s.Id })
            .ToListAsync(abbruch)).GroupBy(x => x.AnmeldungId).ToDictionary(g => g.Key, g => g.OrderBy(x => x.Zeitpunkt).ThenBy(x => x.Id).Last().Status);

    /// <summary>Anmeldung erfassen (UC-3402): Dublettenprüfung über den Personendienst, Familie, Freundeswünsche, Merkmale, Nachweise als Aufgaben (R1).</summary>
    public async Task<Ergebnis<Guid>> AnmeldenAsync(Anmeldedaten d, CancellationToken abbruch = default)
    {
        await PflegenAsync(abbruch);
        var verfahren = await VerfahrenAsync(abbruch);
        if (await StatusAsync(verfahren.Id, abbruch) != Verfahrensstatus.AnmeldungOffen)
        {
            throw new FachlicherFehler("ANMELDUNG_GESCHLOSSEN", "Die Anmeldung ist geschlossen. Spätere Anmeldungen bitte als Neuaufnahme erfassen.");
        }

        var kind = (await personen.AufnehmenAsync(new Neuaufnahme(d.Vorname, d.Nachname, d.Geburtsdatum, d.Geschlecht, ausfuehrung.Heute, Zugehoerigkeitsart.Angemeldet, d.DieselbePersonId,
            AufnahmeverfahrenId: verfahren.Id), abbruch)).Wert;
        var v = vorgaenge.Neu("Anmeldung erfasst");
        var anmeldung = new Anmeldung { VerfahrenId = verfahren.Id, KindId = kind, Kanal = d.Kanal, VorgangId = v.Id };
        db.Add(anmeldung);
        db.Add(new Anmeldestatuswechsel { AnmeldungId = anmeldung.Id, Status = Anmeldestatus.Vorbereitet, VorgangId = v.Id });
        var haushalt = new Haushalt { Bezeichnung = $"Familie {d.Nachname}" };
        db.Add(haushalt);
        db.Add(Zeitachse.Erfassen(new Anschrift { HaushaltId = haushalt.Id, Strasse = d.Strasse, Postleitzahl = "59999", Ort = d.Ort }, ausfuehrung.Heute, null, v));
        db.Add(Zeitachse.Erfassen(new Haushaltsmitgliedschaft { HaushaltId = haushalt.Id, PersonId = kind, Rolle = Haushaltsrolle.Kind }, ausfuehrung.Heute, null, v));
        foreach (var (vorname, nachname, art) in d.Sorgeberechtigte)
        {
            // vorhandene Sorgeberechtigte (Geschwisterkind an der Schule) werden erkannt statt neu angelegt (UC-201 Schritt 3)
            var kinderDerSchule = db.Gueltig<Zugehoerigkeit>(ausfuehrung.Heute).Where(z => z.SchuleId == ausfuehrung.Schule).Select(z => z.PersonId);
            var bekannt = await db.Q<Personenname>().Where(n => n.ErsetztDurchId == null && n.Vorname == vorname && n.Nachname == nachname)
                .Join(db.Q<Sorgebeziehung>().Where(s => kinderDerSchule.Contains(s.KindId)), n => n.PersonId, s => s.PersonId, (n, s) => (Guid?)n.PersonId).FirstOrDefaultAsync(abbruch);
            var p = bekannt ?? NeuePerson(vorname, nachname, v);
            var sb = new Sorgebeziehung { KindId = kind, PersonId = p };
            db.Add(sb);
            db.Add(Zeitachse.Erfassen(new Sorgebeziehungsversion { SorgebeziehungId = sb.Id, Art = art }, d.Geburtsdatum, null, v));
            if (bekannt is null)
            {
                db.Add(Zeitachse.Erfassen(new Haushaltsmitgliedschaft { HaushaltId = haushalt.Id, PersonId = p, Rolle = Haushaltsrolle.Erwachsen }, ausfuehrung.Heute, null, v));
            }
        }

        var rang = 1;
        foreach (var w in d.Freundeswuensche.Where(w => !string.IsNullOrWhiteSpace(w)))
        {
            db.Add(Zeitachse.Erfassen(new Freundeswunsch { KindId = kind, Name = w.Trim(), Rang = rang++, Quelle = "Anmeldung" }, ausfuehrung.Heute, null, v));
        }

        await MerkmalAsync(kind, "religionsunterricht", d.Religionsunterricht, v, abbruch);
        await MerkmalAsync(kind, "ganztag", d.Ganztag ? "ja" : null, v, abbruch);
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        foreach (var n in profil.Nachweisarten)
        {
            await aufgaben.AnlegenAsync(v, Aufgabenregeln.Pflichtmerkmal, $"Nachweis:{anmeldung.Id:N}:{n.Schluessel}", "Anmeldung", anmeldung.Id, Rolle.Sekretariat, null,
                $"Nachweis fehlt: {n.Text}", ausfuehrung.Jetzt.AddDays(14), "aufnahme", abbruch: abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        await WuenscheZuordnenAsync(verfahren.Id, abbruch);
        return new(anmeldung.Id, NaechsteSchritte.Mit($"Anmeldung von {d.Vorname} {d.Nachname} erfasst.", new Folgeschritt("Eingangsbestätigung senden", "aufnahme", true),
            new Folgeschritt("Nachweise prüfen", "aufnahme")));
    }

    private Guid NeuePerson(string vorname, string nachname, Vorgang v)
    {
        var p = new Person();
        db.Add(p);
        db.Add(Zeitachse.Erfassen(new Personenname { PersonId = p.Id, Vorname = vorname, Nachname = nachname }, new DateOnly(1950, 1, 1), null, v));
        return p.Id;
    }

    private async Task MerkmalAsync(Guid kind, string schluessel, string? wert, Vorgang v, CancellationToken abbruch)
    {
        if (string.IsNullOrWhiteSpace(wert))
        {
            return;
        }

        var art = await db.Q<Merkmalart>().Where(m => m.Schluessel == schluessel).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(abbruch);
        if (art is not null)
        {
            db.Add(Zeitachse.Erfassen(new Merkmal { PersonId = kind, MerkmalartId = art.Value, Wert = wert }, ausfuehrung.Heute, null, v));
        }
    }

    /// <summary>Freundeswünsche (Name) den angemeldeten Kindern zuordnen, sobald möglich; sonst bleiben sie „offen“ (FK-03 R4).</summary>
    public async Task<int> WuenscheZuordnenAsync(Guid verfahrenId, CancellationToken abbruch = default)
    {
        var kinder = await db.Q<Anmeldung>().Where(a => a.VerfahrenId == verfahrenId).Select(a => a.KindId).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, ausfuehrung.Heute, abbruch);
        var offen = await db.Gueltig<Freundeswunsch>(ausfuehrung.Heute).Where(f => kinder.Contains(f.KindId) && f.GewuenschtesKindId == null && f.Name != null).ToListAsync(abbruch);
        var n = 0;
        Vorgang? v = null;
        foreach (var w in offen)
        {
            var treffer = namen.Values.Where(k => k.Id != w.KindId && $"{k.Vorname} {k.Nachname}".Equals(w.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (treffer.Count == 1)
            {
                v ??= vorgaenge.Neu("Freundeswünsche zugeordnet", Umkehrbarkeit.Umkehrbar);
                var alle = await db.Q<Freundeswunsch>().Where(f => f.KindId == w.KindId && f.Rang == w.Rang).ToListAsync(abbruch);
                db.Anwenden(Zeitachse.Setzen(alle, new Freundeswunsch { KindId = w.KindId, Rang = w.Rang, Name = w.Name, GewuenschtesKindId = treffer[0].Id, Quelle = w.Quelle },
                    ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
                n++;
            }
        }

        await db.SaveChangesAsync(abbruch);
        return n;
    }

    /// <summary>Nachweis geprüft (Sekretariat); sind alle Pflichtnachweise da, wird die Anmeldung „vollständig“ (R1).</summary>
    public async Task<NaechsteSchritte> NachweisAsync(Guid anmeldungId, string art, CancellationToken abbruch = default)
    {
        await PflegenAsync(abbruch);
        var v = vorgaenge.Neu("Nachweis geprüft");
        db.Add(new Nachweis { AnmeldungId = anmeldungId, Art = art, Geprueft = true, VorgangId = v.Id });
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        await db.SaveChangesAsync(abbruch);
        var vorhanden = await db.Q<Nachweis>().Where(n => n.AnmeldungId == anmeldungId && n.Geprueft).Select(n => n.Art).ToListAsync(abbruch);
        var aufgabe = await db.Q<Aufgabe>().Where(a => a.Schluessel == $"Nachweis:{anmeldungId:N}:{art}").Select(a => (Guid?)a.Id).FirstOrDefaultAsync(abbruch);
        if (aufgabe is not null)
        {
            db.Add(new Aufgabenstatuswechsel { AufgabeId = aufgabe.Value, Status = Aufgabenstatus.Erledigt, VorgangId = v.Id, Zeitpunkt = v.Zeitpunkt, BearbeitendePersonId = ausfuehrung.PersonId });
        }

        if (profil.Nachweisarten.All(n => vorhanden.Contains(n.Schluessel)))
        {
            db.Add(new Anmeldestatuswechsel { AnmeldungId = anmeldungId, Status = Anmeldestatus.Vollstaendig, VorgangId = v.Id });
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Nachweis gespeichert.", new Folgeschritt("Nächste Anmeldung", "aufnahme", true));
    }

    public async Task HaertefallAsync(Guid anmeldungId, string grund, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Härtefälle stellt die Schulleitung fest.", "Schulleitung");
        }

        vorgaenge.Neu("Härtefall festgestellt", Umkehrbarkeit.Umkehrbar, grund);
        (await db.Q<Anmeldung>().SingleAsync(a => a.Id == anmeldungId, abbruch)).Haertefall = true;
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<NaechsteSchritte> AnmeldungSchliessenAsync(CancellationToken abbruch = default)
    {
        await PflegenAsync(abbruch);
        var verfahren = await VerfahrenAsync(abbruch);
        var v = vorgaenge.Neu("Anmeldung geschlossen");
        db.Add(new Verfahrensstatuswechsel { VerfahrenId = verfahren.Id, Status = Verfahrensstatus.AnmeldungGeschlossen, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Anmeldung geschlossen.", new Folgeschritt("Trockenlauf der Entscheidung", "aufnahme", true));
    }

    /// <summary>Anmeldestand (UC-3403): Zahlen, freie Plätze mit Bandbreite, Geschwister, Wünsche; Einzelheiten nach Rechten.</summary>
    public async Task<Verfahrensstand> StandAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Aufnahme, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var verfahren = await VerfahrenAsync(abbruch);
        var status = await StatusAsync(verfahren.Id, abbruch);
        var kapazitaet = await db.Gueltig<Kapazitaetsvorgabe>(ausfuehrung.Heute).Where(k => k.VerfahrenId == verfahren.Id).SumAsync(k => k.Plaetze, abbruch);
        var prognose = await db.Gueltig<Wiederholerprognose>(ausfuehrung.Heute).SingleAsync(p => p.VerfahrenId == verfahren.Id, abbruch);
        var anmeldungen = await db.Q<Anmeldung>().Where(a => a.VerfahrenId == verfahren.Id).ToListAsync(abbruch);
        var stati = await AnmeldestatusAsync(anmeldungen.Select(a => a.Id).ToList(), abbruch);
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        var nachweise = await db.Q<Nachweis>().Where(n => anmeldungen.Select(a => a.Id).Contains(n.AnmeldungId) && n.Geprueft).ToListAsync(abbruch);
        var bewerbungen = await BewerbungenAsync(verfahren, anmeldungen, abbruch);
        var kurz = await verzeichnis.KurzAsync(anmeldungen.Select(a => a.KindId), ausfuehrung.Heute, abbruch);
        var wuensche = await db.Gueltig<Freundeswunsch>(ausfuehrung.Heute).Where(f => anmeldungen.Select(a => a.KindId).Contains(f.KindId)).ToListAsync(abbruch);
        var zeilen = anmeldungen.Select(a => new Anmeldezeile(a.Id, a.KindId, kurz[a.KindId].Sortiername(), stati.GetValueOrDefault(a.Id),
            profil.Nachweisarten.Where(n => nachweise.All(x => x.AnmeldungId != a.Id || x.Art != n.Schluessel)).Select(n => n.Text).ToList(),
            bewerbungen.First(b => b.AnmeldungId == a.Id).Geschwister, bewerbungen.First(b => b.AnmeldungId == a.Id).SchulwegMeter,
            wuensche.Where(w => w.KindId == a.KindId).OrderBy(w => w.Rang).Select(w => w.GewuenschtesKindId is { } g && kurz.TryGetValue(g, out var k) ? $"{k.Anzeigename} ✔" : $"{w.Name} (offen)").ToList(),
            a.Haertefall)).OrderBy(z => z.Kind, StringComparer.Ordinal).ToList();
        var kette = await KetteAsync(verfahren.Id, abbruch);
        var laeufe = await db.Q<Entscheidungslauf>().Where(l => l.VerfahrenId == verfahren.Id).OrderByDescending(l => l.Nummer).ToListAsync(abbruch);
        return new(verfahren, status, kapazitaet, (prognose.Mindestens, prognose.Wahrscheinlich, prognose.Hoechstens), kapazitaet - prognose.Wahrscheinlich, zeilen, kette, laeufe);
    }

    private async Task<List<Kriterium>> KetteAsync(Guid verfahrenId, CancellationToken abbruch) =>
        (await db.Gueltig<Aufnahmekriterium>(ausfuehrung.Heute).Where(k => k.VerfahrenId == verfahrenId).OrderBy(k => k.Reihenfolge).ToListAsync(abbruch))
        .Select(k => new Kriterium(k.Reihenfolge, k.Baustein, k.Parameter, k.Quelle)).ToList();

    /// <summary>Bewerbungen für die Kette: Geschwister aus dem Familienmodell zum Stichtag (R4), Schulweg per Geokodierung (R5).</summary>
    private async Task<List<Bewerbung>> BewerbungenAsync(Aufnahmeverfahren verfahren, List<Anmeldung> anmeldungen, CancellationToken abbruch)
    {
        var schulanschrift = await db.Gueltig<Domain.Mandanten.Schulangaben>(ausfuehrung.Heute).Where(s => s.SchuleId == verfahren.SchuleId).Select(s => s.Strasse + ", " + s.Ort).FirstAsync(abbruch);
        var liste = new List<Bewerbung>();
        foreach (var a in anmeldungen)
        {
            var geschwister = await familie.GeschwisterAsync(a.KindId, verfahren.Stichtag, verfahren.SchuleId, abbruch);
            var gName = geschwister.Count > 0 ? (await verzeichnis.KurzAsync(geschwister[0].GeschwisterId, ausfuehrung.Heute, abbruch)) is var g ? $"{g.Vorname} ({g.Klasse})" : null : null;
            if (gName is null)
            {
                // Vorschlag aus gemeinsamem Sorgeberechtigten genügt bei der Anmeldung (bestätigt durch das Sekretariat beim Termin)
                var vorschlag = (await familie.GeschwistervorschlaegeAsync(a.KindId, ausfuehrung.Heute, abbruch)).FirstOrDefault();
                if (vorschlag != default && await db.Gueltig<Zugehoerigkeit>(verfahren.Stichtag).AnyAsync(z => z.PersonId == vorschlag.KindB && z.SchuleId == verfahren.SchuleId
                                                                                                            && z.Art == Zugehoerigkeitsart.Schueler, abbruch))
                {
                    var k = await verzeichnis.KurzAsync(vorschlag.KindB, ausfuehrung.Heute, abbruch);
                    gName = $"{k.Vorname} ({k.Klasse})";
                }
            }

            var haushalt = await db.Gueltig<Haushaltsmitgliedschaft>(ausfuehrung.Heute).Where(h => h.PersonId == a.KindId).Select(h => h.HaushaltId).FirstOrDefaultAsync(abbruch);
            var anschrift = await db.Gueltig<Anschrift>(ausfuehrung.Heute).Where(x => x.HaushaltId == haushalt).Select(x => x.Strasse + ", " + x.Ort).FirstOrDefaultAsync(abbruch);
            var weg = anschrift is null ? null : await geo.SchulwegMeterAsync(anschrift, schulanschrift, abbruch);
            var kern = await db.Gueltig<Personenkern>(ausfuehrung.Heute).FirstOrDefaultAsync(k => k.PersonId == a.KindId, abbruch);
            liste.Add(new Bewerbung(a.Id, a.KindId.ToString(), a.Haertefall, gName, weg, kern?.Geschlecht == Geschlecht.Weiblich));
        }

        return liste;
    }

    /// <summary>Entscheidungslauf als Trockenlauf oder verbindlich (R7); Wahl der Prognose wird gespeichert (R2).</summary>
    public async Task<(Entscheidungslauf Lauf, IReadOnlyList<Laufzeile> Ergebnis, IReadOnlyList<string> Hinweise)> LaufAsync(string prognosewahl, bool verbindlich, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Koordination))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Entscheidungsläufe starten Schulleitung und Koordination.", "Schulleitung, Koordination");
        }

        var verfahren = await VerfahrenAsync(abbruch);
        var status = await StatusAsync(verfahren.Id, abbruch);
        if (status == Verfahrensstatus.AnmeldungOffen)
        {
            throw new FachlicherFehler("ANMELDUNG_OFFEN", "Bitte zuerst die Anmeldung schließen.", null, new Sprungziel("Anmeldung schließen", "aufnahme"));
        }

        if (status is Verfahrensstatus.Entschieden or Verfahrensstatus.Abgeschlossen)
        {
            throw new FachlicherFehler("SCHON_ENTSCHIEDEN", "Das Verfahren ist verbindlich entschieden; Änderungen nur über Nachrücken oder Korrektur mit Grund.");
        }

        var anmeldungen = await db.Q<Anmeldung>().Where(a => a.VerfahrenId == verfahren.Id).ToListAsync(abbruch);
        var stati = await AnmeldestatusAsync(anmeldungen.Select(a => a.Id).ToList(), abbruch);
        anmeldungen = anmeldungen.Where(a => stati.GetValueOrDefault(a.Id) is not Anmeldestatus.Zurueckgezogen).ToList();
        var kapazitaet = await db.Gueltig<Kapazitaetsvorgabe>(ausfuehrung.Heute).Where(k => k.VerfahrenId == verfahren.Id).SumAsync(k => k.Plaetze, abbruch);
        var prognose = await db.Gueltig<Wiederholerprognose>(ausfuehrung.Heute).SingleAsync(p => p.VerfahrenId == verfahren.Id, abbruch);
        var abzug = prognosewahl switch { "Mindestens" => prognose.Mindestens, "Hoechstens" => prognose.Hoechstens, _ => prognose.Wahrscheinlich };
        var los = await db.Q<Losprotokoll>().Where(l => l.VerfahrenId == verfahren.Id).OrderByDescending(l => l.Id).FirstOrDefaultAsync(abbruch);
        var ergebnis = Kriterienkette.Anwenden(await BewerbungenAsync(verfahren, anmeldungen, abbruch), await KetteAsync(verfahren.Id, abbruch), kapazitaet - abzug, los?.Zufallswert);
        if (verbindlich && ergebnis.LosNoetig)
        {
            throw new FachlicherFehler("LOS_NOETIG", "Verbindlich entscheiden nicht möglich: Gleichstand an der Grenze, bitte zuerst Losverfahren mit Protokoll durchführen.");
        }

        var v = vorgaenge.Neu(verbindlich ? "Entscheidungslauf (verbindlich, wartet auf Freigabe)" : "Entscheidungslauf (Trockenlauf)", Umkehrbarkeit.Umkehrbar);
        var nummer = (await db.Q<Entscheidungslauf>().Where(l => l.VerfahrenId == verfahren.Id).MaxAsync(l => (int?)l.Nummer, abbruch) ?? 0) + 1;
        var lauf = new Entscheidungslauf { VerfahrenId = verfahren.Id, Nummer = nummer, Verbindlich = verbindlich, Wissenszeit = v.Zeitpunkt, Prognosewahl = prognosewahl,
            Plaetze = kapazitaet - abzug, Zufallswert = los?.Zufallswert, VorgangId = v.Id };
        db.Add(lauf);
        var kurz = await verzeichnis.KurzAsync(anmeldungen.Select(a => a.KindId), ausfuehrung.Heute, abbruch);
        var zeilen = new List<Laufzeile>();
        foreach (var e in ergebnis.Ergebnisse)
        {
            db.Add(new Laufergebnis { LaufId = lauf.Id, AnmeldungId = e.AnmeldungId, Ergebnis = e.Aufgenommen ? Laufergebnisart.Aufgenommen : Laufergebnisart.Nachrueckliste,
                Rang = e.Rang, EntscheidendesKriterium = e.EntscheidendesKriterium, Begruendung = e.Begruendung });
            var kind = anmeldungen.First(a => a.Id == e.AnmeldungId).KindId;
            zeilen.Add(new(e.AnmeldungId, kurz[kind].Sortiername(), e.Aufgenommen, e.Rang, e.EntscheidendesKriterium, e.Begruendung));
        }

        await db.SaveChangesAsync(abbruch);
        return (lauf, zeilen, ergebnis.Hinweise);
    }

    /// <summary>Losverfahren mit Protokoll (R6): Zufallswert öffentlich bestimmt, Zeugen, Ort; Startwert eines deterministischen Verfahrens.</summary>
    public async Task<NaechsteSchritte> LosprotokollAsync(long zufallswert, string zeugen, string ort, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Das Losverfahren führt die Schulleitung durch.", "Schulleitung");
        }

        if (string.IsNullOrWhiteSpace(zeugen))
        {
            throw new FachlicherFehler("ZEUGEN_FEHLEN", "Ein Losverfahren ist nur mit Zeugen und Protokoll möglich (FA-3405).");
        }

        var verfahren = await VerfahrenAsync(abbruch);
        var v = vorgaenge.Neu("Losverfahren protokolliert", Umkehrbarkeit.NurKorrigierbar);
        db.Add(new Losprotokoll { VerfahrenId = verfahren.Id, Zufallswert = zufallswert, Verfahren = "Mischen mit Startwert (System.Random, Startwert = gezogene Zahl)", Zeugen = zeugen, Ort = ort, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Losprotokoll gespeichert. Derselbe Zufallswert ergibt immer dasselbe Ergebnis.", new Folgeschritt("Verbindlichen Lauf vorbereiten", "aufnahme", true));
    }

    /// <summary>Vier-Augen-Freigabe des verbindlichen Laufs (R7): zwei Personen der Schulleitung mit zweitem Faktor; die zweite setzt die Ergebnisse.</summary>
    public async Task<NaechsteSchritte> FreigebenAsync(Guid laufId, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung) || !ausfuehrung.ZweiterFaktor)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Verbindlich entscheiden zwei Personen der Schulleitung mit zweitem Faktor.", "Schulleitung");
        }

        var lauf = await db.Q<Entscheidungslauf>().SingleAsync(l => l.Id == laufId, abbruch);
        if (!lauf.Verbindlich)
        {
            throw new FachlicherFehler("NUR_TROCKENLAUF", "Dieser Lauf ist ein Trockenlauf. Bitte einen verbindlichen Lauf starten.");
        }

        var freigaben = await db.Q<LaufFreigabe>().Where(f => f.LaufId == laufId).Select(f => f.PersonId).ToListAsync(abbruch);
        if (freigaben.Contains(ausfuehrung.Person))
        {
            throw new FachlicherFehler("SCHON_FREIGEGEBEN", "Die zweite Freigabe muss eine andere Person erteilen.");
        }

        var v = vorgaenge.Neu("Aufnahmeentscheidung freigegeben", Umkehrbarkeit.NurKorrigierbar);
        db.Add(new LaufFreigabe { LaufId = laufId, PersonId = ausfuehrung.Person, VorgangId = v.Id });
        if (freigaben.Count == 0)
        {
            await db.SaveChangesAsync(abbruch);
            return NaechsteSchritte.Mit("Erste Freigabe erteilt; eine zweite Person der Schulleitung muss freigeben.", new Folgeschritt("Zur Übersicht", "aufnahme", true));
        }

        var verbindlich = vorgaenge.Neu("Aufnahme verbindlich entschieden", Umkehrbarkeit.NurKorrigierbar);
        foreach (var e in await db.Q<Laufergebnis>().Where(e => e.LaufId == laufId).ToListAsync(abbruch))
        {
            db.Add(new Anmeldestatuswechsel { AnmeldungId = e.AnmeldungId, Status = e.Ergebnis == Laufergebnisart.Aufgenommen ? Anmeldestatus.Aufgenommen : Anmeldestatus.Abgelehnt, VorgangId = verbindlich.Id });
        }

        db.Add(new Verfahrensstatuswechsel { VerfahrenId = lauf.VerfahrenId, Status = Verfahrensstatus.Entschieden, VorgangId = verbindlich.Id });
        vorgaenge.Ereignis(verbindlich, Ereignisarten.AufnahmeVerbindlich, "Entscheidungslauf", laufId);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Aufnahme verbindlich entschieden.", new Folgeschritt("Bescheide erzeugen", "aufnahme?bescheide=1", true));
    }

    /// <summary>
    /// Bescheide (UC-3406, R8): je Anmeldung ein eingefrorenes Dokument mit Rechtsbehelfsbelehrung ⚑; Stapel-Signatur im Browser (eine Bestätigung,
    /// die Prüfwerte werden nacheinander signiert). Liefert die Prüfwerte.
    /// </summary>
    public async Task<IReadOnlyList<(Guid DokumentId, string Pruefwert)>> BescheideVorbereitenAsync(CancellationToken abbruch = default)
    {
        await PflegenAsync(abbruch);
        var verfahren = await VerfahrenAsync(abbruch);
        var lauf = await db.Q<Entscheidungslauf>().Where(l => l.VerfahrenId == verfahren.Id && l.Verbindlich).OrderByDescending(l => l.Nummer).FirstAsync(abbruch);
        var ergebnisse = await db.Q<Laufergebnis>().Where(e => e.LaufId == lauf.Id).ToListAsync(abbruch);
        var vorhanden = await db.Q<Dokument>().Where(d => d.Art == Dokumentart.BescheidAufnahme).Select(d => d.BezugId).ToListAsync(abbruch);
        var frist = (await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.AnnahmefristTage, ausfuehrung.Heute, abbruch)).AlsZahl;
        var v = vorgaenge.Neu("Bescheide Aufnahme erstellt", Umkehrbarkeit.NurKorrigierbar);
        var liste = new List<(Guid, string)>();
        foreach (var e in ergebnisse.Where(e => !vorhanden.Contains(e.AnmeldungId)))
        {
            var a = await db.Q<Anmeldung>().SingleAsync(x => x.Id == e.AnmeldungId, abbruch);
            var kind = await verzeichnis.KurzAsync(a.KindId, ausfuehrung.Heute, abbruch);
            var text = e.Ergebnis == Laufergebnisart.Aufgenommen
                ? $"{kind.Anzeigename} wird zum {verfahren.Stichtag:dd.MM.yyyy} in die Klasse 1 aufgenommen.\n\nBitte bestätigen Sie die Annahme des Platzes innerhalb von {frist} Tagen in der App oder im Sekretariat."
                : $"Für {kind.Anzeigename} können wir zum {verfahren.Stichtag:dd.MM.yyyy} leider keinen Platz anbieten ({e.Begruendung}).\n\nIhr Kind steht auf der Nachrückliste. Rechtsbehelfsbelehrung: Gegen diesen Bescheid kann innerhalb eines Monats Widerspruch erhoben werden. ⚑ prüfen";
            var d = await dokumente.ErzeugenAsync(v, Dokumentart.BescheidAufnahme, "Anmeldung", a.Id, ausfuehrung.Heute,
                e.Ergebnis == Laufergebnisart.Aufgenommen ? "Bescheid: Aufnahme" : "Bescheid: Nachrückliste", text,
                "Persönlich signiert. Keine qualifizierte elektronische Signatur, kein Ersatz der Schriftform (FA-2113).", abbruch: abbruch);
            liste.Add((d.Id, d.Pruefsumme));
        }

        await db.SaveChangesAsync(abbruch);
        return liste;
    }

    /// <summary>Signierte Bescheide versenden: an alle Sorgeberechtigten mit Zustellbefugnis (R8), Bestätigung „mindestens ein Sorgeberechtigter“.</summary>
    public async Task<NaechsteSchritte> BescheideVersendenAsync(Guid zertifikatId, IReadOnlyList<(Guid DokumentId, byte[] Signatur)> signaturen, CancellationToken abbruch = default)
    {
        await PflegenAsync(abbruch);
        var v = vorgaenge.Neu("Bescheide Aufnahme versendet", Umkehrbarkeit.NachAussenWirksam);
        foreach (var (dokumentId, sigwert) in signaturen)
        {
            var d = await db.Q<Dokument>().SingleAsync(x => x.Id == dokumentId, abbruch);
            var sig = await signatur.PersoenlichAsync(zertifikatId, "Dokument", d.Id, d.Pruefsumme, sigwert, "Schulleitung", abbruch);
            var a = await db.Q<Anmeldung>().SingleAsync(x => x.Id == d.BezugId, abbruch);
            foreach (var b in await familie.BefugteAsync(a.KindId, Befugnis.Zustellung, ausfuehrung.Heute, abbruch))
            {
                await postausgang.SendenAsync(v, Ausgangskanal.Mail, b.PersonId, b.PersonId is { } p ? Pseudonym.Person(p) : "Organisation", d.Titel, d.Inhalt, sig, d.Id, abbruch);
            }
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"{signaturen.Count} Bescheide signiert und versendet.", new Folgeschritt("Übergabe an den Schuljahreswechsel", "schuljahreswechsel", true));
    }

    /// <summary>Platz absagen (Eltern oder Sekretariat) → erste Anmeldung der Nachrückliste erhält automatisch ein Nachrückangebot (R9).</summary>
    public async Task<NaechsteSchritte> AbsagenAsync(Guid anmeldungId, CancellationToken abbruch = default)
    {
        var a = await db.Q<Anmeldung>().SingleAsync(x => x.Id == anmeldungId, abbruch);
        var (darf, _) = await familie.DarfAsync(ausfuehrung.Person, a.KindId, Befugnis.Einwilligung, ausfuehrung.Heute, abbruch);
        if (!darf && !await rechte.HatRolleAsync(Rolle.Sekretariat, Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEINE_BEFUGNIS", "Absagen können Sorgeberechtigte oder das Sekretariat.");
        }

        var v = vorgaenge.Neu("Platz abgesagt");
        db.Add(new Anmeldestatuswechsel { AnmeldungId = a.Id, Status = Anmeldestatus.Zurueckgezogen, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        var nachgerueckt = await NachrueckenAsync(a.VerfahrenId, abbruch);
        return NaechsteSchritte.Mit(nachgerueckt is null ? "Absage gespeichert." : "Absage gespeichert; die erste Anmeldung der Nachrückliste hat automatisch ein Angebot erhalten.",
            new Folgeschritt("Zur Übersicht", "aufnahme", true));
    }

    private async Task<Guid?> NachrueckenAsync(Guid verfahrenId, CancellationToken abbruch)
    {
        var lauf = await db.Q<Entscheidungslauf>().Where(l => l.VerfahrenId == verfahrenId && l.Verbindlich).OrderByDescending(l => l.Nummer).FirstOrDefaultAsync(abbruch);
        if (lauf is null)
        {
            return null;
        }

        var liste = await db.Q<Laufergebnis>().Where(e => e.LaufId == lauf.Id && e.Ergebnis == Laufergebnisart.Nachrueckliste).OrderBy(e => e.Rang).ToListAsync(abbruch);
        var stati = await AnmeldestatusAsync(liste.Select(e => e.AnmeldungId).ToList(), abbruch);
        var naechste = liste.FirstOrDefault(e => stati.GetValueOrDefault(e.AnmeldungId) == Anmeldestatus.Abgelehnt);
        if (naechste is null)
        {
            return null;
        }

        var schule = ausfuehrung.Schule;
        var kontext = (ausfuehrung.KontoId, ausfuehrung.PersonId, ausfuehrung.Kanal, ausfuehrung.Regel);
        ausfuehrung.AlsAutomatik(schule, "Nachrücken", ausfuehrung.Kontext);
        var v = vorgaenge.Neu("Nachrückangebot", Umkehrbarkeit.NachAussenWirksam);
        db.Add(new Anmeldestatuswechsel { AnmeldungId = naechste.AnmeldungId, Status = Anmeldestatus.Nachgerueckt, VorgangId = v.Id });
        var a = await db.Q<Anmeldung>().SingleAsync(x => x.Id == naechste.AnmeldungId, abbruch);
        var titel = "Nachrückangebot";
        var text = "Für Ihr Kind ist ein Platz frei geworden. Bitte bestätigen Sie die Annahme innerhalb der Frist.";
        var sig = await signatur.SiegelnAsync(schule, "Postausgang", a.Id, Pruefwerte.VonText(titel, text), abbruch);
        foreach (var b in await familie.BefugteAsync(a.KindId, Befugnis.Zustellung, ausfuehrung.Heute, abbruch))
        {
            await postausgang.SendenAsync(v, Ausgangskanal.Mail, b.PersonId, b.PersonId is { } p ? Pseudonym.Person(p) : "Organisation", titel, text, sig, null, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        (ausfuehrung.KontoId, ausfuehrung.PersonId, ausfuehrung.Kanal, ausfuehrung.Regel) = kontext;
        return a.Id;
    }
}
