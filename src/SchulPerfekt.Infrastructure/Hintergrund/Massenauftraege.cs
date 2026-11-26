using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Mandanten;

namespace SchulPerfekt.Infrastructure.Hintergrund;

/// <summary>
/// Führt laufende Massenaufträge der Geräteverwaltung in Wellen aus (FA-1530): je Durchlauf eine Welle je Auftrag, im Namen der Schule als Automatik.
/// Die Oberfläche bleibt frei; der Stand je Gerät ist jederzeit abrufbar.
/// </summary>
public sealed class Massenauftraege(IServiceScopeFactory bereiche, ILogger<Massenauftraege> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        while (!abbruch.IsCancellationRequested)
        {
            try
            {
                await EinmalAsync(bereiche, abbruch);
            }
            catch (Exception fehler) when (fehler is not OperationCanceledException)
            {
                log.LogError(fehler, "Massenauftrag gescheitert");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), abbruch);
        }
    }

    /// <summary>Eine Welle je laufendem Auftrag (auch aus Tests und Startdaten aufrufbar). Liefert die Zahl bearbeiteter Geräte.</summary>
    public static async Task<int> EinmalAsync(IServiceScopeFactory bereiche, CancellationToken abbruch = default)
    {
        IReadOnlyList<(Guid Id, Guid SchuleId)> laufend;
        await using (var scope = bereiche.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(null, "Massenaktion");
            laufend = await scope.ServiceProvider.GetRequiredService<GeraeteMassenDienst>().LaufendeAsync(abbruch);
        }

        var summe = 0;
        foreach (var (id, schule) in laufend)
        {
            await using var scope = bereiche.CreateAsyncScope();
            var kontext = await scope.ServiceProvider.GetRequiredService<Datenbank>().Q<Schule>().Where(s => s.Id == schule).Select(s => s.Kontext).SingleAsync(abbruch);
            scope.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(schule, "Massenaktion", kontext);
            summe += await scope.ServiceProvider.GetRequiredService<GeraeteMassenDienst>().WelleAusfuehrenAsync(id, abbruch);
        }

        return summe;
    }
}
