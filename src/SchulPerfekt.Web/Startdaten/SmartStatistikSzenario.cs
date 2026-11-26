using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Statistik;
using SchulPerfekt.Fachregeln;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// SmartStatistics in der Demoschule (FK-13): ein freigegebener KI-Client „Claude Desktop (Demo)“ (Rücksprung auf localhost), zwei gespeicherte
/// Statistiken der Schulleitung und ein freigegebener Live-Trigger „ab 15 Fehltagen am Tag eine Aufgabe“.
/// </summary>
public static partial class Ergaenzungen
{
    public const string DemoClientAdresse = "http://localhost:33418/callback";

    private static async Task SmartStatistikAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        async Task Als(string konto, Func<IServiceProvider, Task> arbeit)
        {
            await using var scope = dienste.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var k = await sp.GetRequiredService<Datenbank>().Q<Konto>().SingleAsync(x => x.Id == demo.Konten[konto]);
            var a = sp.GetRequiredService<Ausfuehrung>();
            (a.KontoId, a.PersonId, a.SchuleId, a.ZweiterFaktor) = (k.Id, k.PersonId, demo.SchuleId, true);
            await arbeit(sp);
        }

        await Als("systemverwaltung", sp => sp.GetRequiredService<AgentenDienst>().ClientAnlegenAsync("Claude Desktop (Demo)", [DemoClientAdresse]));
        await Als("schulleitung", async sp =>
        {
            var d = sp.GetRequiredService<SmartStatistikDienst>();
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;
            var leer = new Dictionary<string, IReadOnlyList<string>>();
            await d.SpeichernAsync("Ganztag nach Jahrgang (Schülerzahlen)", new Statistikbeschreibung("schueler", ["jahrgang", "ganztag"], leer, heute, heute, "Balken"), true, false);
            var fehltage = await d.SpeichernAsync("Krankmeldungen heute je Jahrgang", new Statistikbeschreibung("fehltage", ["jahrgang"], leer, heute, heute, "Kachel"), false, true);
            var a = sp.GetRequiredService<StatistikaboDienst>();
            var abo = await a.VorschlagenAsync(fehltage, Ereignisarten.SchuelerabwesenheitGemeldet, Abowirkung.Aufgabe, 15, nameof(Rolle.Schulleitung));
            await a.FreigebenAsync(abo);
        });
    }
}
