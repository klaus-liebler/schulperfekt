namespace SchulPerfekt.Fachregeln;

/// <summary>Kursniveau in der gymnasialen Oberstufe.</summary>
public enum Kursniveau
{
    GK,
    LK,
    /// <summary>Zusatzkurs (z. B. Geschichte, Sozialwissenschaften in der Q2) ⚑ prüfen.</summary>
    ZK,
}

/// <summary>Ein gewähltes Fach mit Niveau und ob es schriftlich (mit Klausuren) belegt ist.</summary>
public sealed record Fachwahl(string Fach, Kursniveau Niveau, bool Schriftlich);

/// <summary>
/// Belegregel aus dem Landesprofil (APO-GOSt in NRW ⚑ prüfen). Arten:
/// „pflicht“ (jedes der Fächer), „mindestens“/„hoechstens“ (Anzahl aus den Fächern), „lk“ (genau Anzahl Leistungskurse), „lk-aus“ (mindestens
/// ein Leistungskurs aus den Fächern), „faecher“ (Anzahl bis Maximum Fächer insgesamt), „schriftlich“ (mindestens Anzahl schriftlich, aus den
/// Fächern oder allen), „schriftlich-pflicht“ (die Fächer schriftlich, sofern gewählt), „wochenstunden“ (mindestens Anzahl Wochenstunden).
/// </summary>
public sealed record Belegregel(string Stufe, string Art, IReadOnlyList<string> Faecher, int Anzahl, int? Maximum, string Text, string Quelle);

public sealed record Belegbefund(bool Erfuellt, string Text, string Quelle);

/// <summary>Belegprüfung der Kurswahl (FA-308): rein, ohne Datenbank; jede Regel ergibt einen Befund mit Quelle.</summary>
public static class Belegpruefung
{
    public static IReadOnlyList<Belegbefund> Pruefen(string stufe, IReadOnlyList<Fachwahl> wahl, IReadOnlyList<Belegregel> regeln, Func<Fachwahl, int> wochenstunden)
    {
        var faecher = wahl.Select(w => w.Fach).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Gewaehlt(string f) => faecher.Contains(f);
        var befunde = new List<Belegbefund>();
        foreach (var r in regeln.Where(r => string.Equals(r.Stufe, stufe, StringComparison.OrdinalIgnoreCase)))
        {
            var aus = r.Faecher.Count == 0 ? wahl : wahl.Where(w => r.Faecher.Contains(w.Fach, StringComparer.OrdinalIgnoreCase)).ToList();
            var ok = r.Art switch
            {
                "pflicht" => r.Faecher.All(Gewaehlt),
                "mindestens" => r.Faecher.Count(Gewaehlt) >= r.Anzahl,
                "hoechstens" => r.Faecher.Count(Gewaehlt) <= r.Anzahl,
                "lk" => wahl.Count(w => w.Niveau == Kursniveau.LK) == r.Anzahl,
                "lk-aus" => aus.Any(w => w.Niveau == Kursniveau.LK),
                "faecher" => wahl.Count >= r.Anzahl && (r.Maximum is null || wahl.Count <= r.Maximum),
                "schriftlich" => aus.Count(w => w.Schriftlich || w.Niveau == Kursniveau.LK) >= r.Anzahl,
                "schriftlich-pflicht" => aus.All(w => w.Schriftlich || w.Niveau == Kursniveau.LK),
                "wochenstunden" => wahl.Sum(wochenstunden) >= r.Anzahl,
                _ => true,
            };
            befunde.Add(new Belegbefund(ok, r.Text, r.Quelle));
        }

        return befunde;
    }
}

/// <summary>Notenpunkte der Oberstufe (0–15) aus Note und Tendenz und zurück (eine Speicherung, zwei Darstellungen).</summary>
public static class Notenpunkte
{
    /// <summary>1+ = 15, 1 = 14, 1− = 13, … 5− = 1, 6 = 0.</summary>
    public static int Punkte(int note, int tendenz) => note >= 6 ? 0 : Math.Clamp((6 - note) * 3 - 1 + Math.Sign(tendenz), 0, 15);

    public static (int Note, int Tendenz) AusPunkten(int punkte)
    {
        punkte = Math.Clamp(punkte, 0, 15);
        if (punkte == 0)
        {
            return (6, 0);
        }

        var note = 6 - (punkte + 1 + 1) / 3;
        var tendenz = punkte - ((6 - note) * 3 - 1);
        return (note, tendenz);
    }
}
