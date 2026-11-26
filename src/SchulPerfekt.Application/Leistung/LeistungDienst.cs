using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Leistung;

public sealed record Notenzeile(Guid PersonId, string Name, IReadOnlyDictionary<Guid, (int? Note, int Tendenz)> Noten, decimal? Schnitt, int? Vorschlag);

/// <summary>Notenbuch; <see cref="Punkte"/>: in der Oberstufe (ab Jahrgang laut Landesprofil) als Notenpunkte 0–15 anzeigen und eingeben (FA-604).</summary>
public sealed record Notenbuch(Guid LerngruppeId, Guid FachId, string Fach, int Halbjahr, IReadOnlyList<Leistungsnachweis> Nachweise, IReadOnlyList<Notenzeile> Zeilen, bool Punkte = false);

public sealed record Rasterzeile(Guid PersonId, string Name, IReadOnlyDictionary<string, (Kompetenzstufe Stufe, string? Beobachtung)> Stufen);

public sealed record Kompetenzraster(Guid LerngruppeId, Guid? FachId, string Fach, int Halbjahr, IReadOnlyList<string> Bereiche, IReadOnlyList<Rasterzeile> Zeilen);

public sealed record Notenangabe(Guid PersonId, int? Note, int Tendenz = 0, string? Bemerkung = null);

/// <summary>
/// Leistung (Modul 6, Fahrplan I8): Leistungsnachweise mit Regelprüfung (FA-601), Notenbuch mit Gewichtung und Vorschlag (FA-604, Vorschlag
/// entscheidet nicht), Kompetenzraster je Fach und Halbjahr aus den Lehrplanbereichen des Landesprofils (FA-610).
/// </summary>
public sealed class LeistungDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Schulregeln regeln,
    StundenplanDienst plan, Personenverzeichnis verzeichnis)
{
    public const string Verhalten = "Arbeits- und Sozialverhalten";
    public static readonly string[] VerhaltenBereiche = ["Arbeitsverhalten", "Sozialverhalten"];

    private Gegenstandsbereich Gruppe(Guid lerngruppe) => new(ausfuehrung.Schule, [lerngruppe]);

    public async Task<(Schuljahr Schuljahr, int Halbjahr)> HalbjahrAsync(DateOnly tag, CancellationToken abbruch = default)
    {
        var sj = await plan.SchuljahrAsync(ausfuehrung.Schule, tag, abbruch) ?? throw new FachlicherFehler("KEIN_SCHULJAHR", "Für diesen Tag ist kein Schuljahr angelegt.");
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        return (sj, profil.Halbjahr(sj.Beginn, tag));
    }

    /// <summary>Regelprüfung für einen Leistungsnachweis (FA-601): Unterrichtstag, Klassenarbeiten je Tag und Woche laut Regel.</summary>
    public async Task<Freigabe> PruefenAsync(Guid lerngruppe, DateOnly datum, Leistungsnachweisart art, Guid? ausser = null, CancellationToken abbruch = default)
    {
        var tag = await plan.KalendertagAsync(ausfuehrung.Schule, datum, lerngruppe, abbruch);
        if (!tag.Unterricht)
        {
            return Freigabe.Nein("KEIN_UNTERRICHTSTAG", $"Am {datum:dd.MM.yyyy} ist kein Unterricht ({tag.Bezeichnung}).");
        }

        if (art != Leistungsnachweisart.Klassenarbeit)
        {
            return Freigabe.Ja;
        }

        var montag = datum.AddDays(-(((int)datum.DayOfWeek + 6) % 7));
        var arbeiten = await db.Q<Leistungsnachweis>().Where(l => l.LerngruppeId == lerngruppe && l.Art == Leistungsnachweisart.Klassenarbeit
                                                                && l.Datum >= montag && l.Datum < montag.AddDays(7) && l.Id != ausser).ToListAsync(abbruch);
        var jeTag = await regeln.WertAsync(ausfuehrung.Schule, "Leistung.KlassenarbeitenJeTag", datum, abbruch);
        var jeWoche = await regeln.WertAsync(ausfuehrung.Schule, "Leistung.KlassenarbeitenJeWoche", datum, abbruch);
        if (arbeiten.Count(a => a.Datum == datum) >= jeTag.AlsZahl)
        {
            return Freigabe.Nein("ZU_VIELE_AM_TAG", $"An diesem Tag schreibt die Lerngruppe schon eine Klassenarbeit ({jeTag.Begruendung}).");
        }

        return arbeiten.Count >= jeWoche.AlsZahl
            ? Freigabe.Nein("ZU_VIELE_IN_DER_WOCHE", $"In dieser Woche sind schon {arbeiten.Count} Klassenarbeiten geplant ({jeWoche.Begruendung}).")
            : Freigabe.Ja;
    }

    public async Task<Leistungsnachweis> AnlegenAsync(Guid lerngruppe, Guid fach, DateOnly datum, Leistungsnachweisart art, string titel, int gewicht,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Leistung, Gruppe(lerngruppe), abbruch);
        if (string.IsNullOrWhiteSpace(titel) || gewicht is < 1 or > 10)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Titel und ein Gewicht zwischen 1 und 10 angeben.");
        }

        (await PruefenAsync(lerngruppe, datum, art, null, abbruch)).Sicherstellen();
        var v = vorgaenge.Neu($"{art.Anzeigetext()} angelegt");
        var l = new Leistungsnachweis
        {
            SchuleId = ausfuehrung.Schule, LerngruppeId = lerngruppe, FachId = fach, Datum = datum, Art = art, Titel = titel.Trim(), Gewicht = gewicht, VorgangId = v.Id,
        };
        db.Add(l);
        vorgaenge.Bezug(v, "Leistungsnachweis", l.Id);
        await db.SaveChangesAsync(abbruch);
        return l;
    }

    /// <summary>Noten eintragen bzw. korrigieren; nach der Erfassung braucht eine Änderung einen Grund (Korrektur, FK-00).</summary>
    public async Task<int> BewertenAsync(Guid nachweisId, IReadOnlyList<Notenangabe> noten, string? grund = null, CancellationToken abbruch = default)
    {
        var l = await db.Q<Leistungsnachweis>().SingleOrDefaultAsync(x => x.Id == nachweisId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Leistungsnachweis gibt es nicht.");
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Leistung, Gruppe(l.LerngruppeId), abbruch);
        if (noten.FirstOrDefault(n => n.Note is < 1 or > 6 || n.Tendenz is < -1 or > 1) is { } falsch)
        {
            throw new FachlicherFehler("NOTE_UNGUELTIG", "Noten von 1 bis 6, Tendenz plus oder minus.");
        }

        var mitglieder = await plan.MitgliederAsync(l.LerngruppeId, l.Datum, abbruch);
        if (noten.FirstOrDefault(n => !mitglieder.Contains(n.PersonId)) is { } fremd)
        {
            throw new FachlicherFehler("NICHT_IN_GRUPPE", "Ein Kind gehört am Tag des Nachweises nicht zur Lerngruppe.");
        }

        var alle = await db.Q<Bewertung>().Where(b => b.LeistungsnachweisId == nachweisId).ToListAsync(abbruch);
        var korrektur = noten.Any(n => alle.Any(a => a.PersonId == n.PersonId && a.IstAktuell));
        var v = vorgaenge.Neu(korrektur ? "Noten korrigiert" : "Noten eingetragen", Umkehrbarkeit.Umkehrbar, grund);
        vorgaenge.Bezug(v, "Leistungsnachweis", l.Id);
        var anzahl = 0;
        foreach (var n in noten)
        {
            var bisher = alle.Where(a => a.PersonId == n.PersonId).ToList();
            var aktuell = bisher.FirstOrDefault(a => a.IstAktuell);
            if (aktuell is not null && aktuell.Note == n.Note && aktuell.Tendenz == n.Tendenz && aktuell.Bemerkung == n.Bemerkung)
            {
                continue;
            }

            db.Anwenden(Zeitachse.Setzen(bisher, new Bewertung { LeistungsnachweisId = l.Id, PersonId = n.PersonId, Note = n.Note, Tendenz = n.Tendenz, Bemerkung = n.Bemerkung },
                l.Datum, null, v, aktuell is null ? Erfassungsart.Ersterfassung : Erfassungsart.Korrektur));
            anzahl++;
        }

        await db.SaveChangesAsync(abbruch);
        return anzahl;
    }

    /// <summary>Gewichteter Schnitt; Plus/Minus zählen ±0,3. Vorschlag = gerundeter Schnitt – die Lehrkraft entscheidet die Zeugnisnote.</summary>
    public static decimal? Schnitt(IEnumerable<(int? Note, int Tendenz, int Gewicht)> noten)
    {
        var mit = noten.Where(n => n.Note is not null).ToList();
        return mit.Count == 0 ? null : Math.Round(mit.Sum(n => (n.Note!.Value - 0.3m * n.Tendenz) * n.Gewicht) / mit.Sum(n => n.Gewicht), 2);
    }

    public async Task<Notenbuch> NotenbuchAsync(Guid lerngruppe, Guid fach, DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, Gruppe(lerngruppe), abbruch);
        var (sj, halbjahr) = await HalbjahrAsync(tag, abbruch);
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        var nachweise = (await db.Q<Leistungsnachweis>().Where(l => l.LerngruppeId == lerngruppe && l.FachId == fach && l.Datum >= sj.Beginn && l.Datum <= sj.Ende)
            .OrderBy(l => l.Datum).ToListAsync(abbruch)).Where(l => profil.Halbjahr(sj.Beginn, l.Datum) == halbjahr).ToList();
        var ids = nachweise.Select(n => n.Id).ToList();
        var bewertungen = await db.Q<Bewertung>().Where(b => ids.Contains(b.LeistungsnachweisId) && b.ErsetztDurchId == null).ToListAsync(abbruch);
        var kinder = await plan.MitgliederAsync(lerngruppe, tag, abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, tag, abbruch);
        var fachname = await db.Gueltig<Fachangaben>(tag).Where(f => f.FachId == fach).Select(f => f.Name).FirstOrDefaultAsync(abbruch) ?? "Fach";
        var zeilen = kinder.Select(k =>
        {
            var eigene = bewertungen.Where(b => b.PersonId == k).ToDictionary(b => b.LeistungsnachweisId, b => (b.Note, b.Tendenz));
            var schnitt = Schnitt(nachweise.Where(n => eigene.ContainsKey(n.Id)).Select(n => (eigene[n.Id].Note, eigene[n.Id].Tendenz, n.Gewicht)));
            return new Notenzeile(k, namen[k].Anzeigename, eigene, schnitt, schnitt is { } s ? (int)Math.Clamp(Math.Round(s, MidpointRounding.AwayFromZero), 1, 6) : null);
        }).OrderBy(z => z.Name, StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), true)).ToList();
        var jahrgang = await db.Gueltig<Lerngruppenangaben>(tag).Where(a => a.LerngruppeId == lerngruppe).Select(a => a.Jahrgang).FirstOrDefaultAsync(abbruch);
        return new Notenbuch(lerngruppe, fach, fachname, halbjahr, nachweise, zeilen, jahrgang is { } jg && profil.Punkte(jg));
    }

    /// <summary>Kompetenzbereiche des Fachs laut Landesprofil; ohne Fach: Arbeits- und Sozialverhalten.</summary>
    public async Task<IReadOnlyList<string>> BereicheAsync(Guid? fach, DateOnly tag, CancellationToken abbruch = default)
    {
        if (fach is null)
        {
            return VerhaltenBereiche;
        }

        var kuerzel = await db.Gueltig<Fachangaben>(tag).Where(f => f.FachId == fach).Select(f => f.Kuerzel).FirstOrDefaultAsync(abbruch);
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        return profil.Kompetenzbereiche.FirstOrDefault(k => k.Fach == kuerzel)?.Bereiche ?? ["Leistung im Fach"];
    }

    public async Task SetzenAsync(Guid lerngruppe, Guid person, Guid? fach, string bereich, Kompetenzstufe stufe, string? beobachtung, DateOnly tag,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Leistung, new Gegenstandsbereich(ausfuehrung.Schule, [lerngruppe], person), abbruch);
        if (!(await BereicheAsync(fach, tag, abbruch)).Contains(bereich))
        {
            throw new FachlicherFehler("BEREICH_UNBEKANNT", $"Den Bereich „{bereich}“ gibt es für dieses Fach im Lehrplan nicht.");
        }

        var (sj, halbjahr) = await HalbjahrAsync(tag, abbruch);
        var bisher = await db.Q<Kompetenzeinschaetzung>().Where(k => k.PersonId == person && k.SchuljahrId == sj.Id && k.Halbjahr == halbjahr && k.FachId == fach && k.Bereich == bereich)
            .ToListAsync(abbruch);
        var aktuell = bisher.FirstOrDefault(k => k.IstAktuell);
        if (aktuell is not null && aktuell.Stufe == stufe && aktuell.Beobachtung == beobachtung)
        {
            return;
        }

        var v = vorgaenge.Neu("Kompetenz eingeschätzt");
        vorgaenge.Bezug(v, "Person", person);
        db.Anwenden(Zeitachse.Setzen(bisher, new Kompetenzeinschaetzung
        {
            PersonId = person, SchuljahrId = sj.Id, Halbjahr = halbjahr, FachId = fach, Bereich = bereich, Stufe = stufe,
            Beobachtung = string.IsNullOrWhiteSpace(beobachtung) ? null : beobachtung.Trim(),
        }, aktuell?.GueltigVon ?? tag, null, v, aktuell is null ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<Kompetenzraster> RasterAsync(Guid lerngruppe, Guid? fach, DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, Gruppe(lerngruppe), abbruch);
        var (sj, halbjahr) = await HalbjahrAsync(tag, abbruch);
        var bereiche = await BereicheAsync(fach, tag, abbruch);
        var kinder = await plan.MitgliederAsync(lerngruppe, tag, abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, tag, abbruch);
        var werte = await db.Q<Kompetenzeinschaetzung>().Where(k => kinder.Contains(k.PersonId) && k.SchuljahrId == sj.Id && k.Halbjahr == halbjahr && k.FachId == fach
                                                                     && k.ErsetztDurchId == null && k.GueltigBis == null).ToListAsync(abbruch);
        var fachname = fach is null ? Verhalten : await db.Gueltig<Fachangaben>(tag).Where(f => f.FachId == fach).Select(f => f.Name).FirstOrDefaultAsync(abbruch) ?? "Fach";
        var zeilen = kinder.Select(k => new Rasterzeile(k, namen[k].Anzeigename,
                werte.Where(w => w.PersonId == k).ToDictionary(w => w.Bereich, w => (w.Stufe, w.Beobachtung))))
            .OrderBy(z => z.Name, StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), true)).ToList();
        return new Kompetenzraster(lerngruppe, fach, fachname, halbjahr, bereiche, zeilen);
    }

    /// <summary>Fächer, die in der Lerngruppe im Schuljahr unterrichtet werden (für Auswahl und Zeugnis).</summary>
    public async Task<IReadOnlyList<(Guid Id, string Kuerzel, string Name)>> FaecherAsync(Guid lerngruppe, DateOnly tag, CancellationToken abbruch = default)
    {
        var faecher = await (from ul in db.Gueltig<UnterrichtLerngruppe>(tag).Where(u => u.LerngruppeId == lerngruppe)
                             join u in db.Q<Unterricht>() on ul.UnterrichtId equals u.Id
                             join f in db.Gueltig<Fachangaben>(tag) on u.FachId equals f.FachId
                             select new { f.FachId, f.Kuerzel, f.Name }).Distinct().ToListAsync(abbruch);
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        var reihenfolge = profil.Faecher.Select(f => f.Kuerzel).ToList();
        return faecher.OrderBy(f => reihenfolge.IndexOf(f.Kuerzel) is var i && i >= 0 ? i : 99).Select(f => (f.FachId, f.Kuerzel, f.Name)).ToList();
    }
}
