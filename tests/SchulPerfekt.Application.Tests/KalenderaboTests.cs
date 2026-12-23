using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Termine;
using SchulPerfekt.Tests.Gemeinsam;
using CorePerfect.Kalender;

namespace SchulPerfekt.Application.Tests;

/// <summary>Persönliches Kalenderabo (UC-307, FA-901): eigene Stunden und Termine in einer Datei.</summary>
[Collection("Organisation")]
public sealed class KalenderaboTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Abo_enthaelt_die_eigenen_Stunden_und_bleibt_mit_falschem_Schluessel_zu()
    {
        string token;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            token = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().KalenderaboAsync();
        }

        await using var offen = umgebung.Dienste.CreateAsyncScope();
        var plan = offen.ServiceProvider.GetRequiredService<StundenplanDienst>();
        (await plan.KalendertermineAsync(token + "x")).ShouldBeNull();
        var eintraege = (await plan.KalendertermineAsync(token)).ShouldNotBeNull();
        eintraege.ShouldNotBeEmpty();
        var a = offen.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
        eintraege.AddRange(await offen.ServiceProvider.GetRequiredService<SchulterminDienst>().KalendertermineAsync(a.Person));
        eintraege.ShouldAllBe(e => e.Kennung.EndsWith("@schulperfekt") && (e.Von != null || e.Ende > e.Beginn));
        Kalenderausgabe.Erzeugen(new("-//SchulPerfekt//DE"), eintraege, a.Jetzt).ShouldContain("BEGIN:VEVENT");
    }
}
