namespace SchulPerfekt.Domain.Gemeinsam;

/// <summary>
/// Prüfergebnis (FK-00 R12, wie VhsPerfekt „Freigabe“): erlaubt ja/nein, Grundcode, Text, wer darf, Abhilfe als Sprungziel.
/// Jede fachliche Prüfung liefert es; die Oberfläche zeigt nur das Ergebnis (gesperrte Schaltfläche mit Grund).
/// </summary>
public sealed record Freigabe(bool Erlaubt, string Grundcode, string Text, string? WerDarf = null, Sprungziel? Abhilfe = null)
{
    public static readonly Freigabe Ja = new(true, "OK", string.Empty);

    public static Freigabe Nein(string grundcode, string text, string? werDarf = null, Sprungziel? abhilfe = null) =>
        new(false, grundcode, text, werDarf, abhilfe);

    /// <summary>Erste Sperre aus mehreren Prüfungen, sonst erlaubt.</summary>
    public static Freigabe Alle(params Freigabe[] pruefungen) => pruefungen.FirstOrDefault(p => !p.Erlaubt) ?? Ja;

    /// <summary>Wirft einen <see cref="FachlicherFehler"/>, wenn nicht erlaubt (Dienste prüfen selbst, FK-01 R1).</summary>
    public void Sicherstellen()
    {
        if (!Erlaubt)
        {
            throw new FachlicherFehler(Grundcode, Text, WerDarf, Abhilfe);
        }
    }

    /// <summary>Vollständiger Text für Tooltip und Bildschirmleser (FK-11 R5).</summary>
    public string Erklaerung => Erlaubt ? string.Empty
        : string.Join(" ", new[] { Text, WerDarf is null ? null : $"Wer darf: {WerDarf}.", Abhilfe is null ? null : $"Abhilfe: {Abhilfe.Text}." }
            .Where(t => t is not null));
}

/// <summary>Ziel in der Oberfläche, in dem etwas erledigt wird.</summary>
public sealed record Sprungziel(string Text, string Adresse);

/// <summary>Fachliche Ablehnung mit Grund (wird in der Oberfläche als erklärte Meldung gezeigt, nie als technischer Fehler).</summary>
public sealed class FachlicherFehler(string grundcode, string text, string? werDarf = null, Sprungziel? abhilfe = null) : Exception(text)
{
    public string Grundcode { get; } = grundcode;

    public string? WerDarf { get; } = werDarf;

    public Sprungziel? Abhilfe { get; } = abhilfe;

    public Freigabe AlsFreigabe => Freigabe.Nein(Grundcode, Message, WerDarf, Abhilfe);
}

/// <summary>Ein angebotener nächster Schritt nach einer Aktion (FK-00 R13, FK-11 R6).</summary>
public sealed record Folgeschritt(string Text, string Adresse, bool Hauptschritt = false);

/// <summary>Ergebnis einer erfolgreichen Aktion: Meldung plus Folgeschritte, einer davon Hauptschritt (wie VhsPerfekt „NaechsteSchritte“).</summary>
public sealed record NaechsteSchritte(string Meldung, IReadOnlyList<Folgeschritt> Schritte)
{
    public static NaechsteSchritte Mit(string meldung, params Folgeschritt[] schritte) => new(meldung, schritte);

    public Folgeschritt? Hauptschritt => Schritte.FirstOrDefault(s => s.Hauptschritt) ?? Schritte.FirstOrDefault();
}

/// <summary>Zeitzone der Schulen (FK-00 R1: Speicherung in UTC, Anzeige in der Zeitzone der Schule).</summary>
public static class Schulzeit
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    public static DateTime Lokal(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, Zone).DateTime;

    public static DateOnly Heute(TimeProvider zeit) => DateOnly.FromDateTime(Lokal(zeit.GetUtcNow()));

    public static TimeOnly Uhrzeit(TimeProvider zeit) => TimeOnly.FromDateTime(Lokal(zeit.GetUtcNow()));

    public static DateTimeOffset AlsUtc(DateOnly tag, TimeOnly uhrzeit)
    {
        var lokal = tag.ToDateTime(uhrzeit, DateTimeKind.Unspecified);
        return new DateTimeOffset(lokal, Zone.GetUtcOffset(lokal)).ToUniversalTime();
    }
}

/// <summary>Ergebnis einer Aktion mit Wert und Folgeschritten.</summary>
public sealed record Ergebnis<T>(T Wert, NaechsteSchritte Folgeschritte);
