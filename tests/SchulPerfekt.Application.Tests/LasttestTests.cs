using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Tests.Gemeinsam;
using Xunit;

namespace SchulPerfekt.Application.Tests;

/// <summary>
/// Lastspitzen (NFA-04) und Antwortzeiten (NFA-05) auf Dienstebene gegen PostgreSQL. Gemessen ohne HTTP und ohne Oberfläche, also eine
/// Untergrenze; die Werte werden ausgegeben und in fahrplan.md festgehalten.
/// </summary>
[Collection("Last")]
public sealed class LasttestTests(LastUmgebung umgebung)
{
    private static readonly DateOnly Montag = new(2026, 11, 23);

    private static double Perzentil(IReadOnlyList<double> werte, double p)
    {
        var sortiert = werte.Order().ToList();
        return sortiert[(int)Math.Clamp(Math.Ceiling(p * sortiert.Count) - 1, 0, sortiert.Count - 1)];
    }

    [Fact]
    public async Task Morgenspitze_alle_Eltern_gleichzeitig_Krankmeldung_und_Plan()
    {
        // alle Elternkonten der Demoschule gleichzeitig: jede zweite Familie meldet krank, alle schauen in den Plan (NFA-04 fordert 30 %)
        var eltern = umgebung.Demo.Konten.Keys.Where(k => k.StartsWith("eltern-", StringComparison.Ordinal)).ToList();
        eltern.Count.ShouldBeGreaterThan(100);
        var dauern = new ConcurrentBag<double>();
        var fehler = new ConcurrentBag<string>();
        using var gleichzeitig = new SemaphoreSlim(64);
        var gesamt = Stopwatch.StartNew();
        await Task.WhenAll(eltern.Select(async (konto, i) =>
        {
            await gleichzeitig.WaitAsync();
            try
            {
                var kind = Guid.ParseExact(konto.Substring(7, 32), "N");
                var uhr = Stopwatch.StartNew();
                await using var s = umgebung.Als(konto, kanal: Kanal.Elternportal);
                await s.ServiceProvider.GetRequiredService<StundenplanDienst>().PersoenlichAsync(kind, Montag);
                if (i % 2 == 0)
                {
                    await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([kind], Montag, Montag, null, null);
                }

                dauern.Add(uhr.Elapsed.TotalMilliseconds);
            }
            catch (FachlicherFehler f)
            {
                fehler.Add(f.Message); // z. B. Geschwister schon gemeldet – fachlich, kein Lastproblem
            }
            finally
            {
                gleichzeitig.Release();
            }
        }));
        gesamt.Stop();
        var p95 = Perzentil(dauern.ToList(), 0.95);
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Morgenspitze: {eltern.Count} Elternkonten, 64 gleichzeitig, gesamt {gesamt.Elapsed.TotalSeconds:0.0} s, Median {Perzentil(dauern.ToList(), 0.5):0} ms, p95 {p95:0} ms, fachliche Ablehnungen {fehler.Count}");
        p95.ShouldBeLessThan(3000, "NFA-05: unter Last bleibt eine Elternanfrage im Rahmen (Dienstebene, 64 gleichzeitig)");
        gesamt.Elapsed.ShouldBeLessThan(TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task Anwesenheit_speichern_unter_300_ms()
    {
        var uhrzeit = umgebung.Zeit.GetUtcNow();
        try
        {
            umgebung.Zeit.SetUtcNow(Schulzeit.AlsUtc(Montag, new TimeOnly(8, 5)));
            await using var s = umgebung.Als("schulleitung");
            var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
            var klassenbuch = s.ServiceProvider.GetRequiredService<KlassenbuchDienst>();
            var erste = (await plan.TagesplanAsync(umgebung.Demo.SchuleId, Montag)).Where(x => x.Stunde == 1 && x.Lerngruppen.Count == 1).ToList();
            erste.Count.ShouldBeGreaterThan(10);
            var dauern = new List<double>();
            foreach (var (stunde, i) in erste.Select((x, i) => (x, i)))
            {
                await using var t = umgebung.Als("schulleitung");
                var uhr = Stopwatch.StartNew();
                await t.ServiceProvider.GetRequiredService<KlassenbuchDienst>().ErfassenAsync(stunde.StundeninstanzId, Montag, []);
                if (i > 0)
                {
                    dauern.Add(uhr.Elapsed.TotalMilliseconds); // erste Erfassung wärmt Verbindungen und EF-Modell auf
                }
            }

            var p95 = Perzentil(dauern, 0.95);
            TestContext.Current.TestOutputHelper?.WriteLine($"Anwesenheit speichern: {dauern.Count} Stunden, Median {Perzentil(dauern, 0.5):0} ms, p95 {p95:0} ms");
            p95.ShouldBeLessThan(300, "NFA-05: Anwesenheit speichern unter 300 ms");
        }
        finally
        {
            umgebung.Zeit.AdjustTime(uhrzeit);
        }
    }
}
