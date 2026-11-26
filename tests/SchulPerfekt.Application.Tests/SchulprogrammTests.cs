using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Application.Personal;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 29: Konzeptfassungen mit Beschluss, Fortbildungsplan mit zugeordneten Anträgen.</summary>
[Collection("Organisation")]
public sealed class SchulprogrammTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Beschlossene_Fassung_bleibt_Ueberarbeitung_erzeugt_neue_Fassung()
    {
        await using var s = umgebung.Als("schulleitung");
        var d = s.ServiceProvider.GetRequiredService<SchulprogrammDienst>();
        var heute = s.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute;
        var k = await d.KonzeptAsync(Konzeptart.Fahrtenkonzept, "Fahrtenkonzept", "Entwurf 1", 12);
        await d.UeberarbeitenAsync(k, "Entwurf 1b");
        (await d.FassungenAsync(k)).Count.ShouldBe(1, "ein offener Entwurf wird ersetzt");
        await d.BeschliessenAsync(k, "Schulkonferenz", heute, 24);
        (await Should.ThrowAsync<FachlicherFehler>(() => d.BeschliessenAsync(k, "Schulkonferenz", heute, 24))).Grundcode.ShouldBe("SCHON_BESCHLOSSEN");
        await d.UeberarbeitenAsync(k, "Fassung 2");
        var f = await d.FassungenAsync(k);
        f.Count.ShouldBe(2);
        f.Single(x => x.Nummer == 1).Inhalt.ShouldBe("Entwurf 1b");
        var zeile = (await d.KonzepteAsync()).Single(x => x.Id == k);
        zeile.BeschlosseneFassung.ShouldBe(1);
        zeile.EntwurfOffen.ShouldBeTrue();
        zeile.Wiedervorlage.ShouldBe(heute.AddMonths(24));

        await using var l = umgebung.Als("lehrkraft-lor");
        (await l.ServiceProvider.GetRequiredService<SchulprogrammDienst>().KonzepteAsync()).ShouldContain(x => x.Id == k, "Kollegium liest mit");
        await Should.ThrowAsync<FachlicherFehler>(() => l.ServiceProvider.GetRequiredService<SchulprogrammDienst>().BeschliessenAsync(k, "x", heute, 12));
    }

    [Fact]
    public async Task Fortbildungsplan_ordnet_Antraege_dem_Bedarf_zu()
    {
        await using (var l = umgebung.Als("lehrkraft-lor"))
        {
            var heute = l.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute;
            await l.ServiceProvider.GetRequiredService<PersonalDienst>().FortbildungBeantragenAsync("Lesen fördern im Anfangsunterricht", "QUA-LiS", heute.AddDays(20), heute.AddDays(20), 80m);
        }

        await using var s = umgebung.Als("schulleitung");
        var d = s.ServiceProvider.GetRequiredService<SchulprogrammDienst>();
        await d.BedarfAsync("Lesen fördern", 1, 500);
        var zeile = (await d.FortbildungsplanAsync()).Single(b => b.Thema == "Lesen fördern");
        zeile.Antraege.ShouldBeGreaterThanOrEqualTo(1);
    }
}
