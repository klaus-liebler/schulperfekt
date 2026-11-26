using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Lernen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Lernen;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 26: Portfolio gehört dem Kind, Lehrkräfte ergänzen Zertifikate und Wettbewerbe.</summary>
[Collection("Organisation")]
public sealed class PortfolioTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Kind_fuehrt_sein_Portfolio_Lehrkraft_traegt_Zertifikat_ein_Export_nur_freigegeben()
    {
        Guid lena, arbeit;
        await using (var s = umgebung.Als("schueler-lena", kanal: Kanal.LehrkraefteApp))
        {
            var p = s.ServiceProvider.GetRequiredService<PortfolioDienst>();
            lena = s.ServiceProvider.GetRequiredService<Ausfuehrung>().Person;
            arbeit = await p.EintragAsync(lena, Portfolioart.Arbeit, "Mein Vortrag über Igel", "mit Plakat");
            (await Should.ThrowAsync<FachlicherFehler>(() => p.EintragAsync(lena, Portfolioart.Zertifikat, "Selbst ausgestellt", null))).Grundcode.ShouldBe("ART_UNPASSEND");
            await p.EintragAsync(lena, Portfolioart.Reflexion, "Was ich beim Vortrag gelernt habe", null);
            await p.FreigebenAsync(arbeit, true);
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var p = s.ServiceProvider.GetRequiredService<PortfolioDienst>();
            var z = await p.EintragAsync(lena, Portfolioart.Zertifikat, "Lesepass Stufe 3", null);
            (await Should.ThrowAsync<FachlicherFehler>(() => p.FreigebenAsync(z, true))).Grundcode.ShouldBe("NICHT_EIGEN");
            var w = await p.WettbewerbAsync("Känguru der Mathematik", s.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute, [lena]);
            await p.ErgebnisAsync(w, lena, "Urkunde, 72 Punkte");
            (await p.PortfolioAsync(lena)).ShouldContain(e => e.Art == Portfolioart.Wettbewerb && e.Inhalt == "Urkunde, 72 Punkte");
        }

        await using (var s = umgebung.Als("schueler-lena", kanal: Kanal.LehrkraefteApp))
        {
            var p = s.ServiceProvider.GetRequiredService<PortfolioDienst>();
            var bewerbung = await p.ExportAsync(lena, nurFreigegeben: true);
            bewerbung.ShouldContain("Igel");
            bewerbung.ShouldNotContain("gelernt habe");
            (await p.ExportAsync(lena, false)).ShouldContain("Lesepass");
            var zert = (await p.PortfolioAsync(lena)).First(e => e.Art == Portfolioart.Zertifikat);
            (await Should.ThrowAsync<FachlicherFehler>(() => p.EntfernenAsync(zert.Id))).Grundcode.ShouldBe("NICHT_EIGEN");
            await p.EntfernenAsync(arbeit);
        }

        // fremde Eltern sehen nichts
        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<PortfolioDienst>().PortfolioAsync(lena));
        }
    }
}
