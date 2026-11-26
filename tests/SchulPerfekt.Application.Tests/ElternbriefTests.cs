using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Elternbriefe (Klaus, 24.11.2026): Jahrgänge und Klassen kombiniert, bereinigter Rich-Text, Gestaltung, persönliche Anrede je Empfänger.</summary>
[Collection("Organisation")]
public sealed class ElternbriefTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Jahrgang_und_Klasse_mit_persoenlicher_Anrede_und_Briefkopf()
    {
        Guid id;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var k = s.ServiceProvider.GetRequiredService<KommunikationDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => k.EntwurfAsync("x", "y", [], Wichtigkeit.Info, Bestaetigungsregel.Keine, Bestaetigungsart.Gelesen, null, null)))
                .Grundcode.ShouldBe("ZIEL_FEHLT");
            id = await k.EntwurfAsync("Laternenfest", "<p>{{Anrede formal}}</p><p>{{Vorname Kind}} darf eine Laterne mitbringen.<script>alert(1)</script></p>",
                [new Nachrichtenziel { Art = Zielart.Jahrgang, Jahrgang = 2 }, new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = umgebung.Demo.Klassen["1a"] }],
                Wichtigkeit.Info, Bestaetigungsregel.Keine, Bestaetigungsart.Gelesen, null, null, gestaltung: Briefgestaltung.Schulbriefkopf);
            (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Nachricht>().SingleAsync(n => n.Id == id)).Inhalt.ShouldNotContain("script");
            (await k.ZieltextAsync(id)).ShouldBe("1a, Jahrgang 2");
            var (muster, fuer) = await k.BriefAsync(id, false);
            muster.ShouldContain("Sehr geehrte Frau Mustermann,");
            muster.ShouldContain("Grundschule am Lindenhof", Case.Sensitive, "Schulbriefkopf");
            fuer.ShouldContain("Muster");
            var v = await k.VorschauAsync(id);
            v.Kinder.ShouldBeGreaterThan(100, "vier Klassen des Jahrgangs 2 und die 1a");
            await k.VersendenAsync(id);
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var brief = s.ServiceProvider.GetRequiredService<Briefdarstellung>();
            var e = (await s.ServiceProvider.GetRequiredService<KommunikationDienst>().PosteingangAsync()).First(x => x.Nachricht.Id == id);
            var html = await brief.HtmlAsync(e.Nachricht, s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>().PersonId, [e.KindId]);
            html.ShouldContain("Sehr geehrte Frau Berger,");
            html.ShouldContain("Mia darf eine Laterne mitbringen.");
        }
    }
}
