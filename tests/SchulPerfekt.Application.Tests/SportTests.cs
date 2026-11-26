using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Sport;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Sport;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 27: Schwimmfähigkeit abgeleitet aus Nachweisen, Sportfest mit Punkten.</summary>
[Collection("Organisation")]
public sealed class SportTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Schwimmnachweis_macht_schwimmfaehig_Sportfest_rechnet_Punkte()
    {
        await using var s = umgebung.Als("lehrkraft-bra");
        var sport = s.ServiceProvider.GetRequiredService<SportDienst>();
        var klasse = umgebung.Demo.Klassen["2a"];
        var kinder = await sport.KlasseAsync(klasse);
        var kind = kinder[0].KindId;
        var heute = s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Kern.Ausfuehrung>().Heute;
        (await sport.OhneSchwimmnachweisAsync(klasse)).ShouldContain(kinder[0].Name);
        await sport.NachweisAsync(kind, Sportnachweisart.Seepferdchen, heute.AddMonths(-3));
        (await Should.ThrowAsync<FachlicherFehler>(() => sport.NachweisAsync(kind, Sportnachweisart.SchwimmGold, heute.AddDays(3)))).Grundcode.ShouldBe("DATUM_ZUKUNFT");
        (await sport.KlasseAsync(klasse)).Single(k => k.KindId == kind).Schwimmfaehig.ShouldBeTrue();

        var fest = await sport.SportfestAsync("Sportfest", heute);
        await sport.WertAsync(fest, kind, Sportdisziplin.Sprint50, 9.8m);
        await sport.WertAsync(fest, kind, Sportdisziplin.Sprint50, 9.2m); // zweiter Lauf zählt
        await sport.WertAsync(fest, kind, Sportdisziplin.Weitsprung, 2.8m);
        await sport.WertAsync(fest, kind, Sportdisziplin.Wurf80, 18m);
        var z = (await sport.ErgebnisseAsync(fest, klasse)).Single(e => e.KindId == kind);
        z.Werte[Sportdisziplin.Sprint50].ShouldBe(9.2m);
        z.Ergebnis.Punkte.ShouldBeGreaterThan(0);
        (await Should.ThrowAsync<FachlicherFehler>(() => sport.WertAsync(fest, kind, Sportdisziplin.Wurf80, 900m))).Grundcode.ShouldBe("WERT_UNPLAUSIBEL");

        // Eltern fremder Kinder sehen keine Klassenliste
        await using var e = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal);
        await Should.ThrowAsync<FachlicherFehler>(() => e.ServiceProvider.GetRequiredService<SportDienst>().KlasseAsync(klasse));
    }
}
