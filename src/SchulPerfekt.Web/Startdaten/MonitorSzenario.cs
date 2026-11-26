using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Monitore;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Monitore;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Demo-Monitore (FA-412 ff.): „Foyer“ (öffentlich, mit Beispielpräsentation) und „Lehrerzimmer“, dazu zwei Aushänge. Die Adressen sind in der
/// Demoschule fest (<c>/m/demo-foyer</c>, <c>/m/demo-lehrerzimmer</c>), damit man sie ohne Nachschlagen findet – im Betrieb entstehen sie zufällig.
/// </summary>
public static partial class Ergaenzungen
{
    public const string DemoFoyer = "demo-foyer", DemoLehrerzimmer = "demo-lehrerzimmer";

    private static async Task MonitoreAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await using var scope = dienste.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<Datenbank>();
        var konto = await db.Q<Konto>().SingleAsync(k => k.Id == demo.Konten["sekretariat"]);
        var a = sp.GetRequiredService<Ausfuehrung>();
        (a.KontoId, a.PersonId, a.SchuleId) = (konto.Id, konto.PersonId, demo.SchuleId);
        var d = sp.GetRequiredService<MonitorDienst>();
        var heute = a.Heute;
        var (foyer, _) = await d.AnlegenAsync("Foyer Eingang", Monitorprofil.Oeffentlich);
        var (lehrerzimmer, _) = await d.AnlegenAsync("Lehrerzimmer", Monitorprofil.Lehrerzimmer);
        await d.EinstellenAsync(foyer, false, new TimeOnly(12, 0), 20, 8, 0);
        var folien = new List<(string, byte[])>();
        foreach (var name in typeof(Ergaenzungen).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("Demofolie.", StringComparison.Ordinal)).Order())
        {
            await using var s = typeof(Ergaenzungen).Assembly.GetManifestResourceStream(name)!;
            using var ms = new MemoryStream();
            await s.CopyToAsync(ms);
            folien.Add((name["Demofolie.".Length..], ms.ToArray()));
        }

        if (folien.Count > 0)
        {
            await d.PraesentationAsync(foyer, "Advent im Lindenhof", heute.AddDays(-3), heute.AddDays(21), folien);
        }

        await d.AushangAsync("Bücherflohmarkt", "Freitag in der großen Pause, Pausenhalle", heute, heute.AddDays(5), true);
        await d.AushangAsync("Konferenz", "Lehrerkonferenz Donnerstag 14:30 Uhr, Raum 106", heute, heute.AddDays(4), false);

        // feste Demo-Adressen (nur Demoschule; Prüfwert wie im Dienst)
        static string Pruefwert(string t) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(t)));
        foreach (var (id, token) in new[] { (foyer, DemoFoyer), (lehrerzimmer, DemoLehrerzimmer) })
        {
            (await db.Q<Schulmonitor>().SingleAsync(m => m.Id == id)).TokenPruefwert = Pruefwert(token);
        }

        await db.SaveChangesAsync();
    }
}
