using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Web;

/// <summary>
/// Uhr der Oberfläche für Vorschlagswerte und Anzeigen („heute“, „jetzt“) in der Zeitzone der Schule. Folgt der Uhr des Servers, im
/// Schulungsbetrieb also der Spielzeit (FK-14 R5). Wird beim Start einmal gesetzt; Felder von Seiten können sie so schon im Initialisierer nutzen.
/// </summary>
public static class Spieluhr
{
    public static TimeProvider Uhr { get; set; } = TimeProvider.System;

    /// <summary>Heute 0:00 in der Zeitzone der Schule.</summary>
    public static DateTime Heute => Jetzt.Date;

    public static DateOnly HeuteDatum => DateOnly.FromDateTime(Jetzt);

    /// <summary>Jetzt in der Zeitzone der Schule.</summary>
    public static DateTime Jetzt => Schulzeit.Lokal(Uhr.GetUtcNow());

    public static DateTimeOffset JetztUtc => Uhr.GetUtcNow();
}
