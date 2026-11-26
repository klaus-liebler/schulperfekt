namespace SchulPerfekt.Fachregeln;

/// <summary>Disziplinen des Sportfests in der Grundschule (Wettkampfform Leichtathletik, vereinfacht).</summary>
public enum Disziplin
{
    /// <summary>Sprint 50 m, Zeit in Sekunden (kleiner ist besser).</summary>
    Sprint50,

    /// <summary>Weitsprung, Weite in Metern.</summary>
    Weitsprung,

    /// <summary>Wurf 80 g, Weite in Metern.</summary>
    Wurf80,
}

/// <summary>Ergebnis eines Kindes: Punkte je Disziplin, Summe und Urkunde.</summary>
public sealed record Sportfestergebnis(int Punkte, IReadOnlyDictionary<Disziplin, int> JeDisziplin, string Urkunde);

/// <summary>
/// Punkte und Urkunden für Sportfeste nach dem Muster der Bundesjugendspiele (FA-2701). Die Punkteformel folgt dem Aufbau der amtlichen
/// Wertungstabellen (Punkte = (Leistung − Grundwert) ÷ Teiler, bei Läufen über die Geschwindigkeit), die Konstanten und Urkundengrenzen sind
/// <b>Annahmen ⚑ prüfen</b> und gehören ins Landesprofil bzw. in einen Adapter für die jeweils gültige Wertungstabelle. Rein und testbar.
/// </summary>
public static class Sportfestwertung
{
    // (Grundwert a, Teiler c) je Disziplin; Lauf: Punkte = (50 / Zeit − a) / c
    private static readonly Dictionary<Disziplin, (double A, double C)> Konstanten = new()
    {
        [Disziplin.Sprint50] = (3.5, 0.01),
        [Disziplin.Weitsprung] = (1.0, 0.009),
        [Disziplin.Wurf80] = (5.0, 0.1),
    };

    public static int Punkte(Disziplin d, decimal wert)
    {
        if (wert <= 0)
        {
            return 0;
        }

        var (a, c) = Konstanten[d];
        var leistung = d == Disziplin.Sprint50 ? 50.0 / (double)wert : (double)wert;
        return Math.Max(0, (int)Math.Floor((leistung - a) / c));
    }

    /// <summary>Urkundengrenzen nach Alter (Jahrgang der Klasse als Näherung) ⚑ prüfen.</summary>
    public static (int Sieger, int Ehren) Grenzen(int jahrgang) => jahrgang switch
    {
        <= 1 => (275, 450),
        2 => (350, 550),
        3 => (450, 650),
        _ => (550, 775),
    };

    public static Sportfestergebnis Werten(IReadOnlyDictionary<Disziplin, decimal> werte, int jahrgang)
    {
        var je = werte.ToDictionary(w => w.Key, w => Punkte(w.Key, w.Value));
        var summe = je.Values.Sum();
        var (sieger, ehren) = Grenzen(jahrgang);
        var urkunde = summe >= ehren ? "Ehrenurkunde" : summe >= sieger ? "Siegerurkunde" : "Teilnahmeurkunde";
        return new Sportfestergebnis(summe, je, urkunde);
    }
}
