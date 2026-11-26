using System.Diagnostics;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Infrastructure.Persistenz;

namespace SchulPerfekt.Web.Schulung;

/// <summary>
/// Vorlagen bauen (FK-14 A1): auf der Bau-Datenbank alle Szenen des Drehbuchs in zeitlicher Reihenfolge über die echten Dienste ausführen und
/// bei jeder Sprungmarke eine Kopie als Vorlage ablegen. Läuft ohne Webserver und ohne Hintergrunddienste.
/// </summary>
public static class Vorlagenbau
{
    /// <summary>Vor der Initialisierung: Bau-Datenbank leer und gekennzeichnet anlegen.</summary>
    public static async Task VorbereitenAsync(Schulungsdatenbanken datenbanken, CancellationToken abbruch = default)
    {
        await datenbanken.LoeschenAsync(datenbanken.Datenbank, abbruch);
        await datenbanken.LeerAnlegenAsync(datenbanken.Datenbank, Schulungsdatenbanken.Vorlagenkennung + "; bau", abbruch);
    }

    /// <summary>Nach den Startdaten: Szenen ausführen und je Marke eine Vorlage kopieren. Liefert 0 bei Erfolg, 1 wenn eine Szene scheiterte.</summary>
    public static async Task<int> BauenAsync(IServiceProvider dienste, Schulungsoptionen optionen, ILogger log, CancellationToken abbruch = default)
    {
        var uhr = dienste.GetRequiredService<Spielzeit>();
        var datenbanken = dienste.GetRequiredService<Schulungsdatenbanken>();
        var pruefwert = "";
        await using (var scope = dienste.CreateAsyncScope())
        {
            await using var db = await scope.ServiceProvider.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<PostgresDatenbank>>().CreateDbContextAsync(abbruch);
            pruefwert = DatenbankInitialisierung.SchemaPruefwert(db);
        }

        var fehler = 0;
        var bis = DateTimeOffset.MinValue;
        var gesamt = Stopwatch.StartNew();
        foreach (var marke in Drehbuch.Marken.OrderBy(m => m.Zeitpunkt))
        {
            foreach (var szene in Drehbuch.Zwischen(bis, marke.Zeitpunkt))
            {
                uhr.Stellen(szene.Zeitpunkt);
                var dauer = Stopwatch.StartNew();
                var protokoll = await Schulungsbetrieb.SzeneAsync(dienste, szene, abbruch);
                var gescheitert = protokoll.Split('\n').Count(z => z.StartsWith('✗')) + (protokoll.StartsWith("unbekannt", StringComparison.Ordinal) ? 1 : 0);
                fehler += gescheitert;
                log.LogInformation("Vorlagenbau: {Zeit:ddd HH:mm} {Tag} ({Sekunden:0.0} s){Hinweis}\n{Protokoll}", Schulzeit.Lokal(szene.Zeitpunkt), szene.Tag,
                    dauer.Elapsed.TotalSeconds, gescheitert > 0 ? " – mit Fehlern" : "", protokoll.TrimEnd());
            }

            bis = marke.Zeitpunkt;
            uhr.Stellen(marke.Zeitpunkt);
            var vorlage = marke.Vorlage(optionen.Vorlagen);
            await datenbanken.LoeschenAsync(vorlage, abbruch);
            await datenbanken.KopierenAsync(datenbanken.Datenbank, vorlage,
                $"{Schulungsdatenbanken.Vorlagenkennung}; marke={marke.Id}; schema={pruefwert}; gebaut={DateTimeOffset.Now:yyyy-MM-dd HH:mm}", abbruch);
            log.LogInformation("Vorlage {Vorlage} angelegt ({Titel})", vorlage, marke.Titel);
        }

        log.LogInformation("Vorlagenbau fertig: {Anzahl} Vorlagen in {Minuten:0.0} min, {Fehler} gescheiterte Schritte", Drehbuch.Marken.Count, gesamt.Elapsed.TotalMinutes, fehler);
        return fehler == 0 ? 0 : 1;
    }
}
