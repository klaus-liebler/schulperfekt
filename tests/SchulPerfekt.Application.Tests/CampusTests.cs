using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Campus;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Campus;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 25: Ausweis mit Sperre (FA-2501), Besucher im Lagebild (FA-2502), Schließfächer mit Warteliste (FA-2503), Mensa (FA-2504).</summary>
[Collection("Organisation")]
public sealed class CampusTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Ausweis_Neuausstellung_sperrt_den_alten_und_Lesegeraet_weist_ab()
    {
        var lena = umgebung.Demo.Personen["lena"];
        await using var s = umgebung.Als("sekretariat");
        var d = s.ServiceProvider.GetRequiredService<CampusDienst>();
        var alt = await d.AusweisAusstellenAsync(lena);
        (await d.PruefenAsync(alt.ToLowerInvariant())).Gueltig.ShouldBeTrue("Kennung unabhängig von Groß- und Kleinschreibung");
        var neu = await d.AusweisAusstellenAsync(lena, "verloren");
        neu.ShouldNotBe(alt);
        var p = await d.PruefenAsync(alt);
        p.Gueltig.ShouldBeFalse();
        p.Grund.ShouldContain("verloren");
        (await d.PruefenAsync(neu)).Name.ShouldNotBeNull();
        (await d.PruefenAsync("XXXX")).Grund.ShouldBe("Unbekannter Ausweis.");
        (await d.OffeneRueckgabenAsync(lena)).ShouldContain(x => x.Contains("Ausweis"));
    }

    [Fact]
    public async Task Besuch_erscheint_im_Haus_bis_zur_Abmeldung_und_Besucherausweis_nur_einmal()
    {
        await using var s = umgebung.Als("sekretariat");
        var d = s.ServiceProvider.GetRequiredService<CampusDienst>();
        var heute = Schulzeit.Heute(umgebung.Zeit);
        var b = await d.BesuchAsync("Herr Krämer (Heizungsbau)", "Wartung Heizung", null, heute, true, 7);
        (await Should.ThrowAsync<FachlicherFehler>(() => d.BesuchAsync("Frau Test", "Gespräch", null, heute, true, 7))).Grundcode.ShouldBe("AUSWEIS_VERGEBEN");
        var vor = await d.BesuchAsync("Frau Lindner", "Hospitation", null, heute.AddDays(2), false);
        (await Should.ThrowAsync<FachlicherFehler>(() => d.AnkunftAsync(vor))).Grundcode.ShouldBe("ANGABE_UNGUELTIG");
        (await d.ImHausAsync()).ShouldContain(x => x.Id == b);
        await d.AbschiedAsync(b);
        (await d.ImHausAsync()).ShouldNotContain(x => x.Id == b);
        (await d.BesucheAsync()).ShouldContain(x => x.Id == vor);
    }

    [Fact]
    public async Task Schliessfach_vergeben_erledigt_den_Wunsch_und_ist_dann_belegt()
    {
        await using var s = umgebung.Als("sekretariat");
        var d = s.ServiceProvider.GetRequiredService<CampusDienst>();
        var lena = umgebung.Demo.Personen["lena"];
        var fach = await d.SchliessfachAsync("T-" + Guid.NewGuid().ToString("N")[..6], "Flur Test", "Code 1234");
        await d.WunschAsync(lena);
        (await Should.ThrowAsync<FachlicherFehler>(() => d.WunschAsync(lena))).Grundcode.ShouldBe("DOPPELT");
        await d.VergebenAsync(fach, lena);
        (await d.WartelisteAsync()).ShouldNotContain(w => w.PersonId == lena);
        (await Should.ThrowAsync<FachlicherFehler>(() => d.VergebenAsync(fach, umgebung.Demo.Personen["mia"]))).Grundcode.ShouldBe("BELEGT");
        var z = (await d.SchliessfaecherAsync()).Single(f => f.Id == fach);
        await d.RueckgabeAsync(z.VergabeId!.Value);
        (await d.SchliessfaecherAsync()).Single(f => f.Id == fach).Person.ShouldBeNull();
    }

    [Fact]
    public async Task Mensa_bestellen_mit_Guthaben_Ausgabe_per_Ausweis_und_Abbestellung_bei_Krankmeldung()
    {
        var mia = umgebung.Demo.Personen["mia"];
        var heute = Schulzeit.Heute(umgebung.Zeit);
        var morgen = heute.AddDays(1);
        var uebermorgen = heute.AddDays(2);
        Guid essenMorgen, essenUebermorgen;
        string kennung;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var m = s.ServiceProvider.GetRequiredService<MensaDienst>();
            essenMorgen = await m.EssenAsync(morgen, "Nudeln mit Tomatensoße", true, Allergene.Gluten, 3.80m);
            essenUebermorgen = await m.EssenAsync(uebermorgen, "Fischstäbchen mit Kartoffelpüree", false, Allergene.Fisch | Allergene.Milch | Allergene.Gluten, 4.10m);
            kennung = await s.ServiceProvider.GetRequiredService<CampusDienst>().AusweisAusstellenAsync(mia);
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var m = s.ServiceProvider.GetRequiredService<MensaDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => m.BestellenAsync(essenMorgen, mia))).Grundcode.ShouldBe("GUTHABEN");
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            await s.ServiceProvider.GetRequiredService<MensaDienst>().AufladenAsync(mia, 20m, "Bareinzahlung");
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var m = s.ServiceProvider.GetRequiredService<MensaDienst>();
            await m.BestellenAsync(essenMorgen, mia);
            await m.BestellenAsync(essenUebermorgen, mia);
            (await Should.ThrowAsync<FachlicherFehler>(() => m.BestellenAsync(essenMorgen, mia))).Grundcode.ShouldBe("SCHON_BESTELLT");
            (await m.ElternAsync()).Single(k => k.KindId == mia).Guthaben.ShouldBe(20m - 3.80m - 4.10m);
        }

        // Ausgabe morgen per Ausweis, dann Krankmeldung für übermorgen
        umgebung.Zeit.AdjustTime(Schulzeit.AlsUtc(morgen, new TimeOnly(12, 30)));
        try
        {
            await using (var s = umgebung.Als("sekretariat"))
            {
                var m = s.ServiceProvider.GetRequiredService<MensaDienst>();
                (await m.AusgebenAsync(kennung)).Ok.ShouldBeTrue();
                (await m.AusgebenAsync(kennung)).Text.ShouldStartWith("Schon ausgegeben");
            }

            await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
            {
                await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([mia], uebermorgen, uebermorgen, null, "Fieber");
            }

            await using (var s = umgebung.Als("sekretariat"))
            {
                var db = s.ServiceProvider.GetRequiredService<Datenbank>();
                var ereignis = await db.Q<AusgehendesEreignis>().Where(e => e.Art == Kern.Ereignisarten.SchuelerabwesenheitGemeldet).OrderByDescending(e => e.Zeitpunkt).FirstAsync();
                var empfaenger = s.ServiceProvider.GetServices<Kern.IEreignisempfaenger>().OfType<MensaEmpfaenger>().Single();
                await empfaenger.VerarbeitenAsync(ereignis, CancellationToken.None);
                var k = await s.ServiceProvider.GetRequiredService<MensaDienst>().KindAsync(mia);
                var e = k.ShouldNotBeNull().Essen.Single(x => x.EssenId == essenUebermorgen);
                e.Abbestellt.ShouldBeTrue();
                e.Abbestellgrund.ShouldBe("Krankmeldung");
                k.Guthaben.ShouldBe(20m - 3.80m, "Gutschrift für das abbestellte Essen");
            }
        }
        finally
        {
            umgebung.Zeit.AdjustTime(Testumgebung.Startzeit);
        }
    }
}
