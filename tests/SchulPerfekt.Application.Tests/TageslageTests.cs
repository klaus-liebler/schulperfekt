using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Bedienhilfen;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Startseite „Guten Morgen“ (FA-1704): Kennzahlen nur für Leitung und Sekretariat, Hinweise zu Kindern nur für Zuständige, ohne Gründe.</summary>
[Collection("Organisation")]
public sealed class TageslageTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Kennzahlen_und_Kinderhinweise_nur_fuer_Zustaendige()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        var klasse2b = umgebung.Demo.Klassen["2b"];
        Guid kind;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            kind = (await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, heute)).Last();
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([kind], heute.AddDays(-9), heute, null, "Magen-Darm, vertraulich");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var lage = await s.ServiceProvider.GetRequiredService<Tageslage>().BerechnenAsync();
            lage.Gruss.ShouldStartWith("Guten");
            lage.Leitung.ShouldBeTrue();
            var kinder = lage.Kennzahlen.Single(k => k.Titel == "Kinder heute erwartet");
            kinder.Erlaeuterung.ShouldContain("krank gemeldet");
            lage.Kennzahlen.ShouldContain(k => k.Titel.StartsWith("Lehrkr"));
            lage.Kennzahlen.ShouldContain(k => k.Titel.StartsWith("Stunde"));
            var hinweis = lage.Kinder.Single(k => k.KindId == kind);
            hinweis.Text.ShouldContain("Fehltage");
            hinweis.Text.ShouldNotContain("Magen");
            lage.Kennzahlen.ShouldAllBe(k => !k.Erlaeuterung.Contains("Magen"));
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var lage = await s.ServiceProvider.GetRequiredService<Tageslage>().BerechnenAsync();
            lage.Kennzahlen.ShouldBeEmpty("Kennzahlen nur für Schulleitung und Sekretariat");
            lage.Kinder.ShouldNotContain(k => k.KindId == kind, "nicht die eigene Klasse");
        }

        await using (var s = umgebung.Als("hausmeister"))
        {
            var lage = await s.ServiceProvider.GetRequiredService<Tageslage>().BerechnenAsync();
            lage.KinderZustaendig.ShouldBeFalse();
            lage.Kinder.ShouldBeEmpty();
            lage.Automatik.ShouldBeEmpty();
        }
    }
}
