using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 30: Neuigkeiten im Feed, geheime Feedadresse widerrufbar, öffentliche Anmeldung zum Infoabend mit Platzgrenze.</summary>
[Collection("Organisation")]
public sealed class OeffentlichkeitTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Feed_Neuigkeiten_und_Infoabend()
    {
        string token;
        Guid info;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var d = s.ServiceProvider.GetRequiredService<OeffentlichkeitDienst>();
            var n = await d.NeuigkeitAsync("Adventsbasar", "Am Freitag ab 15 Uhr.");
            var alt = await d.NeuigkeitAsync("Alte Meldung", "Text");
            await d.ZurueckziehenAsync(alt);
            token = await d.FeedNeuAsync();
            info = await d.InfoveranstaltungAsync("Infoabend Einschulung", s.ServiceProvider.GetRequiredService<Ausfuehrung>().Jetzt.AddDays(10), "Aula", 3);
        }

        // öffentlicher Abruf ohne Anmeldung
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var d = s.ServiceProvider.GetRequiredService<OeffentlichkeitDienst>();
            var schule = await d.SchuleZumTokenAsync(token);
            schule.ShouldNotBeNull();
            var rss = await d.RssAsync(schule, "https://example.test");
            rss.ShouldContain("Adventsbasar");
            rss.ShouldNotContain("Alte Meldung");
            (await d.TermineIcalAsync(schule)).ShouldContain("Infoabend Einschulung");
            await d.AnmeldenAsync(info, "Familie Test", "test@example.test", 2);
            await d.AnmeldenAsync(info, "Familie Test", "TEST@example.test", 1); // gleiche Adresse: zusammengeführt
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AnmeldenAsync(info, "Familie Zwei", "zwei@example.test", 3))).Grundcode.ShouldBe("AUSGEBUCHT");
            (await d.InfoangeboteAsync(schule)).Single().FreiePlaetze.ShouldBe(2);
            (await d.SchuleZumTokenAsync("falsch")).ShouldBeNull();
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var d = s.ServiceProvider.GetRequiredService<OeffentlichkeitDienst>();
            (await d.InfoveranstaltungenAsync()).Single(i => i.Id == info).Angemeldet.ShouldBe(1);
            await d.FeedNeuAsync();
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<OeffentlichkeitDienst>().SchuleZumTokenAsync(token)).ShouldBeNull("alte Adresse widerrufen");
        }
    }
}
