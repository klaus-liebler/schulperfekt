using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Vertretung;
using Webkern.Kalender;

namespace SchulPerfekt.Application.Stundenplan;

/// <summary>Art eines Kalendertags mit Bezeichnung (FK-04 R4).</summary>
public sealed record Kalendertag(DateOnly Datum, Kalendertagart Art, string Bezeichnung)
{
    public bool Unterricht => Art is Kalendertagart.Unterrichtstag or Kalendertagart.Sondertag or Kalendertagart.Termin;
}

/// <summary>Eine Stunde im Tagesplan (berechnete Sicht aus Kalender, Planstand und Vertretungen, FK-04).</summary>
public sealed record Planstunde(
    Guid StundeninstanzId,
    DateOnly Datum,
    int Stunde,
    TimeOnly Beginn,
    TimeOnly Ende,
    Guid UnterrichtId,
    Guid PlanstandId,
    string Fach,
    string FachName,
    IReadOnlyList<Guid> Lerngruppen,
    string Lerngruppentext,
    int? Jahrgang,
    IReadOnlyList<Guid> Lehrkraefte,
    string LehrkraftKuerzel,
    Guid? RaumId,
    string Raum,
    Massnahmenart? Massnahme,
    Guid? VertretungPersonId,
    string? VertretungKuerzel,
    string? Hinweis,
    Guid? MassnahmeId)
{
    public bool Entfaellt => Massnahme is Massnahmenart.Entfall or Massnahmenart.Verlegung;

    /// <summary>Wer die Stunde tatsächlich hält (Vertretung, sonst die Lehrkraft laut Plan).</summary>
    public IReadOnlyList<Guid> HaltendePersonen => VertretungPersonId is { } v ? [v] : Massnahme is null ? Lehrkraefte : [];
}

/// <summary>Unterschied zweier Planstände für den Importvergleich (UC-304 Schritt 3).</summary>
public sealed record Planunterschied(string Art, string Text);

/// <summary>Prüfbefund beim Import (UC-304 Schritt 4).</summary>
public sealed record Importbefund(bool Blockierend, string Text);

public sealed record Importergebnis(Guid PlanstandId, IReadOnlyList<Planunterschied> Unterschiede, IReadOnlyList<Importbefund> Befunde, IReadOnlyList<string> UnbekannteSchluessel);

/// <summary>Soll/Ist der Unterrichtsverteilung (FK-04 R6) je Lehrkraft.</summary>
public sealed record SollIst(Guid PersonId, string Kuerzel, decimal Soll, decimal Ist);

/// <summary>Schuljahr, Kalender, Zeitraster, Planstände und Tagesplan (FK-04).</summary>
public sealed class StundenplanDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    Schulregeln regeln)
{
    public async Task<Schuljahr?> SchuljahrAsync(Guid schuleId, DateOnly tag, CancellationToken abbruch = default) =>
        await db.Q<Schuljahr>().Where(s => s.SchuleId == schuleId && s.Beginn <= tag && s.Ende >= tag).SingleOrDefaultAsync(abbruch);

    /// <summary>Art des Tages laut freigegebenem Kalenderstand; Wochenende ist unterrichtsfrei.</summary>
    public async Task<Kalendertag> KalendertagAsync(Guid schuleId, DateOnly tag, Guid? lerngruppeId = null, CancellationToken abbruch = default)
    {
        if (tag.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            return new(tag, Kalendertagart.Ferien, "Wochenende");
        }

        var sj = await SchuljahrAsync(schuleId, tag, abbruch);
        if (sj is null)
        {
            return new(tag, Kalendertagart.Ferien, "kein Schuljahr angelegt");
        }

        var stand = await db.Q<Kalenderstand>().Where(k => k.SchuljahrId == sj.Id && k.Status == Planstatus.Freigegeben).OrderByDescending(k => k.Nummer)
            .Select(k => (Guid?)k.Id).FirstOrDefaultAsync(abbruch);
        var eintraege = await db.Q<Kalendereintrag>().Where(e => e.KalenderstandId == stand && e.Von <= tag && e.Bis >= tag).ToListAsync(abbruch);
        var frei = eintraege.FirstOrDefault(e => e.Art is Kalendertagart.Ferien or Kalendertagart.Feiertag or Kalendertagart.BeweglicherFerientag or Kalendertagart.PaedagogischerTag);
        if (frei is not null)
        {
            return new(tag, frei.Art, frei.Bezeichnung);
        }

        var sonder = eintraege.FirstOrDefault(e => e.Art == Kalendertagart.Sondertag);
        return sonder is null ? new(tag, Kalendertagart.Unterrichtstag, eintraege.FirstOrDefault()?.Bezeichnung ?? "Unterrichtstag") : new(tag, sonder.Art, sonder.Bezeichnung);
    }

    /// <summary>Gültiger Planstand am Tag (R1: höchstens einer; der neueste freigegebene mit Beginn ≤ Tag).</summary>
    public async Task<Planstand?> PlanstandAsync(Guid schuleId, DateOnly tag, CancellationToken abbruch = default) =>
        await db.Q<Planstand>().Where(p => p.SchuleId == schuleId && p.Status == Planstatus.Freigegeben && p.GueltigAb <= tag)
            .OrderByDescending(p => p.GueltigAb).ThenByDescending(p => p.Nummer).FirstOrDefaultAsync(abbruch);

    /// <summary>A-/B-Woche: ungerade Kalenderwoche = A (Schulregel ⚑, Ferienwochen werden in Phase 1 nicht übersprungen).</summary>
    public static Wochenregel Woche(DateOnly tag) => ISOWeek.GetWeekOfYear(tag.ToDateTime(TimeOnly.MinValue)) % 2 == 1 ? Wochenregel.AWoche : Wochenregel.BWoche;

    /// <summary>Tagesplan einer Schule (alle Stunden) mit freigegebenen Vertretungen.</summary>
    public async Task<IReadOnlyList<Planstunde>> TagesplanAsync(Guid schuleId, DateOnly tag, CancellationToken abbruch = default)
    {
        var kalender = await KalendertagAsync(schuleId, tag, null, abbruch);
        if (!kalender.Unterricht)
        {
            return [];
        }

        var plan = await PlanstandAsync(schuleId, tag, abbruch);
        if (plan is null)
        {
            return [];
        }

        var woche = Woche(tag);
        var eintraege = await db.Q<Planeintrag>().Where(e => e.PlanstandId == plan.Id && e.Wochentag == tag.DayOfWeek
                                                             && (e.Wochenregel == Wochenregel.JedeWoche || e.Wochenregel == woche)).ToListAsync(abbruch);
        var uids = eintraege.Select(e => e.UnterrichtId).Distinct().ToList();
        var unterricht = await db.Q<Domain.Stundenplan.Unterricht>().Where(u => uids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, abbruch);
        var fachIds = unterricht.Values.Select(u => u.FachId).Distinct().ToList();
        var faecher = await db.Gueltig<Fachangaben>(tag).Where(f => fachIds.Contains(f.FachId)).ToDictionaryAsync(f => f.FachId, abbruch);
        var gruppen = await db.Gueltig<UnterrichtLerngruppe>(tag).Where(g => uids.Contains(g.UnterrichtId)).ToListAsync(abbruch);
        var gruppenIds = gruppen.Select(g => g.LerngruppeId).Distinct().ToList();
        var gruppenAngaben = await db.Gueltig<Lerngruppenangaben>(tag).Where(a => gruppenIds.Contains(a.LerngruppeId)).ToDictionaryAsync(a => a.LerngruppeId, abbruch);
        var lehrkraefte = await db.Gueltig<UnterrichtLehrkraft>(tag).Where(l => uids.Contains(l.UnterrichtId)).ToListAsync(abbruch);
        var kuerzel = await verzeichnis.KuerzelAsync(schuleId, tag, abbruch);
        var raumIds = eintraege.Where(e => e.RaumId != null).Select(e => e.RaumId!.Value).Distinct().ToList();
        var raeume = await db.Gueltig<Raumangaben>(tag).Where(r => raumIds.Contains(r.RaumId)).ToDictionaryAsync(r => r.RaumId, r => r.Name, abbruch);
        var zeiten = await ZeitfensterAsync(schuleId, tag, abbruch);
        var massnahmen = await MassnahmenAsync(schuleId, tag, abbruch);
        var stunden = new List<Planstunde>();
        foreach (var e in eintraege)
        {
            var u = unterricht[e.UnterrichtId];
            var lg = gruppen.Where(g => g.UnterrichtId == u.Id).Select(g => g.LerngruppeId).ToList();
            var lk = lehrkraefte.Where(l => l.UnterrichtId == u.Id).Select(l => l.PersonId).ToList();
            var id = Stundeninstanz.IdFuer(tag, e.Stunde, u.Id);
            var m = massnahmen.GetValueOrDefault(id);
            var z = zeiten.GetValueOrDefault(e.Stunde);
            stunden.Add(new Planstunde(id, tag, e.Stunde, z.Beginn, z.Ende, u.Id, plan.Id, faecher.GetValueOrDefault(u.FachId)?.Kuerzel ?? "?",
                faecher.GetValueOrDefault(u.FachId)?.Name ?? "?", lg, string.Join(", ", lg.Select(g => gruppenAngaben.GetValueOrDefault(g)?.Name ?? "?")),
                lg.Select(g => gruppenAngaben.GetValueOrDefault(g)?.Jahrgang).FirstOrDefault(j => j is not null), lk,
                string.Join(", ", lk.Select(p => kuerzel.GetValueOrDefault(p, "?"))), m?.RaumId ?? e.RaumId,
                (m?.RaumId ?? e.RaumId) is { } r ? raeume.GetValueOrDefault(r) ?? await RaumnameAsync(r, tag, abbruch) : "",
                m?.Art, m?.LehrkraftId, m?.LehrkraftId is { } v ? kuerzel.GetValueOrDefault(v) : null, m?.Hinweis, m?.Id));
        }

        return stunden.OrderBy(s => s.Stunde).ThenBy(s => s.Lerngruppentext, StringComparer.Ordinal).ToList();
    }

    private async Task<string> RaumnameAsync(Guid raumId, DateOnly tag, CancellationToken abbruch) =>
        await db.Gueltig<Raumangaben>(tag).Where(r => r.RaumId == raumId).Select(r => r.Name).FirstOrDefaultAsync(abbruch) ?? "";

    /// <summary>Maßnahmen des neuesten freigegebenen Vertretungsplanstands des Tages je Stundeninstanz.</summary>
    public async Task<Dictionary<Guid, Massnahme>> MassnahmenAsync(Guid schuleId, DateOnly tag, CancellationToken abbruch = default)
    {
        var stand = await db.Q<Vertretungsplanstand>().Where(v => v.SchuleId == schuleId && v.Datum == tag && v.Status == Planstatus.Freigegeben)
            .OrderByDescending(v => v.Nummer).Select(v => (Guid?)v.Id).FirstOrDefaultAsync(abbruch);
        return stand is null ? [] : await db.Q<Massnahme>().Where(m => m.VertretungsplanstandId == stand).ToDictionaryAsync(m => m.StundeninstanzId, abbruch);
    }

    public async Task<Dictionary<int, (TimeOnly Beginn, TimeOnly Ende)>> ZeitfensterAsync(Guid schuleId, DateOnly tag, CancellationToken abbruch = default)
    {
        var zuordnung = await db.Gueltig<Rasterzuordnung>(tag).Where(r => r.SchuleId == schuleId).Select(r => r.ZeitrasterId).FirstOrDefaultAsync(abbruch);
        return await db.Gueltig<Zeitfenster>(tag).Where(z => z.ZeitrasterId == zuordnung && z.Art == Zeitfensterart.Stunde)
            .ToDictionaryAsync(z => z.Nummer, z => (z.Beginn, z.Ende), abbruch);
    }

    /// <summary>Persönlicher Tagesplan (UC-307): Lehrkraft eigene Stunden inkl. Vertretungen, Schüler/in eigene Lerngruppen.</summary>
    public async Task<IReadOnlyList<Planstunde>> PersoenlichAsync(Guid personId, DateOnly tag, CancellationToken abbruch = default)
    {
        var schule = ausfuehrung.Schule;
        var alle = await TagesplanAsync(schule, tag, abbruch);
        var gruppen = await LerngruppenVonAsync(personId, tag, abbruch);
        return alle.Where(s => s.Lehrkraefte.Contains(personId) || s.VertretungPersonId == personId || s.Lerngruppen.Any(gruppen.Contains)).ToList();
    }

    /// <summary>Lerngruppen einer Person: ausdrücklich und abgeleitet aus der Klasse (Kurs nimmt Klasse geschlossen auf).</summary>
    public async Task<IReadOnlySet<Guid>> LerngruppenVonAsync(Guid personId, DateOnly tag, CancellationToken abbruch = default)
    {
        var direkt = await db.Gueltig<Lerngruppenmitgliedschaft>(tag).Where(m => m.PersonId == personId).Select(m => m.LerngruppeId).ToListAsync(abbruch);
        var abgeleitet = await db.Gueltig<Lerngruppenableitung>(tag).Where(a => direkt.Contains(a.QuellKlasseId)).Select(a => a.LerngruppeId).ToListAsync(abbruch);
        return direkt.Concat(abgeleitet).ToHashSet();
    }

    /// <summary>Mitglieder einer Lerngruppe am Tag (ausdrücklich plus aus Quellklassen abgeleitet).</summary>
    public async Task<IReadOnlyList<Guid>> MitgliederAsync(Guid lerngruppeId, DateOnly tag, CancellationToken abbruch = default)
    {
        var quellen = await db.Gueltig<Lerngruppenableitung>(tag).Where(a => a.LerngruppeId == lerngruppeId).Select(a => a.QuellKlasseId).ToListAsync(abbruch);
        return await db.Gueltig<Lerngruppenmitgliedschaft>(tag).Where(m => m.LerngruppeId == lerngruppeId || quellen.Contains(m.LerngruppeId))
            .Select(m => m.PersonId).Distinct().ToListAsync(abbruch);
    }

    /// <summary>Stundeninstanz speichern, sobald etwas auf sie verweist (R2), mit dem Planstand ihrer Entstehung (FK-00 R4).</summary>
    public async Task<Stundeninstanz> InstanzSicherstellenAsync(Guid stundeninstanzId, DateOnly tag, CancellationToken abbruch = default)
    {
        var vorhanden = await db.Q<Stundeninstanz>().SingleOrDefaultAsync(s => s.Id == stundeninstanzId, abbruch)
                        ?? db.ChangeTracker.Entries<Stundeninstanz>().Select(e => e.Entity).FirstOrDefault(s => s.Id == stundeninstanzId);
        if (vorhanden is not null)
        {
            return vorhanden;
        }

        var stunde = (await TagesplanAsync(ausfuehrung.Schule, tag, abbruch)).FirstOrDefault(s => s.StundeninstanzId == stundeninstanzId)
                     ?? throw new FachlicherFehler("STUNDE_UNBEKANNT", "Diese Stunde gibt es im gültigen Plan nicht (mehr).");
        var neu = new Stundeninstanz { Id = stundeninstanzId, SchuleId = ausfuehrung.Schule, Datum = tag, Stunde = stunde.Stunde, UnterrichtId = stunde.UnterrichtId, PlanstandId = stunde.PlanstandId };
        db.Add(neu);
        return neu;
    }

    // ---------- Kalender (UC-301) ----------

    public async Task<IReadOnlyList<Kalendereintrag>> KalenderAsync(Guid schuljahrId, CancellationToken abbruch = default)
    {
        var stand = await db.Q<Kalenderstand>().Where(k => k.SchuljahrId == schuljahrId).OrderByDescending(k => k.Nummer).Select(k => (Guid?)k.Id).FirstOrDefaultAsync(abbruch);
        return await db.Q<Kalendereintrag>().Where(e => e.KalenderstandId == stand).OrderBy(e => e.Von).ToListAsync(abbruch);
    }

    public async Task<IReadOnlyList<Schuljahr>> SchuljahreAsync(CancellationToken abbruch = default) =>
        await db.Q<Schuljahr>().Where(s => s.SchuleId == ausfuehrung.Schule).OrderBy(s => s.Beginn).ToListAsync(abbruch);

    /// <summary>Ferien aus den freigegebenen Kalenderständen aller Schuljahre, die den Zeitraum berühren (Beurlaubung am Ferienrand, FK-08).</summary>
    public async Task<IReadOnlyCollection<(DateOnly Von, DateOnly Bis)>> FerienAsync(Guid schuleId, DateOnly von, DateOnly bis, CancellationToken abbruch = default)
    {
        var ferien = await (from s in db.Q<Schuljahr>().Where(s => s.SchuleId == schuleId && s.Beginn <= bis && s.Ende >= von)
                            join k in db.Q<Kalenderstand>().Where(k => k.Status == Planstatus.Freigegeben) on s.Id equals k.SchuljahrId
                            join e in db.Q<Kalendereintrag>().Where(e => e.Art == Kalendertagart.Ferien) on k.Id equals e.KalenderstandId
                            select new { e.Von, e.Bis }).ToListAsync(abbruch);
        return ferien.Select(f => (f.Von, f.Bis)).ToList();
    }

    private Task KalenderFreigebenDarfAsync(CancellationToken abbruch) =>
        rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Stundenplan, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);

    private async Task<(Schuljahr Schuljahr, Kalenderstand? Stand, List<Kalendereintrag> Eintraege)> LetzterKalenderAsync(Guid schuljahrId, CancellationToken abbruch)
    {
        var schuljahr = await db.Q<Schuljahr>().SingleOrDefaultAsync(s => s.Id == schuljahrId && s.SchuleId == ausfuehrung.Schule, abbruch)
                        ?? throw new FachlicherFehler("SCHULJAHR_UNBEKANNT", "Dieses Schuljahr gibt es an dieser Schule nicht.");
        var stand = await db.Q<Kalenderstand>().Where(k => k.SchuljahrId == schuljahrId).OrderByDescending(k => k.Nummer).FirstOrDefaultAsync(abbruch);
        return (schuljahr, stand, stand is null ? [] : await db.Q<Kalendereintrag>().Where(e => e.KalenderstandId == stand.Id).ToListAsync(abbruch));
    }

    /// <summary>R5: Höchstzahl beweglicher Ferientage.</summary>
    private async Task<Freigabe> KalenderPruefenAsync(IEnumerable<Kalendereintrag> eintraege, CancellationToken abbruch)
    {
        var hoechstens = await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.BeweglicheFerientage, ausfuehrung.Heute, abbruch);
        var bewegliche = eintraege.Where(e => e.Art == Kalendertagart.BeweglicherFerientag).Sum(e => Werktage(e.Von, e.Bis));
        return bewegliche <= hoechstens.AlsZahl ? Freigabe.Ja : Freigabe.Nein("FERIENTAGE_UEBERSCHRITTEN",
            $"Kalender kann nicht freigegeben werden: {bewegliche} bewegliche Ferientage, erlaubt sind {hoechstens.Wert} ({hoechstens.Begruendung}).");
    }

    /// <summary>Neuer freigegebener Kalenderstand mit diesen Einträgen; der letzte Stand ist danach abgelöst und bleibt unverändert lesbar.</summary>
    private async Task<Kalenderstand> KalenderFreigebenAsync(Guid schuljahrId, Kalenderstand? alt, IEnumerable<Kalendereintrag> eintraege, string vorgang, CancellationToken abbruch)
    {
        var neu = eintraege.Select(Schulkalender.Kopie).ToList();
        (await KalenderPruefenAsync(neu, abbruch)).Sicherstellen();
        var v = vorgaenge.Neu(vorgang, Umkehrbarkeit.Umkehrbar);
        var stand = new Kalenderstand { SchuljahrId = schuljahrId, Nummer = (alt?.Nummer ?? 0) + 1, Status = Planstatus.Freigegeben, ErstelltDurchId = v.Id, FreigegebenDurchId = v.Id };
        if (alt is not null)
        {
            alt.Status = Planstatus.Abgeloest;
        }

        db.Add(stand);
        foreach (var e in neu)
        {
            e.KalenderstandId = stand.Id;
            db.Add(e);
        }

        await db.SaveChangesAsync(abbruch);
        return stand;
    }

    /// <summary>Kalendereintrag der Schule ergänzen: Kopie des letzten Stands, Prüfung R5 (bewegliche Ferientage), Freigabe als neuer Kalenderstand.</summary>
    public async Task<NaechsteSchritte> KalendereintragAsync(Guid schuljahrId, DateOnly von, DateOnly bis, Kalendertagart art, string bezeichnung, CancellationToken abbruch = default)
    {
        await KalenderFreigebenDarfAsync(abbruch);
        var (_, alt, eintraege) = await LetzterKalenderAsync(schuljahrId, abbruch);
        var eintrag = new Kalendereintrag { Von = von, Bis = bis, Art = art, Bezeichnung = bezeichnung, Herkunft = Kalenderherkunft.Schule };
        var stand = await KalenderFreigebenAsync(schuljahrId, alt, eintraege.Append(eintrag), "Kalender freigegeben", abbruch);
        return NaechsteSchritte.Mit($"Kalenderstand {stand.Nummer} freigegeben.", new Folgeschritt("Terminkalender abonnieren", "kalender", true));
    }

    /// <summary>
    /// Vorschau des Ferienimports (UC-301, FA-328): Unterschiede der amtlichen Kalenderdatei und der berechneten Feiertage zum letzten
    /// Kalenderstand. Speichert nichts.
    /// </summary>
    public async Task<Ferienimportvorschau> FerienimportVorschauAsync(Guid schuljahrId, byte[] datei, CancellationToken abbruch = default)
    {
        await KalenderFreigebenDarfAsync(abbruch);
        return (await FerienimportAsync(schuljahrId, datei, abbruch)).Vorschau;
    }

    /// <summary>
    /// Ferien aus der Kalenderdatei übernehmen: neuer freigegebener Kalenderstand. Ersetzt nur Einträge aus Ferienkalender und
    /// Feiertagsberechnung, Einträge der Schule bleiben. Ohne Unterschied entsteht kein neuer Stand.
    /// </summary>
    public async Task<NaechsteSchritte> FerienImportierenAsync(Guid schuljahrId, byte[] datei, CancellationToken abbruch = default)
    {
        await KalenderFreigebenDarfAsync(abbruch);
        var (vorschau, alt, neu) = await FerienimportAsync(schuljahrId, datei, abbruch);
        var ergaenzen = new Folgeschritt("Bewegliche Ferientage und unterrichtsfreie Tage ergänzen", "kalender", true);
        if (!vorschau.Aenderungen)
        {
            return NaechsteSchritte.Mit("Der Kalender ist schon auf diesem Stand, nichts geändert.", ergaenzen);
        }

        vorschau.Uebernahme.Sicherstellen();
        var stand = await KalenderFreigebenAsync(schuljahrId, alt, neu, "Ferienkalender importiert", abbruch);
        return NaechsteSchritte.Mit($"Kalenderstand {stand.Nummer} freigegeben: {vorschau.Neu.Count} neu, {vorschau.Geaendert.Count} geändert, {vorschau.Weggefallen.Count} weggefallen.",
            ergaenzen, new Folgeschritt("Terminkalender abonnieren", "kalender"));
    }

    private async Task<(Ferienimportvorschau Vorschau, Kalenderstand? Alt, List<Kalendereintrag> Neu)> FerienimportAsync(Guid schuljahrId, byte[] datei, CancellationToken abbruch)
    {
        Ferienkalenderinhalt inhalt;
        try
        {
            inhalt = Ferienkalender.Lesen(datei);
        }
        catch (KalenderdateiException fehler)
        {
            throw new FachlicherFehler("KALENDERDATEI", fehler.Message);
        }

        var (schuljahr, alt, bisher) = await LetzterKalenderAsync(schuljahrId, abbruch);
        var land = (await regeln.ProfilAsync(ausfuehrung.Schule, abbruch)).Bundesland;
        var ferien = Schulkalender.Ferieneintraege(schuljahr, inhalt.Zeiten);
        var neu = bisher.Where(e => e.Herkunft == Kalenderherkunft.Schule).Concat(ferien).Concat(Schulkalender.Feiertagseintraege(schuljahr, land)).ToList();
        var abgleich = Schulkalender.Vergleichen(bisher, neu);
        var uebernahme = ferien.Count == 0
            ? Freigabe.Nein("KEINE_FERIEN", $"Die Datei enthält keine Ferien im Schuljahr {schuljahr.Name} ({schuljahr.Beginn:dd.MM.yyyy}–{schuljahr.Ende:dd.MM.yyyy}).")
            : !abgleich.Aenderungen ? Freigabe.Nein("KEINE_AENDERUNG", "Der Kalender ist schon auf diesem Stand.")
            : await KalenderPruefenAsync(neu, abbruch);
        return (abgleich with { Uebersprungen = inhalt.Uebersprungen, NurRegional = Schulkalender.RegionaleFeiertage(schuljahr, land), Uebernahme = uebernahme }, alt, neu);
    }

    private static int Werktage(DateOnly von, DateOnly bis) =>
        Enumerable.Range(0, bis.DayNumber - von.DayNumber + 1).Select(von.AddDays).Count(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));

    // ---------- Import (UC-304, FA-305) ----------

    /// <summary>
    /// Import einer Planexport-Datei: Zeilen „Wochentag;Stunde;Klasse;Lehrkraft;Fach;Raum“ oder ein Untis-Export GPU001.TXT (wird erkannt, ⚑ prüfen).
    /// Zuordnung über Schlüssel (Kürzel, Klassenname, Fachkürzel, Raumname), gespeicherte Zuordnungen werden wiederverwendet.
    /// Erzeugt einen Planstand-Entwurf; wiederholter Import mit gleichem „gültig ab“ ersetzt den Entwurf.
    /// </summary>
    public async Task<Importergebnis> ImportierenAsync(string inhalt, DateOnly gueltigAb, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stundenplan, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        if (Untis.IstGpu001(inhalt))
        {
            inhalt = Untis.InPlanzeilen(inhalt); // Untis-Export GPU001.TXT erkannt
        }

        var schule = ausfuehrung.Schule;
        var sj = await SchuljahrAsync(schule, gueltigAb, abbruch) ?? throw new FachlicherFehler("SCHULJAHR_FEHLT", "Für dieses Datum ist kein Schuljahr angelegt.");
        var kuerzel = (await db.Gueltig<Beschaeftigung>(gueltigAb).Where(b => b.SchuleId == schule).ToListAsync(abbruch)).ToDictionary(b => b.Kuerzel, b => b.PersonId, StringComparer.OrdinalIgnoreCase);
        var klassen = await (from g in db.Q<Lerngruppe>() join a in db.Gueltig<Lerngruppenangaben>(gueltigAb) on g.Id equals a.LerngruppeId
                             where g.SchuleId == schule && g.SchuljahrId == sj.Id select new { a.Name, g.Id }).ToDictionaryAsync(x => x.Name, x => x.Id, StringComparer.OrdinalIgnoreCase, abbruch);
        var faecher = await (from f in db.Q<Fach>() join a in db.Gueltig<Fachangaben>(gueltigAb) on f.Id equals a.FachId where f.SchuleId == schule select new { a.Kuerzel, f.Id })
            .ToDictionaryAsync(x => x.Kuerzel, x => x.Id, StringComparer.OrdinalIgnoreCase, abbruch);
        var raeume = await (from r in db.Q<Raum>() join a in db.Gueltig<Raumangaben>(gueltigAb) on r.Id equals a.RaumId where r.SchuleId == schule select new { a.Name, r.Id })
            .ToDictionaryAsync(x => x.Name, x => x.Id, StringComparer.OrdinalIgnoreCase, abbruch);
        foreach (var z in await db.Q<Importzuordnung>().Where(z => z.SchuleId == schule).ToListAsync(abbruch))
        {
            (z.Art switch { "Lehrkraft" => kuerzel, "Lerngruppe" => klassen, "Fach" => faecher, _ => raeume })[z.Schluessel] = z.ZielId;
        }

        var unbekannt = new SortedSet<string>(StringComparer.Ordinal);
        var befunde = new List<Importbefund>();
        var zeilen = new List<(DayOfWeek Tag, int Stunde, Guid Klasse, Guid Lehrkraft, Guid Fach, Guid? Raum)>();
        var tage = new Dictionary<string, DayOfWeek>(StringComparer.OrdinalIgnoreCase) { ["Mo"] = DayOfWeek.Monday, ["Di"] = DayOfWeek.Tuesday, ["Mi"] = DayOfWeek.Wednesday, ["Do"] = DayOfWeek.Thursday, ["Fr"] = DayOfWeek.Friday };
        var stundenMax = (await ZeitfensterAsync(schule, gueltigAb, abbruch)).Keys.DefaultIfEmpty(6).Max();
        var nr = 0;
        foreach (var zeile in inhalt.Split('\n').Select(z => z.Trim()).Where(z => z.Length > 0 && !z.StartsWith('#')))
        {
            nr++;
            var t = zeile.Split(';');
            if (t.Length < 5 || !tage.TryGetValue(t[0], out var tag) || !int.TryParse(t[1], CultureInfo.InvariantCulture, out var stunde))
            {
                befunde.Add(new(true, $"Zeile {nr}: Format nicht lesbar („{zeile}“)."));
                continue;
            }

            if (stunde < 1 || stunde > stundenMax)
            {
                befunde.Add(new(true, $"Zeile {nr}: {stunde}. Stunde liegt außerhalb des Zeitrasters."));
            }

            Guid Suchen(Dictionary<string, Guid> d, string art, string schluessel)
            {
                if (d.TryGetValue(schluessel, out var id))
                {
                    return id;
                }

                unbekannt.Add($"{art}: {schluessel}");
                return Guid.Empty;
            }

            var k = Suchen(klassen, "Lerngruppe", t[2]);
            var l = Suchen(kuerzel, "Lehrkraft", t[3]);
            var f = Suchen(faecher, "Fach", t[4]);
            var r = t.Length > 5 && t[5].Length > 0 ? Suchen(raeume, "Raum", t[5]) : (Guid?)null;
            if (k != Guid.Empty && l != Guid.Empty && f != Guid.Empty && r != Guid.Empty)
            {
                zeilen.Add((tag, stunde, k, l, f, r));
            }
        }

        foreach (var d in zeilen.GroupBy(z => (z.Tag, z.Stunde, z.Lehrkraft)).Where(g => g.Count() > 1))
        {
            befunde.Add(new(true, $"Doppelbelegung Lehrkraft {kuerzel.First(x => x.Value == d.Key.Lehrkraft).Key}, {Bausteinname(d.Key.Tag)} {d.Key.Stunde}. Std."));
        }

        foreach (var d in zeilen.GroupBy(z => (z.Tag, z.Stunde, z.Klasse)).Where(g => g.Count() > 1))
        {
            befunde.Add(new(true, $"Doppelbelegung Lerngruppe {klassen.First(x => x.Value == d.Key.Klasse).Key}, {Bausteinname(d.Key.Tag)} {d.Key.Stunde}. Std."));
        }

        foreach (var d in zeilen.Where(z => z.Raum is not null).GroupBy(z => (z.Tag, z.Stunde, z.Raum)).Where(g => g.Count() > 1 && g.Select(x => x.Klasse).Distinct().Count() > 1))
        {
            befunde.Add(new(true, $"Doppelbelegung Raum {raeume.First(x => x.Value == d.Key.Raum).Key}, {Bausteinname(d.Key.Tag)} {d.Key.Stunde}. Std."));
        }

        // Entwurf ersetzen oder neu anlegen; Unterricht wird gefunden oder ergänzt (Unterricht ohne Verteilung)
        var v = vorgaenge.Neu("Stundenplan importiert (Entwurf)", Umkehrbarkeit.Umkehrbar);
        var entwurf = await db.Q<Planstand>().SingleOrDefaultAsync(p => p.SchuljahrId == sj.Id && p.Status == Planstatus.Entwurf && p.GueltigAb == gueltigAb
                                                                         && p.Herkunft == Planherkunft.Import, abbruch);
        if (entwurf is null)
        {
            var nummer = await db.Q<Planstand>().Where(p => p.SchuljahrId == sj.Id).MaxAsync(p => (int?)p.Nummer, abbruch) ?? 0;
            var gueltig = await PlanstandAsync(schule, gueltigAb, abbruch);
            entwurf = new Planstand { SchuleId = schule, SchuljahrId = sj.Id, Nummer = nummer + 1, GueltigAb = gueltigAb, Status = Planstatus.Entwurf, Herkunft = Planherkunft.Import,
                VorgaengerId = gueltig?.Id, ErstelltDurchId = v.Id };
            db.Add(entwurf);
        }
        else
        {
            db.RemoveRange(await db.Q<Planeintrag>().Where(e => e.PlanstandId == entwurf.Id).ToListAsync(abbruch));
        }

        var bestehend = await (from u in db.Q<Domain.Stundenplan.Unterricht>().Where(u => u.SchuljahrId == sj.Id)
                               join g in db.Gueltig<UnterrichtLerngruppe>(gueltigAb) on u.Id equals g.UnterrichtId
                               join l in db.Gueltig<UnterrichtLehrkraft>(gueltigAb) on u.Id equals l.UnterrichtId
                               select new { u.Id, u.FachId, g.LerngruppeId, l.PersonId }).ToListAsync(abbruch);
        var neuerUnterricht = new Dictionary<(Guid, Guid, Guid), Guid>();
        foreach (var z in zeilen)
        {
            var u = bestehend.FirstOrDefault(b => b.FachId == z.Fach && b.LerngruppeId == z.Klasse && b.PersonId == z.Lehrkraft)?.Id;
            if (u is null && !neuerUnterricht.TryGetValue((z.Fach, z.Klasse, z.Lehrkraft), out var nu))
            {
                var un = new Domain.Stundenplan.Unterricht { SchuleId = schule, SchuljahrId = sj.Id, FachId = z.Fach };
                db.Add(un);
                db.Add(Zeitachse.Erfassen(new UnterrichtLerngruppe { UnterrichtId = un.Id, LerngruppeId = z.Klasse }, gueltigAb, null, v));
                db.Add(Zeitachse.Erfassen(new UnterrichtLehrkraft { UnterrichtId = un.Id, PersonId = z.Lehrkraft }, gueltigAb, null, v));
                neuerUnterricht[(z.Fach, z.Klasse, z.Lehrkraft)] = un.Id;
                befunde.Add(new(false, "Unterricht ohne Unterrichtsverteilung wurde ergänzt."));
                u = un.Id;
            }

            u ??= neuerUnterricht[(z.Fach, z.Klasse, z.Lehrkraft)];
            db.Add(new Planeintrag { PlanstandId = entwurf.Id, UnterrichtId = u.Value, Wochentag = z.Tag, Stunde = z.Stunde, RaumId = z.Raum, Wochenregel = Wochenregel.JedeWoche });
        }

        await db.SaveChangesAsync(abbruch);
        var unterschiede = await VergleichenAsync(entwurf.VorgaengerId, entwurf.Id, abbruch);
        return new(entwurf.Id, unterschiede, befunde.DistinctBy(b => b.Text).ToList(), unbekannt.ToList());
    }

    private static string Bausteinname(DayOfWeek t) => SchulPerfekt.Planung.Bausteinkatalog.TageText([t]);

    /// <summary>Unbekannten Importschlüssel zuordnen; die Zuordnung wird beim nächsten Import wiederverwendet.</summary>
    public async Task ZuordnenAsync(string art, string schluessel, Guid zielId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stundenplan, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        db.Add(new Importzuordnung { SchuleId = ausfuehrung.Schule, Art = art, Schluessel = schluessel, ZielId = zielId });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Unterschiede zwischen zwei Planständen: neue, entfallene, verschobene Stunden, Raum- und Lehrkraftwechsel (UC-304 Schritt 3).</summary>
    public async Task<IReadOnlyList<Planunterschied>> VergleichenAsync(Guid? altId, Guid neuId, CancellationToken abbruch = default)
    {
        var alt = altId is null ? [] : await db.Q<Planeintrag>().Where(e => e.PlanstandId == altId).ToListAsync(abbruch);
        var neu = await db.Q<Planeintrag>().Where(e => e.PlanstandId == neuId).ToListAsync(abbruch);
        var liste = new List<Planunterschied>();
        var uids = alt.Concat(neu).Select(e => e.UnterrichtId).Distinct().ToList();
        var texte = await UnterrichtstexteAsync(uids, abbruch);
        foreach (var u in uids)
        {
            var a = alt.Where(e => e.UnterrichtId == u).Select(e => (e.Wochentag, e.Stunde)).ToHashSet();
            var n = neu.Where(e => e.UnterrichtId == u).Select(e => (e.Wochentag, e.Stunde)).ToHashSet();
            foreach (var weg in a.Except(n))
            {
                var ziel = n.Except(a).FirstOrDefault();
                liste.Add(ziel != default
                    ? new("verschoben", $"{texte[u]}: {Bausteinname(ziel.Wochentag)} {ziel.Stunde}. Std. statt {Bausteinname(weg.Wochentag)} {weg.Stunde}. Std.")
                    : new("entfällt", $"{texte[u]}: {Bausteinname(weg.Wochentag)} {weg.Stunde}. Std. entfällt"));
            }

            foreach (var dazu in n.Except(a).Skip(a.Except(n).Count()))
            {
                liste.Add(new("neu", $"{texte[u]}: neu {Bausteinname(dazu.Wochentag)} {dazu.Stunde}. Std."));
            }

            foreach (var gleich in neu.Where(e => e.UnterrichtId == u && alt.Any(x => x.UnterrichtId == u && x.Wochentag == e.Wochentag && x.Stunde == e.Stunde && x.RaumId != e.RaumId)))
            {
                liste.Add(new("Raumwechsel", $"{texte[u]}: {Bausteinname(gleich.Wochentag)} {gleich.Stunde}. Std. anderer Raum"));
            }
        }

        return liste;
    }

    private async Task<Dictionary<Guid, string>> UnterrichtstexteAsync(IReadOnlyCollection<Guid> uids, CancellationToken abbruch)
    {
        var tag = ausfuehrung.Heute;
        var zeilen = await (from u in db.Q<Domain.Stundenplan.Unterricht>().Where(u => uids.Contains(u.Id))
                            join f in db.Q<Fachangaben>().Where(f => f.ErsetztDurchId == null) on u.FachId equals f.FachId
                            join g in db.Q<UnterrichtLerngruppe>().Where(g => g.ErsetztDurchId == null) on u.Id equals g.UnterrichtId
                            join a in db.Q<Lerngruppenangaben>().Where(a => a.ErsetztDurchId == null) on g.LerngruppeId equals a.LerngruppeId
                            select new { u.Id, f.Kuerzel, a.Name }).ToListAsync(abbruch);
        _ = tag;
        return uids.ToDictionary(u => u, u => string.Join(" ", zeilen.Where(z => z.Id == u).Select(z => $"{z.Kuerzel} {z.Name}").Distinct().DefaultIfEmpty("Unterricht")));
    }

    /// <summary>Freigabe eines Planstands (R1): blockierende Befunde sperren mit Grund; Ereignis „Planstand freigegeben“; Folgeschritt „Betroffene benachrichtigen“.</summary>
    public async Task<NaechsteSchritte> FreigebenAsync(Guid planstandId, IReadOnlyList<Importbefund> befunde, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Stundenplan, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var blockierend = befunde.Where(b => b.Blockierend).ToList();
        if (blockierend.Count > 0)
        {
            throw new FachlicherFehler("BEFUNDE_BLOCKIEREND", $"Planstand kann nicht freigegeben werden: {blockierend.Count} blockierende Befunde ({blockierend[0].Text}).");
        }

        var p = await db.Q<Planstand>().SingleAsync(x => x.Id == planstandId, abbruch);
        var v = vorgaenge.Neu("Planstand freigegeben", Umkehrbarkeit.NurKorrigierbar);
        p.Status = Planstatus.Freigegeben;
        p.FreigegebenDurchId = v.Id;
        vorgaenge.Bezug(v, "Planstand", p.Id);
        vorgaenge.Ereignis(v, Ereignisarten.PlanstandFreigegeben, "Planstand", p.Id, p.GueltigAb);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Planstand {p.Nummer} gilt ab {p.GueltigAb:dd.MM.yyyy}.", new Folgeschritt("Betroffene benachrichtigen", $"stundenplan?benachrichtigen={p.Id}", true),
            new Folgeschritt("Vertretungen auf Konflikte prüfen", "vertretung"));
    }

    /// <summary>Soll/Ist der Unterrichtsverteilung je Lehrkraft (R6).</summary>
    public async Task<IReadOnlyList<SollIst>> SollIstAsync(CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var beschaeftigte = await db.Gueltig<Beschaeftigung>(tag).Where(b => b.SchuleId == ausfuehrung.Schule && b.Art == Beschaeftigungsart.Lehrkraft).ToListAsync(abbruch);
        var ist = await (from l in db.Gueltig<UnterrichtLehrkraft>(tag)
                         join u in db.Gueltig<Unterrichtsumfang>(tag) on l.UnterrichtId equals u.UnterrichtId
                         select new { l.PersonId, Stunden = u.Wochenstunden * l.Anteil }).ToListAsync(abbruch);
        return beschaeftigte.Select(b => new SollIst(b.PersonId, b.Kuerzel, b.Wochenstunden, ist.Where(i => i.PersonId == b.PersonId).Sum(i => i.Stunden)))
            .OrderBy(s => s.Kuerzel, StringComparer.Ordinal).ToList();
    }

    // ---------- Kalenderabo (UC-307, FA-307) ----------

    public async Task<string> KalenderaboAsync(CancellationToken abbruch = default)
    {
        var token = Pruefwerte.Code() + Pruefwerte.Code();
        foreach (var alt in await db.Q<Domain.Querschnitt.Kalenderabo>().Where(k => k.PersonId == ausfuehrung.Person && k.WiderrufenAm == null).ToListAsync(abbruch))
        {
            alt.WiderrufenAm = ausfuehrung.Jetzt;
        }

        db.Add(new Domain.Querschnitt.Kalenderabo { PersonId = ausfuehrung.Person, SchuleId = ausfuehrung.Schule, Pruefwert = Pruefwerte.Von(Encoding.UTF8.GetBytes(token)), ErstelltAm = ausfuehrung.Jetzt });
        await db.SaveChangesAsync(abbruch);
        return token;
    }

    /// <summary>iCal mit Fach, Lerngruppe, Raum und Kürzel, keine Gründe (UC-307); 14 Tage ab heute.</summary>
    public async Task<string?> ICalAsync(string token, CancellationToken abbruch = default)
    {
        var pw = Pruefwerte.Von(Encoding.UTF8.GetBytes(token));
        var abo = await db.Q<Domain.Querschnitt.Kalenderabo>().SingleOrDefaultAsync(k => k.Pruefwert == pw && k.WiderrufenAm == null, abbruch);
        if (abo is null)
        {
            return null;
        }

        ausfuehrung.SchuleId = abo.SchuleId;
        ausfuehrung.PersonId = abo.PersonId;
        var sb = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//SchulPerfekt//DE\r\n");
        for (var i = 0; i < 14; i++)
        {
            var tag = ausfuehrung.Heute.AddDays(i);
            foreach (var s in await PersoenlichAsync(abo.PersonId, tag, abbruch))
            {
                var beginn = Schulzeit.AlsUtc(tag, s.Beginn);
                var ende = Schulzeit.AlsUtc(tag, s.Ende);
                sb.Append(CultureInfo.InvariantCulture, $"BEGIN:VEVENT\r\nUID:{s.StundeninstanzId}@schulperfekt\r\nDTSTAMP:{ausfuehrung.Jetzt:yyyyMMddTHHmmssZ}\r\n");
                sb.Append(CultureInfo.InvariantCulture, $"DTSTART:{beginn:yyyyMMddTHHmmssZ}\r\nDTEND:{ende:yyyyMMddTHHmmssZ}\r\n");
                sb.Append(CultureInfo.InvariantCulture, $"SUMMARY:{(s.Entfaellt ? "Entfall: " : "")}{s.Fach} {s.Lerngruppentext} ({s.VertretungKuerzel ?? s.LehrkraftKuerzel})\r\nLOCATION:{s.Raum}\r\nEND:VEVENT\r\n");
            }
        }

        return sb.Append("END:VCALENDAR\r\n").ToString();
    }
}
