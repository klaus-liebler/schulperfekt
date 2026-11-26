using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Identitaet;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;

namespace SchulPerfekt.Infrastructure.Hintergrund;

/// <summary>
/// Zeitplaner (FA-2003, Quartz.NET): Läufe mit Laufprotokoll je Schule als Automatik (FK-00 R7). Ein gescheiterter Lauf erzeugt eine Aufgabe
/// für die Systemverwaltung.
/// </summary>
[DisallowConcurrentExecution]
public sealed class Planlauf(IServiceScopeFactory bereiche, ILogger<Planlauf> log) : IJob
{
    public const string Nachfrage = "Nachfrage bei unerklärtem Fehlen";
    public const string Kenntnisnahmen = "Kenntnisnahme Vertretungen";
    public const string Eskalation = "Eskalation von Aufgaben";
    public const string Erinnerungen = "Erinnerungen an Bestätigungen";
    public const string Konten = "Konten nach Abgang sperren";
    public const string Uebung = "Übungsumgebung zurücksetzen";
    public const string Sicherung = "Sicherung prüfen";
    public const string Gesundheit = "Notfallinformationen prüfen";
    public const string Foerderplaene = "Förderpläne zur Überprüfung";
    public const string Pruefungen = "Prüffristen von Anlagen";
    public const string Mahnungen = "Überfällige Ausleihen";
    public const string Nachweise = "Belehrungen und Nachweise";

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken)
    {
        var art = context.JobDetail.JobDataMap.GetString("art")!;
        var zeitpunkt = await AusfuehrenAsync(bereiche, art, cancellationToken);
        if (!zeitpunkt.Erfolgreich)
        {
            log.LogWarning("Lauf {Art} gescheitert: {Fehler}", art, zeitpunkt.Fehler);
        }
    }

    public static async Task<Zeitplanerlauf> AusfuehrenAsync(IServiceScopeFactory bereiche, string art, CancellationToken abbruch = default)
    {
        await using var scope = bereiche.CreateAsyncScope();
        var a = scope.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(null, art);
        var laeufe = scope.ServiceProvider.GetRequiredService<Zeitplanerlaeufe>();
        var lauf = await laeufe.AusfuehrenAsync(art, async schule =>
        {
            await using var s = bereiche.CreateAsyncScope();
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var kontext = await db.Q<Schule>().Where(x => x.Id == schule).Select(x => x.Kontext).SingleAsync(abbruch);
            s.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(schule, art, kontext);
            var n = art switch
            {
                Nachfrage => await s.ServiceProvider.GetRequiredService<Application.Aufgaben.Nachfrage>().PruefenAsync(schule, abbruch),
                Kenntnisnahmen => await s.ServiceProvider.GetRequiredService<VertretungDienst>().KenntnisnahmenPruefenAsync(abbruch),
                Eskalation => await s.ServiceProvider.GetRequiredService<AufgabenDienst>().EskalierenAsync(schule, abbruch),
                Erinnerungen => await s.ServiceProvider.GetRequiredService<KommunikationDienst>().ErinnernAsync(schule, abbruch),
                Konten => await s.ServiceProvider.GetRequiredService<KontoDienst>().AbgaengerSperrenAsync(schule, abbruch),
                Pruefungen => await s.ServiceProvider.GetRequiredService<Application.Organisation.GebaeudeDienst>().FristenPruefenAsync(schule, abbruch),
                Nachweise => await s.ServiceProvider.GetRequiredService<Application.Personal.PersonalDienst>().NachweiseErinnernAsync(schule, abbruch),
                Mahnungen => await s.ServiceProvider.GetRequiredService<Application.Organisation.AusleiheDienst>().MahnenAsync(schule, abbruch),
                Foerderplaene => await s.ServiceProvider.GetRequiredService<Application.Foerderung.FoerderDienst>().EvaluationPruefenAsync(schule, abbruch),
                Gesundheit => await s.ServiceProvider.GetRequiredService<Application.Notfall.GesundheitDienst>().ErinnernAsync(schule, abbruch),
                Sicherung when kontext == Ausfuehrungskontext.Echtbetrieb => await s.ServiceProvider.GetRequiredService<Application.Betrieb.BetriebDienst>().SicherungPruefenAsync(schule, abbruch),
                Uebung when kontext == Ausfuehrungskontext.Uebung => await UebungZuruecksetzenAsync(s.ServiceProvider, schule, abbruch),
                _ => 0,
            };
            await db.SaveChangesAsync(abbruch);
            return n;
        }, abbruch);
        if (!lauf.Erfolgreich)
        {
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            foreach (var schule in await db.Q<Schule>().Where(s => s.Kontext == Ausfuehrungskontext.Echtbetrieb).Select(s => s.Id).ToListAsync(abbruch))
            {
                a.SchuleId = schule;
                var v = scope.ServiceProvider.GetRequiredService<Vorgaenge>().Neu("Zeitplanerlauf gescheitert", Umkehrbarkeit.NurKorrigierbar, lauf.Fehler, schule);
                await scope.ServiceProvider.GetRequiredService<AufgabenDienst>().AnlegenAsync(v, "LaufGescheitert", $"Lauf:{lauf.Id:N}", "Zeitplanerlauf", lauf.Id,
                    Rolle.Systemverwaltung, null, $"Lauf „{art}“ gescheitert", a.Jetzt, "betrieb", abbruch: abbruch);
            }

            await db.SaveChangesAsync(abbruch);
        }

        return lauf;
    }

    /// <summary>Übungsumgebung nächtlich zurücksetzen (FK-11 R14): alle Übungsvorgänge seit den Startdaten werden als Gegenvorgang zurückgenommen.</summary>
    private static async Task<int> UebungZuruecksetzenAsync(IServiceProvider sp, Guid schule, CancellationToken abbruch)
    {
        var db = sp.GetRequiredService<Datenbank>();
        var ruecknahme = sp.GetRequiredService<IVorgangsruecknahme>();
        var vorgaenge = await db.Q<Vorgang>().Where(v => v.SchuleId == schule && v.Kontext == Ausfuehrungskontext.Uebung && v.Regel != "Startdaten" && v.MachtRueckgaengigId == null)
            .OrderByDescending(v => v.Zeitpunkt).Take(2000).ToListAsync(abbruch);
        var n = 0;
        foreach (var vorgang in vorgaenge)
        {
            var u = sp.GetRequiredService<Vorgaenge>().Neu("Übung zurückgesetzt", Umkehrbarkeit.NurKorrigierbar, schuleId: schule);
            u.MachtRueckgaengigId = vorgang.Id;
            await db.SaveChangesAsync(abbruch);
            n += await ruecknahme.ZuruecknehmenAsync(vorgang.Id, u.Id, abbruch);
        }

        return n;
    }

    /// <summary>Die Läufe mit ihren Zeitpunkten (Cron in der Zeitzone der Schule); Quartz im Betrieb, <see cref="Spielzeitplaner"/> im Schulungsbetrieb.</summary>
    public static readonly IReadOnlyList<(string Art, string Cron)> Plan =
    [
        (Nachfrage, "0 */5 7-13 ? * MON-FRI"),
        (Kenntnisnahmen, "30 */5 6-15 ? * MON-FRI"),
        (Eskalation, "0 */15 * * * ?"),
        (Erinnerungen, "0 0 7 * * ?"),
        (Konten, "0 0 2 * * ?"),
        (Uebung, "0 0 3 * * ?"),
        (Sicherung, "0 30 6 * * ?"),
        (Gesundheit, "0 15 7 ? * MON-FRI"),
        (Foerderplaene, "0 20 7 ? * MON"),
        (Pruefungen, "0 25 7 ? * MON"),
        (Mahnungen, "0 30 7 ? * MON"),
        (Nachweise, "0 35 7 1 * ?"),
    ];

    public static void Einrichten(IQuartzBuilder q)
    {
        foreach (var (art, cron) in Plan)
        {
            var schluessel = new JobKey(art);
            q.AddJob<Planlauf>(j => j.WithIdentity(schluessel).UsingJobData("art", art));
            q.AddTrigger(t => t.ForJob(schluessel).WithIdentity(art + "-ausloeser").WithCronSchedule(cron, c => c.InTimeZone(Schulzeit.Zone)));
        }
    }
}

/// <summary>
/// Zeitplaner nach Spielzeit (FK-14 R5): prüft jede Sekunde, welche Ausführungszeitpunkte des <see cref="Planlauf.Plan"/> die Spielzeit seit der
/// letzten Prüfung überschritten hat, und startet jeden betroffenen Lauf einmal. Angehalten passiert nichts; nach einem Sprung beginnt die
/// Prüfung beim neuen Zeitpunkt (übersprungene Zeitpunkte werden nicht nachgeholt).
/// </summary>
public sealed class Spielzeitplaner(IServiceScopeFactory bereiche, Spielzeit uhr, ILogger<Spielzeitplaner> log) : Microsoft.Extensions.Hosting.BackgroundService
{
    private readonly List<(string Art, CronExpression Cron)> plan = Planlauf.Plan
        .Select(p => (p.Art, new CronExpression(p.Cron, Schulzeit.Zone))).ToList();

    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        var letzte = uhr.GetUtcNow();
        var weltstand = uhr.Weltstand;
        using var takt = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await takt.WaitForNextTickAsync(abbruch))
        {
            if (uhr.Wartung)
            {
                continue;
            }

            var jetzt = uhr.GetUtcNow();
            if (uhr.Weltstand != weltstand || jetzt < letzte)
            {
                (letzte, weltstand) = (jetzt, uhr.Weltstand);
                continue;
            }

            foreach (var art in Faellig(letzte, jetzt))
            {
                try
                {
                    await Planlauf.AusfuehrenAsync(bereiche, art, abbruch);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogWarning(e, "Lauf {Art} nach Spielzeit gescheitert", art);
                }
            }

            letzte = jetzt;
        }
    }

    /// <summary>Läufe mit mindestens einem Ausführungszeitpunkt in (von, bis].</summary>
    public IEnumerable<string> Faellig(DateTimeOffset von, DateTimeOffset bis) =>
        plan.Where(p => p.Cron.GetNextValidTimeAfter(von) is { } n && n <= bis).Select(p => p.Art);
}
