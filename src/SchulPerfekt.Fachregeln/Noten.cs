namespace SchulPerfekt.Fachregeln;

/// <summary>Notenstufen als Text für Zeugnisse (Notenskala 1 bis 6, Landesrecht ⚑ prüfen).</summary>
public static class Noten
{
    public static string Text(int note) => note switch
    {
        1 => "sehr gut",
        2 => "gut",
        3 => "befriedigend",
        4 => "ausreichend",
        5 => "mangelhaft",
        6 => "ungenügend",
        _ => throw new ArgumentOutOfRangeException(nameof(note), note, "Noten von 1 bis 6"),
    };

    /// <summary>Kurzform mit Tendenz für das Notenbuch, z. B. „2−“.</summary>
    public static string Kurz(int note, int tendenz) => $"{note}{(tendenz > 0 ? "+" : tendenz < 0 ? "−" : "")}";
}
