using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Foerderung;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 7: sonderpädagogischer Bedarf versioniert (FA-702), Schulbegleitung sieht nur das begleitete Kind (FA-705).</summary>
[Collection("Organisation")]
public sealed class SonderpaedagogikTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Bedarf_festgestellt_braucht_Bescheid_und_bekommt_eine_Ueberpruefung()
    {
        var mia = umgebung.Demo.Personen["mia"];
        var heute = Schulzeit.Heute(umgebung.Zeit);
        await using var s = umgebung.Als("schulleitung");
        var d = s.ServiceProvider.GetRequiredService<SonderpaedagogikDienst>();
        await d.BedarfAsync(mia, Foerderschwerpunkt.Sprache, Verfahrensstand.Beantragt, null, null, null, heute.AddDays(-60));
        (await Should.ThrowAsync<FachlicherFehler>(() => d.BedarfAsync(mia, Foerderschwerpunkt.Sprache, Verfahrensstand.Festgestellt, null, null, null, heute)))
            .Grundcode.ShouldBe("ANGABE_FEHLT");
        await d.BedarfAsync(mia, Foerderschwerpunkt.Sprache, Verfahrensstand.Festgestellt, Foerderort.GemeinsamesLernen, heute.AddDays(-3), null, heute);
        var b = (await d.BedarfeAsync(mia)).Single(x => x.Schwerpunkt == Foerderschwerpunkt.Sprache);
        b.Stand.ShouldBe(Verfahrensstand.Festgestellt);
        b.UeberpruefenBis.ShouldBe(heute.AddYears(1));
    }

    [Fact]
    public async Task Schulbegleitung_sieht_nur_ihr_Kind_und_nur_in_der_Laufzeit()
    {
        var lena = umgebung.Demo.Personen["lena"];
        var mia = umgebung.Demo.Personen["mia"];
        var begleitung = umgebung.Demo.Personen["schulbegleitung"];
        var heute = Schulzeit.Heute(umgebung.Zeit);
        Guid id;
        await using (var s = umgebung.Als("sekretariat"))
        {
            id = await s.ServiceProvider.GetRequiredService<SonderpaedagogikDienst>().BegleitungAsync(lena, begleitung, "Lebenshilfe Lindenbrück", 20m, heute.AddDays(-7), null);
        }

        await using (var s = umgebung.Als("schulbegleitung"))
        {
            var r = s.ServiceProvider.GetRequiredService<Rechtepruefer>();
            (await r.EigeneRollenAsync()).ShouldContain(x => x.Rolle == Rolle.Schulbegleitung);
            (await r.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Foerderung, new Gegenstandsbereich(umgebung.Demo.SchuleId, null, lena))).Erlaubt.ShouldBeTrue();
            (await r.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Foerderung, new Gegenstandsbereich(umgebung.Demo.SchuleId, null, mia))).Erlaubt.ShouldBeFalse();
            (await r.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, new Gegenstandsbereich(umgebung.Demo.SchuleId, null, lena))).Erlaubt.ShouldBeFalse("keine Noten");
            var tag = (await s.ServiceProvider.GetRequiredService<SonderpaedagogikDienst>().MeinTagAsync()).Single();
            tag.Begleitung.KindId.ShouldBe(lena);
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            await s.ServiceProvider.GetRequiredService<SonderpaedagogikDienst>().BegleitungBeendenAsync(id, heute.AddDays(-1));
        }

        await using (var s = umgebung.Als("schulbegleitung"))
        {
            (await s.ServiceProvider.GetRequiredService<Rechtepruefer>().EigeneRollenAsync()).ShouldNotContain(x => x.Rolle == Rolle.Schulbegleitung, "nach dem Ende keine Rolle");
        }
    }
}
