using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Gemeinschaft;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 23: Fundbüro mit Frist, Förderverein als eigener Bereich.</summary>
[Collection("Organisation")]
public sealed class GemeinschaftTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Fundbuero_erfassen_abholen_und_erst_nach_Frist_aussondern()
    {
        Guid jacke, dose;
        await using (var s = umgebung.Als("hausmeister"))
        {
            var g = s.ServiceProvider.GetRequiredService<GemeinschaftDienst>();
            jacke = await g.FundAsync("Rote Mütze", "Schulhof", FotoMetadatenTests.JpegMitOrt());
            dose = await g.FundAsync("Brotdose", "Mensa", null);
            (await Should.ThrowAsync<FachlicherFehler>(() => g.AussondernAsync(jacke))).Grundcode.ShouldBe("FRIST_LAEUFT");
            await g.AbgeholtAsync(dose, "Vater von Paul");
            var liste = await g.FundbueroAsync();
            liste.Single(f => f.Id == dose).Stand.ShouldStartWith("abgeholt");
            (await g.FotoAsync(jacke))!.Take(2).ShouldBe([0xFF, 0xD8]);
        }

        // Lehrkräfte dürfen Funde melden und sehen
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await s.ServiceProvider.GetRequiredService<GemeinschaftDienst>().FundbueroAsync()).ShouldContain(f => f.Id == jacke);
        }
    }

    [Fact]
    public async Task Foerderverein_ist_getrennt_auch_von_der_Schulleitung()
    {
        await using (var s = umgebung.Als("schulleitung"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GemeinschaftDienst>().VereinAsync())).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var person = db.Q<Konto>().Where(k => k.Id == umgebung.Demo.Konten["lehrkraft-som"]).Select(k => k.PersonId).Single();
            var v = s.ServiceProvider.GetRequiredService<Vorgaenge>().Neu("Rolle Förderverein (Test)");
            db.Add(Zeitachse.Erfassen(new Rollenvergabe { PersonId = person, SchuleId = umgebung.Demo.SchuleId, Rolle = Rolle.Foerderverein, Bereichsart = Bereichsart.Schule,
                BereichId = umgebung.Demo.SchuleId }, s.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute.AddDays(-1), null, v));
            await db.SaveChangesAsync();
        }

        await using (var s = umgebung.Als("lehrkraft-som"))
        {
            var g = s.ServiceProvider.GetRequiredService<GemeinschaftDienst>();
            var m = await g.MitgliedAsync("Oma Helga", null, 24);
            await g.BeitragAsync(m, 24);
            await g.ZuschussAsync("Spielgeräte", 100, null);
            var stand = await g.VereinAsync();
            stand.Liste.Single(x => x.Id == m).BezahltImJahr.ShouldBe(24);
            stand.Zuschuesse.ShouldBeGreaterThanOrEqualTo(100);
            await g.AustrittAsync(m);
            (await Should.ThrowAsync<FachlicherFehler>(() => g.AustrittAsync(m))).Grundcode.ShouldBe("NICHT_MITGLIED");
        }
    }
}
