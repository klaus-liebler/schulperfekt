namespace SchulPerfekt.Fachregeln;

// SmartStatistics (FK-13, FA-1708 ff.): reine Regeln ohne Datenbank – Katalog, Beschreibung, Prüfer, Auswertung mit Unterdrückung, Differenzschutz.

/// <summary>Kennzahl im semantischen Katalog: was gezählt wird, welche Datenkategorie und welcher Zweck, welche Dimensionen erlaubt sind.</summary>
public sealed record Kennzahlbeschreibung(
    string Schluessel,
    string Name,
    string Einheit,
    string Datenkategorie,
    string Zweck,
    bool Besonders,
    bool Personenbezug,
    string Aggregat,
    IReadOnlyList<string> Dimensionen,
    bool Stichtag = false);

/// <summary>Dimension im Katalog (z. B. Jahrgang, Monat); <see cref="Werte"/> = feste Werteliste, sonst frei aus den Daten.</summary>
public sealed record Dimensionsbeschreibung(string Schluessel, string Name, IReadOnlyList<string>? Werte = null);

/// <summary>
/// Deklarative Statistik-Beschreibung (FK-13, FA-1709): nur Katalogschlüssel und Werte – kein SQL, kein Ausdruck, keine Funktion.
/// Darstellung: Tabelle, Balken, Linie, Kachel.
/// </summary>
public sealed record Statistikbeschreibung(
    string Kennzahl,
    IReadOnlyList<string> Dimensionen,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Filter,
    DateOnly Von,
    DateOnly Bis,
    string Darstellung = "Tabelle");

/// <summary>Ein Fakt aus der Ausführung: wer (Pseudonym, nur für die Mindestzellgröße), Merkmale je Dimension, Wert.</summary>
public sealed record Fakt(string? Person, IReadOnlyDictionary<string, string> Merkmale, decimal Wert);

public sealed record Statistikzelle(IReadOnlyList<string> Schluessel, decimal? Wert, int Personen, bool Unterdrueckt);

public sealed record Statistikergebnis(IReadOnlyList<string> Dimensionen, IReadOnlyList<Statistikzelle> Zellen, decimal? Gesamt, bool GesamtUnterdrueckt, int Unterdrueckt,
    IReadOnlySet<string> Grundgesamtheit);

public static class Statistikpruefer
{
    public static readonly IReadOnlySet<string> Darstellungen = new HashSet<string> { "Tabelle", "Balken", "Linie", "Kachel" };
    public const int HoechstensDimensionen = 3;
    public const int HoechstensTage = 2 * 366;

    /// <summary>
    /// Prüft eine Beschreibung gegen den Katalog (R2, R5, R6): Kennzahl und Dimensionen bekannt und erlaubt, Filter nur auf erlaubten Dimensionen mit
    /// bekannten Werten, Zeitraum gültig, Darstellung bekannt; <paramref name="darfLesen"/> prüft die Datenkategorie gegen die Rechte der Person (R3).
    /// Liefert Fehler mit Erklärung (leer = gültig).
    /// </summary>
    public static IReadOnlyList<string> Pruefen(Statistikbeschreibung b, IReadOnlyList<Kennzahlbeschreibung> kennzahlen, IReadOnlyList<Dimensionsbeschreibung> dimensionen,
        Func<string, bool> darfLesen)
    {
        var fehler = new List<string>();
        var k = kennzahlen.FirstOrDefault(x => x.Schluessel == b.Kennzahl);
        if (k is null)
        {
            return [$"Die Kennzahl „{b.Kennzahl}“ gibt es im Katalog nicht."];
        }

        if (!darfLesen(k.Datenkategorie))
        {
            fehler.Add($"Für „{k.Name}“ fehlt Ihnen das Leserecht ({k.Datenkategorie}); auswerten dürfen das andere Rollen.");
        }

        if (b.Dimensionen.Count > HoechstensDimensionen)
        {
            fehler.Add($"Höchstens {HoechstensDimensionen} Dimensionen auf einmal.");
        }

        foreach (var d in b.Dimensionen.Concat(b.Filter.Keys).Distinct())
        {
            if (dimensionen.All(x => x.Schluessel != d))
            {
                fehler.Add($"Die Dimension „{d}“ gibt es im Katalog nicht (Personen lassen sich grundsätzlich nicht auswählen).");
            }
            else if (!k.Dimensionen.Contains(d))
            {
                fehler.Add($"„{k.Name}“ lässt sich nicht nach „{dimensionen.First(x => x.Schluessel == d).Name}“ aufteilen.");
            }
        }

        if (b.Dimensionen.Distinct().Count() != b.Dimensionen.Count)
        {
            fehler.Add("Jede Dimension nur einmal.");
        }

        foreach (var (d, werte) in b.Filter)
        {
            var dim = dimensionen.FirstOrDefault(x => x.Schluessel == d);
            if (werte.Count == 0)
            {
                fehler.Add($"Filter „{d}“ ohne Wert.");
            }
            else if (dim?.Werte is { } erlaubt && werte.FirstOrDefault(w => !erlaubt.Contains(w)) is { } falsch)
            {
                fehler.Add($"„{falsch}“ ist kein Wert der Dimension „{dim.Name}“ ({string.Join(", ", erlaubt)}).");
            }
        }

        if (b.Bis < b.Von)
        {
            fehler.Add("Der Zeitraum endet vor seinem Beginn.");
        }
        else if (b.Bis.DayNumber - b.Von.DayNumber > HoechstensTage)
        {
            fehler.Add("Der Zeitraum ist zu lang (höchstens zwei Jahre).");
        }

        if (!Darstellungen.Contains(b.Darstellung))
        {
            fehler.Add($"Darstellung „{b.Darstellung}“ unbekannt ({string.Join(", ", Darstellungen)}).");
        }

        return fehler;
    }

    /// <summary>
    /// Auswerten (R4): Fakten nach den Dimensionen gruppieren, aggregieren (Anzahl, Summe, Mittel), Zellen mit weniger als k Personen unterdrücken.
    /// Komplementär: Ist genau eine Zelle unterdrückt und die Summe sichtbar, wird die nächstkleinere Zelle ebenfalls unterdrückt, damit sich der Wert
    /// nicht zurückrechnen lässt. Die Summe ist nur sichtbar, wenn sie sich auf mindestens k Personen stützt.
    /// </summary>
    public static Statistikergebnis Auswerten(IReadOnlyList<Fakt> fakten, Statistikbeschreibung b, Kennzahlbeschreibung k, int mindestzellgroesse)
    {
        var gefiltert = fakten.Where(f => b.Filter.All(x => f.Merkmale.TryGetValue(x.Key, out var w) && x.Value.Contains(w))).ToList();
        decimal Aggregat(IReadOnlyCollection<Fakt> liste) => k.Aggregat switch
        {
            "Mittel" => liste.Count == 0 ? 0 : Math.Round(liste.Average(f => f.Wert), 2),
            "Summe" => liste.Sum(f => f.Wert),
            _ => liste.Count,
        };
        int Personen(IEnumerable<Fakt> liste) => k.Personenbezug ? liste.Where(f => f.Person is not null).Select(f => f.Person).Distinct().Count() : int.MaxValue;

        var zellen = gefiltert.GroupBy(f => string.Join('\u001f', b.Dimensionen.Select(d => f.Merkmale.GetValueOrDefault(d, "–"))))
            .Select(g => (Schluessel: b.Dimensionen.Select(d => g.First().Merkmale.GetValueOrDefault(d, "–")).ToList(), Wert: Aggregat(g.ToList()), Personen: Personen(g)))
            .OrderBy(z => string.Join('|', z.Schluessel), StringComparer.Ordinal)
            .ToList();
        var unterdrueckt = zellen.Select(z => k.Personenbezug && z.Personen < mindestzellgroesse).ToArray();
        var gesamtPersonen = Personen(gefiltert);
        var gesamtSichtbar = !k.Personenbezug || gesamtPersonen >= mindestzellgroesse;
        if (k.Personenbezug && gesamtSichtbar && unterdrueckt.Count(u => u) == 1 && zellen.Count > 1)
        {
            var naechste = Enumerable.Range(0, zellen.Count).Where(i => !unterdrueckt[i]).OrderBy(i => zellen[i].Personen).ThenBy(i => zellen[i].Wert).First();
            unterdrueckt[naechste] = true;
        }

        var ergebnis = zellen.Select((z, i) => new Statistikzelle(z.Schluessel, unterdrueckt[i] ? null : z.Wert, unterdrueckt[i] ? 0 : (k.Personenbezug ? z.Personen : 0), unterdrueckt[i]))
            .ToList();
        var grundgesamtheit = k.Personenbezug ? gefiltert.Where(f => f.Person is not null).Select(f => f.Person!).ToHashSet() : new HashSet<string>();
        return new Statistikergebnis(b.Dimensionen, ergebnis, gesamtSichtbar ? Aggregat(gefiltert) : null, !gesamtSichtbar, unterdrueckt.Count(u => u), grundgesamtheit);
    }

    /// <summary>
    /// Differenzschutz (R9, Entscheidung Klaus 23.11.2026): Unterscheiden sich die Grundgesamtheiten zweier Abfragen derselben Person um mindestens
    /// eine, aber weniger als k Personen, ließe sich aus der Differenz auf Einzelne schließen – die neue Abfrage wird abgelehnt.
    /// </summary>
    public static bool Differenzgefahr(IReadOnlySet<string> neu, IReadOnlySet<string> alt, int mindestzellgroesse)
    {
        if (neu.Count == 0 || alt.Count == 0)
        {
            return false;
        }

        var differenz = neu.Except(alt).Count() + alt.Except(neu).Count();
        var teilmenge = neu.IsSubsetOf(alt) || alt.IsSubsetOf(neu);
        return teilmenge && differenz > 0 && differenz < mindestzellgroesse;
    }
}
