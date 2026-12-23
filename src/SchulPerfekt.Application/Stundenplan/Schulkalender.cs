using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Stundenplan;
using CorePerfect.Kalender;

namespace SchulPerfekt.Application.Stundenplan;

/// <summary>Ein Eintrag, der beim Import andere Angaben bekommt.</summary>
public sealed record Kalenderaenderung(Kalendereintrag Bisher, Kalendereintrag Neu);

/// <summary>Was der Ferienimport am letzten Kalenderstand ändern würde (Ferien und berechnete Feiertage; Einträge der Schule bleiben).</summary>
public sealed record Ferienimportvorschau(IReadOnlyList<Kalendereintrag> Neu, IReadOnlyList<Kalenderaenderung> Geaendert, IReadOnlyList<Kalendereintrag> Weggefallen)
{
    /// <summary>Termine der Datei, die nicht übernommen werden können, mit Grund.</summary>
    public IReadOnlyList<string> Uebersprungen { get; init; } = [];

    /// <summary>Feiertage, die nur in einem Teil des Landes gelten: Die Schule trägt sie bei Bedarf selbst ein.</summary>
    public IReadOnlyList<Feiertag> NurRegional { get; init; } = [];

    /// <summary>Ob übernommen werden kann, sonst mit Grund.</summary>
    public Freigabe Uebernahme { get; init; } = Freigabe.Ja;

    public bool Aenderungen => Neu.Count + Geaendert.Count + Weggefallen.Count > 0;
}

/// <summary>Reine Regeln des Schuljahreskalenders (UC-301): Ferien aus der Kalenderdatei, Feiertage aus der Berechnung, Abgleich.</summary>
public static class Schulkalender
{
    /// <summary>Ferien, die das Schuljahr berühren, auf das Schuljahr zugeschnitten.</summary>
    public static IReadOnlyList<Kalendereintrag> Ferieneintraege(Schuljahr schuljahr, IEnumerable<Ferienzeitraum> zeiten) =>
        zeiten.Where(z => z.Bis >= schuljahr.Beginn && z.Von <= schuljahr.Ende).Select(z => new Kalendereintrag
        {
            Von = z.Von < schuljahr.Beginn ? schuljahr.Beginn : z.Von, Bis = z.Bis > schuljahr.Ende ? schuljahr.Ende : z.Bis,
            Art = Kalendertagart.Ferien, Bezeichnung = z.Name, Herkunft = Kalenderherkunft.Ferienkalender, Kennung = z.Kennung,
        }).ToList();

    /// <summary>Gesetzliche Feiertage des Schuljahres, die im ganzen Land gelten.</summary>
    public static IReadOnlyList<Kalendereintrag> Feiertagseintraege(Schuljahr schuljahr, Bundesland land) =>
        FeiertageIn(schuljahr, land).Where(f => f.Landesweit).Select(f => new Kalendereintrag
        {
            Von = f.Datum, Bis = f.Datum, Art = Kalendertagart.Feiertag, Bezeichnung = f.Name, Herkunft = Kalenderherkunft.Feiertagsberechnung,
        }).ToList();

    public static IReadOnlyList<Feiertag> RegionaleFeiertage(Schuljahr schuljahr, Bundesland land) => FeiertageIn(schuljahr, land).Where(f => !f.Landesweit).ToList();

    private static IEnumerable<Feiertag> FeiertageIn(Schuljahr schuljahr, Bundesland land) =>
        Enumerable.Range(schuljahr.Beginn.Year, schuljahr.Ende.Year - schuljahr.Beginn.Year + 1).SelectMany(jahr => Feiertage.Fuer(jahr, land)).Where(f => schuljahr.Enthaelt(f.Datum));

    /// <summary>Eintrag für einen neuen Kalenderstand (freigegebene Stände ändern sich nie).</summary>
    public static Kalendereintrag Kopie(Kalendereintrag e) =>
        new() { Von = e.Von, Bis = e.Bis, Art = e.Art, Bezeichnung = e.Bezeichnung, Herkunft = e.Herkunft, Kennung = e.Kennung, FuerAlle = e.FuerAlle };

    /// <summary>Vergleicht die übernommenen Einträge (nicht die der Schule): erst über die Kennung, sonst über Name und Zeitraum.</summary>
    public static Ferienimportvorschau Vergleichen(IEnumerable<Kalendereintrag> bisher, IEnumerable<Kalendereintrag> neu)
    {
        var alt = bisher.Where(e => e.Herkunft != Kalenderherkunft.Schule).OrderBy(e => e.Von).ToList();
        var offen = neu.Where(e => e.Herkunft != Kalenderherkunft.Schule).OrderBy(e => e.Von).ToList();
        var geaendert = new List<Kalenderaenderung>();
        foreach (var n in offen.Where(n => n.Kennung is not null).ToList())
        {
            if (alt.FirstOrDefault(a => a.Herkunft == n.Herkunft && a.Kennung == n.Kennung) is { } a)
            {
                alt.Remove(a);
                offen.Remove(n);
                if (!Gleich(a, n))
                {
                    geaendert.Add(new(a, n));
                }
            }
        }

        foreach (var n in offen.ToList())
        {
            if (alt.FirstOrDefault(a => Gleich(a, n)) is { } a)
            {
                alt.Remove(a);
                offen.Remove(n);
            }
        }

        return new(offen, geaendert, alt);
    }

    private static bool Gleich(Kalendereintrag a, Kalendereintrag b) => (a.Herkunft, a.Bezeichnung, a.Von, a.Bis) == (b.Herkunft, b.Bezeichnung, b.Von, b.Bis);
}
