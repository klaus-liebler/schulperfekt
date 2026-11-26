using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Infrastructure.Hintergrund;

/// <summary>
/// Verteilt Ereignisse aus dem Ausgang an die Empfänger im Prozess (FK-00 R8): mindestens einmal, Idempotenz über Ereignis-Id × Empfänger.
/// Scheitert ein Empfänger, entsteht eine Aufgabe für die Systemverwaltung; der Auslöser wird nicht zurückgerollt (R9).
/// </summary>
public sealed class Ereignisverteiler(IServiceScopeFactory bereiche, ILogger<Ereignisverteiler> log) : BackgroundService
{
    public static readonly SemaphoreSlim Anstoss = new(0);

    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        while (!abbruch.IsCancellationRequested)
        {
            try
            {
                while (await EinmalAsync(bereiche, abbruch) > 0)
                {
                }
            }
            catch (Exception fehler) when (fehler is not OperationCanceledException)
            {
                log.LogError(fehler, "Ereignisverteilung gescheitert");
            }

            await Anstoss.WaitAsync(TimeSpan.FromSeconds(2), abbruch).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }

    /// <summary>Verarbeitet offene Ereignisse (auch direkt aus Tests und Startdaten aufrufbar).</summary>
    public static async Task<int> EinmalAsync(IServiceScopeFactory bereiche, CancellationToken abbruch = default)
    {
        List<(Guid Id, string Art)> offen;
        List<string> empfaengerNamen;
        await using (var scope = bereiche.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            empfaengerNamen = scope.ServiceProvider.GetServices<IEreignisempfaenger>().Select(e => e.Name).ToList();
            var erledigt = db.Q<Ereignisverarbeitung>();
            offen = (await db.Q<AusgehendesEreignis>()
                    .Where(e => erledigt.Count(v => v.EreignisId == e.Id) < empfaengerNamen.Count)
                    .OrderBy(e => e.Zeitpunkt).Take(100).Select(e => new { e.Id, e.Art }).ToListAsync(abbruch))
                .Select(e => (e.Id, e.Art)).ToList();
        }

        var anzahl = 0;
        foreach (var (id, art) in offen)
        {
            foreach (var name in empfaengerNamen)
            {
                await using var scope = bereiche.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
                if (await db.Q<Ereignisverarbeitung>().AnyAsync(v => v.EreignisId == id && v.Empfaenger == name, abbruch))
                {
                    continue;
                }

                var empfaenger = scope.ServiceProvider.GetServices<IEreignisempfaenger>().Single(e => e.Name == name);
                var ereignis = await db.Q<AusgehendesEreignis>().SingleAsync(e => e.Id == id, abbruch);
                var ausfuehrung = scope.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(ereignis.SchuleId, $"Ereignis {ereignis.Art} → {name}", ereignis.Kontext);
                string? fehlertext = null;
                if (empfaenger.Interessiert(art))
                {
                    try
                    {
                        await empfaenger.VerarbeitenAsync(ereignis, abbruch);
                    }
                    catch (Exception fehler) when (fehler is not OperationCanceledException)
                    {
                        fehlertext = fehler.Message;
                    }
                }

                await using var scope2 = bereiche.CreateAsyncScope();
                var db2 = scope2.ServiceProvider.GetRequiredService<Datenbank>();
                db2.Add(new Ereignisverarbeitung { EreignisId = id, Empfaenger = name, Zeitpunkt = ausfuehrung.Jetzt, Erfolgreich = fehlertext is null, Fehler = fehlertext });
                if (fehlertext is not null && ereignis.SchuleId is { } schule)
                {
                    scope2.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(schule, "Ereignisverarbeitung");
                    var v = scope2.ServiceProvider.GetRequiredService<Vorgaenge>().Neu("Ereignisverarbeitung gescheitert", Umkehrbarkeit.NurKorrigierbar, schuleId: schule);
                    await scope2.ServiceProvider.GetRequiredService<AufgabenDienst>().AnlegenAsync(v, Aufgabenregeln.EreignisGescheitert, $"Ereignis:{id:N}:{name}",
                        "Ereignis", id, Rolle.Systemverwaltung, null, $"Ereignis „{art}“ konnte von „{name}“ nicht verarbeitet werden", ausfuehrung.Jetzt, "betrieb", abbruch: abbruch);
                }

                await db2.SaveChangesAsync(abbruch);
                anzahl++;
            }
        }

        return anzahl;
    }
}

/// <summary>Versendet wartende Ausgänge des Postausgangs über die Zustellkanäle (nur Echtbetrieb, nach Abschluss der Transaktion).</summary>
public sealed class Postausgangsverteiler(IServiceScopeFactory bereiche, ILogger<Postausgangsverteiler> log) : BackgroundService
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
                log.LogError(fehler, "Postausgang gescheitert");
            }

            await Task.Delay(TimeSpan.FromSeconds(3), abbruch).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }

    public static async Task<int> EinmalAsync(IServiceScopeFactory bereiche, CancellationToken abbruch = default)
    {
        await using var scope = bereiche.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
        var kanaele = scope.ServiceProvider.GetServices<IZustellkanal>().GroupBy(k => k.Kanal).ToDictionary(g => g.Key, g => g.Last()); // echte Anbindung ersetzt den Mock
        var jetzt = scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow();
        var wartend = await db.Q<Postausgangseintrag>().Where(p => p.Status == Ausgangsstatus.Wartend && p.Zeitpunkt <= jetzt).OrderBy(p => p.Zeitpunkt).Take(200).ToListAsync(abbruch);
        foreach (var e in wartend)
        {
            try
            {
                if (kanaele.TryGetValue(e.Kanal, out var kanal))
                {
                    await kanal.SendenAsync(e, abbruch);
                }

                e.Status = Ausgangsstatus.Versendet;
            }
            catch (Exception fehler) when (fehler is not OperationCanceledException)
            {
                e.Status = Ausgangsstatus.Fehlgeschlagen;
                scope.ServiceProvider.GetRequiredService<ILogger<Postausgangsverteiler>>().LogWarning("Zustellung {Id} über {Kanal} gescheitert: {Fehler}", e.Id, e.Kanal, fehler.Message);
            }
        }

        await db.SaveChangesAsync(abbruch);
        return wartend.Count;
    }
}
