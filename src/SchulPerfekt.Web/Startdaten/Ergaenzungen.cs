using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Ergänzt die Demoschule um Abläufe relativ zu heute (Krankmeldungen, Abwesenheiten, Nachrichten, Aufnahmeverfahren), indem die echten
/// Dienste aufgerufen werden – so entstehen die Daten auf demselben Weg wie im Betrieb (Vorgänge, Ereignisse, Postausgang).
/// </summary>
public static partial class Ergaenzungen
{
    public static async Task AnlegenAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await SzenarienAsync(dienste, demo);
        await MonitoreAsync(dienste, demo);
        await PodiumAsync(dienste, demo);
        await SmartStatistikAsync(dienste, demo);
        await StundenplanregelnAsync(dienste, demo);
        await ErsthelferAsync(dienste, demo);
        await GemeinschaftAsync(dienste, demo);
        await PortfolioAsync(dienste, demo);
        await SportAsync(dienste, demo);
        await ArbeitsschutzAsync(dienste, demo);
        await SchulprogrammAsync(dienste, demo);
        await OeffentlichkeitAsync(dienste, demo);
        await BeratungAsync(dienste, demo);
        await CampusAsync(dienste, demo);
        await TermineAsync(dienste, demo);
    }

    /// <summary>Ersthelfer/innen der Demoschule (FK-16): Herr Brandt (Sport) und Frau Roth (Ganztag) bekommen Hilferufe bei medizinischen Notfällen.</summary>
    private static async Task ErsthelferAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await using var scope = dienste.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<Application.Daten.Datenbank>();
        var a = sp.GetRequiredService<Application.Kern.Ausfuehrung>().AlsAutomatik(demo.SchuleId, "Startdaten");
        var v = sp.GetRequiredService<Application.Kern.Vorgaenge>().Neu("Ersthelfer benannt");
        foreach (var konto in new[] { "lehrkraft-bra", "ogs" })
        {
            var person = await db.Q<Domain.Identitaet.Konto>().Where(k => k.Id == demo.Konten[konto]).Select(k => k.PersonId).SingleAsync();
            db.Add(Domain.Gemeinsam.Zeitachse.Erfassen(new Domain.Identitaet.Rollenvergabe
            {
                PersonId = person, SchuleId = demo.SchuleId, Rolle = Domain.Identitaet.Rolle.Ersthelfer, Bereichsart = Domain.Identitaet.Bereichsart.Schule,
                BereichId = demo.SchuleId,
            }, a.Heute.AddDays(-60), null, v));
        }

        await db.SaveChangesAsync();
    }

    static partial void Szenarien(IServiceProvider dienste, Demoschuldaten demo, List<Func<Task>> schritte);

    private static async Task SzenarienAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        var schritte = new List<Func<Task>>();
        Szenarien(dienste, demo, schritte);
        foreach (var s in schritte)
        {
            await s();
        }
    }
}
