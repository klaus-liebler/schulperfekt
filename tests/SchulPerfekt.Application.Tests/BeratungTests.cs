using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Wohlbefinden;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Wohlbefinden;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>
/// Modul 24, zweite Ausbaustufe: Beratungsfälle nur für das Beratungsteam (FA-2402), Kinderschutzablauf (FA-704), Feedback nur für die Lehrkraft
/// (FA-2404) und Beschwerden mit Zuständigkeit und Frist (FA-2405).
/// </summary>
[Collection("Organisation")]
public sealed class BeratungTests(OrganisationUmgebung umgebung)
{
    private AsyncServiceScope AlsKind(Guid kind)
    {
        var s = umgebung.Dienste.CreateAsyncScope();
        var a = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
        (a.PersonId, a.SchuleId, a.Kanal) = (kind, umgebung.Demo.SchuleId, Kanal.Elternportal);
        return s;
    }

    [Fact]
    public async Task Beratungsfall_aus_Meldung_sieht_nur_das_Beratungsteam()
    {
        await using (var s = AlsKind(umgebung.Demo.Personen["lena"]))
        {
            await s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().MeldenAsync(Kummerart.SorgeUmAndere, "Ein Kind aus meiner Klasse weint jeden Morgen.");
        }

        Guid fall;
        await using (var s = umgebung.Als("lehrkraft-som"))
        {
            var w = s.ServiceProvider.GetRequiredService<WohlbefindenDienst>();
            var m = (await w.KummerkastenAsync()).First(x => x.Text.Contains("weint jeden Morgen", StringComparison.Ordinal));
            var d = s.ServiceProvider.GetRequiredService<BeratungDienst>();
            fall = await d.FallAnlegenAsync("Sorge um ein Kind", Dringlichkeit.Hoch, kummermeldung: m.Id);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.FallAnlegenAsync("doppelt", Dringlichkeit.Mittel, kummermeldung: m.Id))).Grundcode.ShouldBe("SCHON_UEBERNOMMEN");
            await d.EintragAsync(fall, Beratungseintragsart.Gespraech, "Gespräch mit der Klassenleitung geführt.", Schulzeit.Heute(umgebung.Zeit).AddDays(3));
            var f = (await d.FaelleAsync()).Single(x => x.Id == fall);
            f.AusMeldung.ShouldBeTrue();
            f.Protokoll.Single().Text.ShouldContain("Klassenleitung");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.InKinderschutzAsync(fall, "x"))).Grundcode.ShouldBe("KIND_FEHLT");
            (await w.KummerkastenAsync()).Single(x => x.Id == m.Id).Gelesen.ShouldBeTrue();
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<BeratungDienst>().FaelleAsync()))
                .Grundcode.ShouldBe("KEIN_RECHT", "Beratungsfälle sind auch für die Schulleitung gesperrt");
        }
    }

    [Fact]
    public async Task Kinderschutz_melden_alle_Beschaeftigten_sehen_nur_Schulleitung_und_Beratungsteam()
    {
        var kind = umgebung.Demo.Personen["lena"];
        Guid vorgang;
        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var d = s.ServiceProvider.GetRequiredService<BeratungDienst>();
            vorgang = await d.KinderschutzMeldenAsync(kind, "Blaue Flecken an beiden Oberarmen beim Umziehen im Sport, am Montag 8 Uhr.");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.KinderschutzAsync())).Grundcode.ShouldBe("KEIN_RECHT", "die meldende Lehrkraft sieht den Vorgang nicht");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<BeratungDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.KinderschutzSchrittAsync(vorgang, Kinderschutzschritt.Elterngespraech, "kurz")))
                .Grundcode.ShouldBe("ABLAUF", "Überspringen nur mit Begründung");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.KinderschutzSchrittAsync(vorgang, Kinderschutzschritt.Jugendamt,
                "Ohne Einschätzung direkt an das Jugendamt, weil wir es so wollen.", Gefaehrdungsstufe.Hilfebedarf))).Grundcode.ShouldBe("ABLAUF");
            await d.KinderschutzSchrittAsync(vorgang, Kinderschutzschritt.Teamberatung, "Beratung mit Klassenleitung und Schulsozialarbeit.");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.KinderschutzSchrittAsync(vorgang, Kinderschutzschritt.Gefaehrdungseinschaetzung, "Fallbesprechung")))
                .Grundcode.ShouldBe("ABLAUF", "Einschätzung braucht Stufe und Fachkraft");
            await d.KinderschutzSchrittAsync(vorgang, Kinderschutzschritt.Gefaehrdungseinschaetzung, "Anonymisierte Fallbesprechung.", Gefaehrdungsstufe.Hilfebedarf,
                "Beratungsstelle Lindenbrück");
            var k = (await d.KinderschutzAsync()).Single(x => x.Id == vorgang);
            k.Schritt.ShouldBe(Kinderschutzschritt.Gefaehrdungseinschaetzung);
            k.Einschaetzung.ShouldBe(Gefaehrdungsstufe.Hilfebedarf);
            k.Protokoll.Count.ShouldBe(3);
            k.Protokoll[0].Text.ShouldContain("Blaue Flecken");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Kinderschutzeintrag>().Where(e => e.KinderschutzvorgangId == vorgang).Select(e => e.Text).FirstAsync())
                .ShouldNotBe(System.Text.Encoding.UTF8.GetBytes("Blaue Flecken"), "Text verschlüsselt");
        }

        Kinderschutzregel.Pruefen(Kinderschutzschritt.Teamberatung, Kinderschutzschritt.Jugendamt, "Akute Gefahr, Kind will nicht nach Hause, Polizei verständigt.",
            Gefaehrdungsstufe.Akut, null, false).ShouldBeNull("bei akuter Gefährdung sofort");
    }

    [Fact]
    public async Task Feedback_sieht_nur_die_Lehrkraft_bis_sie_freigibt()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        Guid runde, klasse;
        await using (var s = umgebung.Als("lehrkraft-han"))
        {
            var d = s.ServiceProvider.GetRequiredService<FeedbackDienst>();
            klasse = (await d.EigeneKlassenAsync()).First().Id;
            runde = await d.StartenAsync(klasse);
        }

        IReadOnlyList<Guid> kinder;
        await using (var s = umgebung.Als("schulleitung"))
        {
            kinder = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse, heute);
        }

        for (var i = 0; i < 5; i++)
        {
            await using var s = AlsKind(kinder[i]);
            var d = s.ServiceProvider.GetRequiredService<FeedbackDienst>();
            (await d.OffenAsync()).ShouldContain(o => o.Id == runde);
            await d.AntwortenAsync(runde, Enum.GetValues<Feedbackaspekt>().ToDictionary(a => a, a => i % 2 == 0 ? 4 : 3), i == 0 ? "Mehr Lieder singen" : null);
        }

        await using (var s = AlsKind(kinder[0]))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<FeedbackDienst>()
                .AntwortenAsync(runde, Enum.GetValues<Feedbackaspekt>().ToDictionary(a => a, _ => 1), null))).Grundcode.ShouldBe("SCHON_GEANTWORTET");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<FeedbackDienst>();
            (await d.ErgebnisseAsync()).ShouldNotContain(e => e.Id == runde, "ohne Freigabe nicht für die Schulleitung");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.FreigebenAsync(runde, true))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("lehrkraft-han"))
        {
            var d = s.ServiceProvider.GetRequiredService<FeedbackDienst>();
            var e = (await d.ErgebnisseAsync()).Single(x => x.Id == runde);
            e.Auswertbar.ShouldBeTrue();
            e.Werte.Single(w => w.Aspekt == Feedbackaspekt.Fairness).Mittelwert.ShouldBe(3.6);
            e.Wuensche.ShouldBe(["Mehr Lieder singen"]);
            await d.FreigebenAsync(runde, true);
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            (await s.ServiceProvider.GetRequiredService<FeedbackDienst>().ErgebnisseAsync()).ShouldContain(e => e.Id == runde && !e.Eigene);
        }
    }

    [Fact]
    public async Task Beschwerde_mit_Zustaendigkeit_Frist_und_Antwort()
    {
        Guid zustaendig;
        Guid id;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var d = s.ServiceProvider.GetRequiredService<BeschwerdeDienst>();
            var person = (await d.PersonenSuchenAsync("Brandt", true)).First();
            zustaendig = person.Id;
            id = await d.AufnehmenAsync(Beschwerdekanal.Telefon, "Familie Berger", "Hausaufgaben zu umfangreich", "Täglich über eine Stunde.", zustaendig);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AufnehmenAsync(Beschwerdekanal.Brief, "", "x", "y", zustaendig))).Grundcode.ShouldBe("ANGABE_FEHLT");
            (await d.ListeAsync()).ShouldContain(b => b.Id == id);
        }

        await using (var s = umgebung.Als("lehrkraft-han"))
        {
            var d = s.ServiceProvider.GetRequiredService<BeschwerdeDienst>();
            (await d.ListeAsync()).ShouldNotContain(b => b.Id == id, "nur die eigenen");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.BeantwortenAsync(id, "x"))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var d = s.ServiceProvider.GetRequiredService<BeschwerdeDienst>();
            var b = (await d.ListeAsync()).Single(x => x.Id == id);
            await d.BeantwortenAsync(id, BeschwerdeDienst.Vorlage(BeschwerdeDienst.Vorlagen[2], b.Frist));
            (await d.ListeAsync()).ShouldNotContain(x => x.Id == id, "beantwortete nur auf Wunsch");
            (await d.ListeAsync(true)).Single(x => x.Id == id).BeantwortetAm.ShouldNotBeNull();
        }
    }
}
