using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Campus;
using SchulPerfekt.Application.Gemeinschaft;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Sport;
using SchulPerfekt.Application.Termine;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Sport;
using SchulPerfekt.Domain.Termine;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Einheitliche Korrekturregel (Klaus, 24.11.2026): 30 Minuten ohne Begründung für die eintragende Person, sonst mit Begründung; nichts verschwindet spurlos.</summary>
[Collection("Organisation")]
public sealed class KorrekturTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public void Regel_ohne_Grund_nur_eigene_im_Fenster()
    {
        var t0 = DateTimeOffset.UnixEpoch;
        Korrekturregel.Pruefen(true, t0, t0.AddMinutes(29), false, null);
        Should.Throw<FachlicherFehler>(() => Korrekturregel.Pruefen(true, t0, t0.AddMinutes(31), false, null)).Grundcode.ShouldBe("GRUND_FEHLT");
        Should.Throw<FachlicherFehler>(() => Korrekturregel.Pruefen(false, t0, t0, true, null)).Grundcode.ShouldBe("GRUND_FEHLT");
        Should.Throw<FachlicherFehler>(() => Korrekturregel.Pruefen(false, t0, t0, false, "x")).Grundcode.ShouldBe("KEIN_RECHT");
        Korrekturregel.Pruefen(false, t0, t0.AddDays(3), true, "Tippfehler");
    }

    [Fact]
    public async Task Aufladung_storniert_per_Gegenbuchung_Fund_und_Nachweis_zurueckgezogen()
    {
        var lena = umgebung.Demo.Personen["lena"];
        await using (var s = umgebung.Als("sekretariat"))
        {
            var m = s.ServiceProvider.GetRequiredService<MensaDienst>();
            var vorher = (await m.KindAsync(lena))!.Guthaben;
            await m.AufladenAsync(lena, 50m, "Bareinzahlung");
            var b = (await m.KindAsync(lena))!.Buchungen!.First(x => x.Aufladung && x.Betrag == 50m && !x.Storniert);
            await m.AufladungStornierenAsync(b.Id, null);
            (await Should.ThrowAsync<FachlicherFehler>(() => m.AufladungStornierenAsync(b.Id, "nochmal"))).Grundcode.ShouldBe("SCHON_STORNIERT");
            var k = (await m.KindAsync(lena))!;
            k.Guthaben.ShouldBe(vorher);
            k.Buchungen!.Single(x => x.Id == b.Id).Storniert.ShouldBeTrue();

            var g = s.ServiceProvider.GetRequiredService<GemeinschaftDienst>();
            var fund = await g.FundAsync("Rote Mütze", "Flur", null);
            await g.FundZurueckziehenAsync(fund, null);
            (await g.FundbueroAsync()).ShouldNotContain(f => f.Id == fund);
        }

        Guid nachweis;
        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var sp = s.ServiceProvider.GetRequiredService<SportDienst>();
            await sp.NachweisAsync(lena, Sportnachweisart.SchwimmGold, Schulzeit.Heute(umgebung.Zeit));
            nachweis = (await sp.KlasseAsync(umgebung.Demo.Klassen["4d"])).Single(z => z.KindId == lena).NachweisIds!.Last();
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var sp = s.ServiceProvider.GetRequiredService<SportDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => sp.NachweisZurueckziehenAsync(nachweis, null))).Grundcode.ShouldBe("GRUND_FEHLT", "fremder Eintrag nur mit Grund");
            await sp.NachweisZurueckziehenAsync(nachweis, "falsches Kind");
            (await sp.KlasseAsync(umgebung.Demo.Klassen["4d"])).Single(z => z.KindId == lena).NachweisIds!.ShouldNotContain(nachweis);
        }
    }

    [Fact]
    public async Task Beschluss_entfernen_nur_solange_das_Protokoll_offen_ist()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        await using var s = umgebung.Als("schulleitung");
        var d = s.ServiceProvider.GetRequiredService<SitzungDienst>();
        var id = await d.AnlegenAsync(Sitzungsart.Dienstbesprechung, "Korrekturtest", Schulzeit.AlsUtc(heute.AddDays(9), new TimeOnly(13, 0)), "Aula", ["Punkt"]);
        var b = await d.BeschlussAsync(id, 1, "Versehentlich erfasst", 0, 0, 0, null, null);
        await d.BeschlussEntfernenAsync(b);
        (await d.ListeAsync()).Single(x => x.Id == id).Beschluesse.ShouldBeEmpty();
        var b2 = await d.BeschlussAsync(id, 1, "Bleibt", 0, 0, 0, null, null);
        await d.ProtokollAsync(id, "kurz");
        await d.AbschliessenAsync(id);
        (await Should.ThrowAsync<FachlicherFehler>(() => d.BeschlussEntfernenAsync(b2))).Grundcode.ShouldBe("ABGESCHLOSSEN");
    }
}
