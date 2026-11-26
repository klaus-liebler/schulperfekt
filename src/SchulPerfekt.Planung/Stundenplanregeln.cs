using System.Globalization;

namespace SchulPerfekt.Planung;

/// <summary>Raum für den Stundenplaner: Merkmale (z. B. „Sporthalle“) und – falls eingeschränkt – die nutzbaren Zeitfenster (Tag, Stunde) mit Klartext.</summary>
public sealed record Planraum(Guid Id, string Name, IReadOnlyList<string> Merkmale, IReadOnlySet<(DayOfWeek Tag, int Stunde)>? Nutzbar = null, string? Zeiten = null)
{
    public bool IstNutzbar(DayOfWeek tag, int stunde) => Nutzbar is null || Nutzbar.Contains((tag, stunde));

    public bool Hat(string merkmal) => Merkmale.Any(m => string.Equals(m, merkmal, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Belegung eines Raums im Plan (Bericht): Stunden im Plan und – bei eingeschränkten Räumen – nutzbare Stunden je Woche.</summary>
public sealed record Raumkennzahl(Guid RaumId, string Name, int Stunden, int? Nutzbar);

/// <summary>Stand einer Schulregel im Plan (Qualitätsbericht): Klartext, hart oder weich, Zahl der Verletzungen.</summary>
public sealed record Regelstand(Guid RegelId, string Text, bool Hart, int Verletzungen);

/// <summary>
/// Gemeinsame Auslegung der Stundenplan-Bausteine für Löser, Prüfer und Bericht (FK-05): welche Unterrichte eine Regel betrifft (Fach, Fächerliste
/// oder Fächergruppe, Jahrgänge) und wie oft ein fertiger Plan sie verletzt. Der Prüfer nutzt nur diese Auswertung, nie den Löser.
/// </summary>
public static class Stundenplanregeln
{
    /// <summary>Bausteine, die für Klassen und Fächer gelten (Schulregeln) – im Bericht je Regel ausgewiesen.</summary>
    public static readonly IReadOnlySet<string> Schulregeln = new HashSet<string>
    {
        "NichtInRandstunde", "Doppelstunde", "RaumMerkmal", "FachTaeglich", "NichtHintereinander", "NichtNachStunde", "NichtInStunden", "FachHoechstensJeTag",
        "NichtAnFolgetagen",
    };

    /// <summary>Fächer einer Regel: Name einer Fächergruppe oder Fachkürzel (mehrere mit Komma).</summary>
    public static IReadOnlySet<string> Faecher(Stundenplanproblem p, string? wert)
    {
        if (wert is null)
        {
            return new HashSet<string>();
        }

        if (p.Faechergruppen is { } g && g.FirstOrDefault(x => string.Equals(x.Key, wert.Trim(), StringComparison.OrdinalIgnoreCase)) is { Value: { } liste })
        {
            return liste.ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        return Bausteinkatalog.Liste(wert).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static IReadOnlySet<int> Zahlen(string? wert) =>
        Bausteinkatalog.Liste(wert).Select(j => int.TryParse(j, CultureInfo.InvariantCulture, out var n) ? n : -1).Where(n => n > 0).ToHashSet();

    /// <summary>Betrifft die Regel diesen Unterricht (Fach in der Menge, Jahrgang passend oder keine Jahrgänge angegeben)?</summary>
    public static bool Trifft(Stundenplanproblem p, Regelwerte r, Planunterricht u)
    {
        var jahrgaenge = Zahlen(r.Wert("jahrgaenge"));
        return Faecher(p, r.Wert("fach")).Contains(u.Fach) && (jahrgaenge.Count == 0 || u.Jahrgang is { } j && jahrgaenge.Contains(j));
    }

    /// <summary>Soll-Doppelstunden je Unterricht: „alle“ = so viele, wie die Wochenstunden hergeben, sonst die Anzahl (höchstens Wochenstunden / 2).</summary>
    public static int Doppelstunden(Regelwerte r, Planunterricht u) =>
        r.Wert("anzahl")?.Trim() == "alle" ? u.Wochenstunden / 2 : Math.Min(Stundenplanloeser.Zahl(r.Wert("anzahl"), 1), u.Wochenstunden / 2);

    /// <summary>Verbotene Stunden einer Regel (NichtInRandstunde, NichtNachStunde, NichtInStunden); leer bei anderen Bausteinen.</summary>
    public static IReadOnlySet<int> VerboteneStunden(Regelwerte r, int stundenJeTag) => r.Baustein switch
    {
        "NichtInRandstunde" => new HashSet<int> { 1, stundenJeTag },
        "NichtNachStunde" => Enumerable.Range(Stundenplanloeser.Zahl(r.Wert("stunde"), stundenJeTag) + 1, Math.Max(0, stundenJeTag - Stundenplanloeser.Zahl(r.Wert("stunde"), stundenJeTag)))
            .ToHashSet(),
        "NichtInStunden" => Zahlen(r.Wert("stunden")),
        _ => new HashSet<int>(),
    };

    /// <summary>Aufeinanderfolgende Tage der Woche (Mo–Di, Di–Mi …) innerhalb der Unterrichtstage.</summary>
    public static IEnumerable<(DayOfWeek A, DayOfWeek B)> Folgetage(IReadOnlyList<DayOfWeek> tage) =>
        tage.Where(t => tage.Contains(t + 1)).Select(t => (t, t + 1));

    /// <summary>Wie oft verletzt ein fertiger Plan die Regel? (0 = erfüllt)</summary>
    public static int Verletzungen(Stundenplanproblem p, IReadOnlyList<Planlage> lagen, Regelwerte r)
    {
        var unterricht = p.Unterrichte.ToDictionary(u => u.Id);
        var raeume = (p.Raeume ?? []).ToDictionary(x => x.Id);
        var betroffen = lagen.Where(l => unterricht.TryGetValue(l.UnterrichtId, out var u) && Trifft(p, r, u)).ToList();
        switch (r.Baustein)
        {
            case "NichtInRandstunde":
            case "NichtNachStunde":
            case "NichtInStunden":
            {
                var verboten = VerboteneStunden(r, p.StundenJeTag);
                return betroffen.Count(l => verboten.Contains(l.Stunde));
            }

            case "Doppelstunde":
                return p.Unterrichte.Where(u => Trifft(p, r, u) && u.Wochenstunden >= 2).Sum(u =>
                {
                    var paare = lagen.Where(l => l.UnterrichtId == u.Id).GroupBy(l => l.Tag)
                        .Count(g => g.Count() == 2 && Math.Abs(g.First().Stunde - g.Last().Stunde) == 1);
                    return Math.Max(0, Doppelstunden(r, u) - paare);
                });
            case "RaumMerkmal":
            {
                var merkmal = r.Wert("merkmal") ?? "";
                return betroffen.Count(l => l.Raum is not { } id || !raeume.TryGetValue(id, out var raum) || !raum.Hat(merkmal) || !raum.IstNutzbar(l.Tag, l.Stunde));
            }
        }

        // Regeln je Klasse und Fach
        var summe = 0;
        foreach (var k in p.Klassen)
        {
            var eigene = lagen.Where(l => unterricht.TryGetValue(l.UnterrichtId, out var u) && u.Klassen.Contains(k.Id) && Trifft(p, r, u))
                .Select(l => (l.Tag, l.Stunde, unterricht[l.UnterrichtId].Fach)).Distinct().ToList();
            switch (r.Baustein)
            {
                case "FachTaeglich":
                    foreach (var f in eigene.GroupBy(e => e.Fach))
                    {
                        var wochenstunden = Stundenplanloeser.Vertreter(p.Unterrichte.Where(u => u.Klassen.Contains(k.Id) && u.Fach == f.Key)).Sum(u => u.Wochenstunden);
                        summe += Math.Max(0, Math.Min(wochenstunden, p.Tage.Count) - f.Select(e => e.Tag).Distinct().Count());
                    }

                    break;
                case "FachHoechstensJeTag":
                    var n = Stundenplanloeser.Zahl(r.Wert("anzahl"), 2);
                    summe += eigene.GroupBy(e => (e.Fach, e.Tag)).Sum(g => Math.Max(0, g.Count() - n));
                    break;
                case "NichtAnFolgetagen":
                    foreach (var f in eigene.GroupBy(e => e.Fach))
                    {
                        var tage = f.Select(e => e.Tag).ToHashSet();
                        summe += Folgetage(p.Tage).Count(x => tage.Contains(x.A) && tage.Contains(x.B));
                    }

                    break;
                case "NichtHintereinander":
                    summe += eigene.Count(a => eigene.Any(b => b.Tag == a.Tag && b.Stunde == a.Stunde + 1 && !string.Equals(b.Fach, a.Fach, StringComparison.OrdinalIgnoreCase)));
                    break;
            }
        }

        return summe;
    }
}
