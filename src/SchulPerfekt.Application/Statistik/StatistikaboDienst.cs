using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Statistik;

namespace SchulPerfekt.Application.Statistik;

public sealed record Abozeile(Guid Id, string Statistik, string Ereignis, Abowirkung Wirkung, decimal? Schwellwert, string? Rolle, bool Freigegeben, bool Aktiv, string Vorgeschlagen);

/// <summary>
/// Live-Trigger-Abos (FA-1711, FK-13 A3): Vorschlag (auch durch einen Agenten) → Freigabe durch die Schulleitung → bei jedem Ereignis der Art läuft die
/// Statistik neu (als Automatik mit Protokoll); bei „Aufgabe“ entsteht ab dem Schwellwert eine Aufgabe für eine Rolle (höchstens eine je Tag).
/// Abschalten jederzeit; Wirkungen nur aus der festen Liste.
/// </summary>
public sealed class StatistikaboDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, SmartStatistikDienst statistik)
{
    public async Task<Guid> VorschlagenAsync(Guid statistikId, string ereignisart, Abowirkung wirkung, decimal? schwellwert, string? rolle, CancellationToken abbruch = default)
    {
        var (s, _) = await statistik.BeschreibungAsync(statistikId, abbruch);
        if (Statistikkatalog.Ereignisse.All(e => e.Art != ereignisart))
        {
            throw new FachlicherFehler("EREIGNIS_UNBEKANNT", $"Das Ereignis „{ereignisart}“ steht nicht im Ereigniskatalog.");
        }

        if (wirkung == Abowirkung.Aufgabe && (schwellwert is null || !Enum.TryParse<Rolle>(rolle, out _)))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Für „Aufgabe“ bitte Schwellwert und Rolle (z. B. Schulleitung) angeben.");
        }

        var v = vorgaenge.Neu("Live-Trigger vorgeschlagen");
        var abo = new Statistikabo
        {
            StatistikId = s.Id, Ereignisart = ereignisart, Wirkung = wirkung, Schwellwert = schwellwert, Rolle = wirkung == Abowirkung.Aufgabe ? rolle : null,
            VorgeschlagenVonPersonId = ausfuehrung.Person, VorgangId = v.Id,
        };
        db.Add(abo);
        vorgaenge.Bezug(v, nameof(Statistikabo), abo.Id);
        await db.SaveChangesAsync(abbruch);
        return abo.Id;
    }

    private async Task<Statistikabo> AboAsync(Guid id, CancellationToken abbruch) =>
        await (from a in db.Q<Statistikabo>().Where(a => a.Id == id)
               join s in db.Q<Domain.Statistik.Statistik>().Where(s => s.SchuleId == ausfuehrung.Schule) on a.StatistikId equals s.Id
               select a).SingleOrDefaultAsync(abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Abo gibt es nicht.");

    /// <summary>Freigabe durch die Schulleitung (R10) – vorher läuft nichts.</summary>
    public async Task FreigebenAsync(Guid id, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Live-Trigger gibt die Schulleitung frei.");
        }

        var a = await AboAsync(id, abbruch);
        (a.FreigegebenVonPersonId, a.FreigegebenUm) = (ausfuehrung.Person, ausfuehrung.Jetzt);
        vorgaenge.Bezug(vorgaenge.Neu("Live-Trigger freigegeben"), nameof(Statistikabo), a.Id);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task AbschaltenAsync(Guid id, CancellationToken abbruch = default)
    {
        var a = await AboAsync(id, abbruch);
        if (a.VorgeschlagenVonPersonId != ausfuehrung.Person && !await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Abschalten dürfen die vorschlagende Person und die Schulleitung.");
        }

        a.AbgeschaltetUm ??= ausfuehrung.Jetzt;
        vorgaenge.Bezug(vorgaenge.Neu("Live-Trigger abgeschaltet", Umkehrbarkeit.NurKorrigierbar), nameof(Statistikabo), a.Id);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Abozeile>> AbosAsync(CancellationToken abbruch = default)
    {
        var liste = await (from a in db.Q<Statistikabo>()
                           join s in db.Q<Domain.Statistik.Statistik>().Where(s => s.SchuleId == ausfuehrung.Schule) on a.StatistikId equals s.Id
                           select new { a, s.Titel }).ToListAsync(abbruch);
        var namen = await db.Gueltig<Domain.Personen.Personenname>(ausfuehrung.Heute).Where(n => liste.Select(x => x.a.VorgeschlagenVonPersonId).Contains(n.PersonId))
            .ToDictionaryAsync(n => n.PersonId, n => n.Anzeigename, abbruch);
        return liste.Select(x => new Abozeile(x.a.Id, x.Titel, Statistikkatalog.Ereignisse.FirstOrDefault(e => e.Art == x.a.Ereignisart).Bedeutung ?? x.a.Ereignisart, x.a.Wirkung,
            x.a.Schwellwert, x.a.Rolle, x.a.FreigegebenUm is not null, x.a.FreigegebenUm is not null && x.a.AbgeschaltetUm is null,
            namen.GetValueOrDefault(x.a.VorgeschlagenVonPersonId, "?"))).ToList();
    }
}

/// <summary>Führt freigegebene Live-Trigger bei passenden Ereignissen aus (Automatik mit Protokoll, R10).</summary>
public sealed class StatistikaboEmpfaenger(Datenbank db, IServiceProvider dienste) : IEreignisempfaenger
{
    public string Name => "SmartStatistics";

    public bool Interessiert(string art) => Statistikkatalog.Ereignisse.Any(e => e.Art == art);

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        var abos = await (from a in db.Q<Statistikabo>().Where(a => a.Ereignisart == ereignis.Art && a.FreigegebenUm != null && a.AbgeschaltetUm == null)
                          join s in db.Q<Domain.Statistik.Statistik>().Where(s => s.SchuleId == ereignis.SchuleId) on a.StatistikId equals s.Id
                          select new { a, s.Titel }).ToListAsync(abbruch);
        foreach (var x in abos)
        {
            await using var scope = dienste.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var ausfuehrung = sp.GetRequiredService<Ausfuehrung>().AlsAutomatik(ereignis.SchuleId, $"Live-Trigger: {x.Titel}");
            var (_, b) = await sp.GetRequiredService<SmartStatistikDienst>().BeschreibungAsync(x.a.StatistikId, abbruch);
            var antwort = await sp.GetRequiredService<SmartStatistikDienst>().AusfuehrenAsync(b, x.a.StatistikId, null, abbruch);
            if (x.a.Wirkung == Abowirkung.Aufgabe && antwort.Ergebnis?.Gesamt is { } summe && summe >= x.a.Schwellwert && Enum.TryParse<Rolle>(x.a.Rolle, out var rolle))
            {
                var v = sp.GetRequiredService<Vorgaenge>().Neu($"Live-Trigger: Schwellwert erreicht ({x.Titel})", Umkehrbarkeit.Umkehrbar, schuleId: ereignis.SchuleId);
                await sp.GetRequiredService<AufgabenDienst>().AnlegenAsync(v, "SmartStatistics", $"Statistikabo:{x.a.Id:N}:{ausfuehrung.Heute:yyyyMMdd}", nameof(Statistikabo), x.a.Id,
                    rolle, null, $"„{x.Titel}“ hat den Schwellwert {x.a.Schwellwert:0.##} erreicht ({summe:0.##})", ausfuehrung.Jetzt.AddDays(1), "smartstatistik", abbruch: abbruch);
                await sp.GetRequiredService<Datenbank>().SaveChangesAsync(abbruch);
            }
        }
    }
}
