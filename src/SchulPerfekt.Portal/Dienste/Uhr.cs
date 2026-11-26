using System.Net.Http.Json;

namespace SchulPerfekt.Portal.Dienste;

/// <summary>
/// Uhr der App: folgt der Uhr des Servers (im Schulungsbetrieb der Spielzeit, FK-14 R5), damit „heute“ in App und Verwaltung derselbe Tag ist.
/// Beim Start und bei jedem Seitenwechsel abgeglichen; ohne Verbindung gilt die Uhr des Geräts.
/// </summary>
public static class Uhr
{
    private sealed record Serveruhr(DateTimeOffset Jetzt, double Tempo);

    private static readonly TimeZoneInfo Zone = Zeitzone();
    private static DateTimeOffset serverAnker = DateTimeOffset.UtcNow, geraetAnker = DateTimeOffset.UtcNow;
    private static double tempo = 1;

    public static DateTimeOffset JetztUtc => serverAnker + TimeSpan.FromTicks((long)((DateTimeOffset.UtcNow - geraetAnker).Ticks * tempo));

    /// <summary>Jetzt in der Zeitzone der Schule.</summary>
    public static DateTime Jetzt => TimeZoneInfo.ConvertTime(JetztUtc, Zone).DateTime;

    public static DateTime Heute => Jetzt.Date;

    public static DateOnly HeuteDatum => DateOnly.FromDateTime(Jetzt);

    public static async Task AbgleichenAsync(HttpClient http)
    {
        try
        {
            var s = await http.GetFromJsonAsync<Serveruhr>("api/uhr");
            if (s is not null)
            {
                (serverAnker, geraetAnker, tempo) = (s.Jetzt, DateTimeOffset.UtcNow, s.Tempo);
            }
        }
        catch (Exception)
        {
            // offline: Uhr des Geräts
        }
    }

    private static TimeZoneInfo Zeitzone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        }
        catch (Exception)
        {
            return TimeZoneInfo.Local;
        }
    }
}
