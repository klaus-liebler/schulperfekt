using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Wuensche;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Planung;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Stundenplaner auf der Demoschule (FA-306, FA-316 bis FA-319): Varianten als Entwürfe, Prüfer, Freigabe, Erklärung bei Unlösbarkeit.</summary>
[Collection("Stundenplaner")]
public sealed class StundenplanerTests(StundenplanerUmgebung umgebung)
{
    private static readonly DateOnly Ab = new(2026, 11, 30);

    [Fact]
    public async Task Planer_rechnet_die_Demoschule_Entwurf_wird_freigegeben_Widerspruch_wird_erklaert()
    {
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<StundenplanerDienst>().PlanenAsync(Ab))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        Planvariante v;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var planer = s.ServiceProvider.GetRequiredService<StundenplanerDienst>();
            v = (await planer.PlanenAsync(Ab, 1, 30)).ShouldHaveSingleItem();
            v.Loesbar.ShouldBeTrue(string.Join("; ", v.Widerspruch));
            v.Klassen.ShouldAllBe(k => k.Luecken == 0, "Grundschule: keine Lücken");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var stand = await db.Q<Planstand>().SingleAsync(p => p.Id == v.PlanstandId);
            stand.Status.ShouldBe(Planstatus.Entwurf);
            stand.Herkunft.ShouldBe(Planherkunft.Planer);
            (await db.Q<Planungslauf>().SingleAsync(l => l.Id == v.LaufId)).PlanstandId.ShouldBe(stand.Id);
            var (lehrkraefte, _, befunde) = await planer.KennzahlenAsync(stand.Id);
            befunde.ShouldBeEmpty();
            lehrkraefte.Sum(l => l.Stunden).ShouldBeGreaterThan(0);

            var folge = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().FreigebenAsync(stand.Id, []);
            folge.Meldung.ShouldContain("gilt ab 30.11.2026");
        }

        // Klassenleitung der 2b soll an keinem Tag unterrichten dürfen (harte Regel der Schulleitung) – unlösbar, mit Erklärung
        await using (var s = umgebung.Als("schulleitung"))
        {
            var lor = umgebung.Demo.Personen["lehrkraft-lor"];
            var regel = await s.ServiceProvider.GetRequiredService<WunschDienst>().FormularAsync("FreierTag",
                new Dictionary<string, string> { ["person"] = lor.ToString(), ["tage"] = "Mo,Di,Mi,Do,Fr" }, Haerte.Hart, Gewichtsstufe.Hoch);
            await s.ServiceProvider.GetRequiredService<WunschDienst>().EntscheidenAsync(regel, Regelstatus.Angenommen, null, null);
            var u = (await s.ServiceProvider.GetRequiredService<StundenplanerDienst>().PlanenAsync(Ab, 2, 10)).ShouldHaveSingleItem("nach Unlösbarkeit keine weiteren Varianten");
            u.Loesbar.ShouldBeFalse();
            u.PlanstandId.ShouldBeNull();
            u.Widerspruch.ShouldContain(w => w.Contains("frei", StringComparison.OrdinalIgnoreCase));
            u.Lockerungen.ShouldNotBeEmpty();
            await s.ServiceProvider.GetRequiredService<WunschDienst>().EntscheidenAsync(regel, Regelstatus.Verworfen, null, "Test");
        }
    }

    [Fact]
    public async Task Sport_in_den_drei_Sporthallen_zu_Hallenzeiten_Hauptfaecher_taeglich_mit_Bericht()
    {
        var regeln = new List<Guid>();
        await using (var s = umgebung.Als("schulleitung"))
        {
            var w = s.ServiceProvider.GetRequiredService<WunschDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => w.FormularAsync("RaumMerkmal",
                new Dictionary<string, string> { ["fach"] = "SP", ["merkmal"] = "Schwimmbad" }, Haerte.Hart, Gewichtsstufe.Hoch))).Grundcode.ShouldBe("REGEL_UNGUELTIG");
            regeln.Add(await w.FormularAsync("RaumMerkmal", new Dictionary<string, string> { ["fach"] = "SP", ["merkmal"] = "Sporthalle" }, Haerte.Hart, Gewichtsstufe.Hoch));
            regeln.Add(await w.FormularAsync("Doppelstunde", new Dictionary<string, string> { ["fach"] = "SP", ["anzahl"] = "alle" }, Haerte.Hart, Gewichtsstufe.Hoch));
            regeln.Add(await w.FormularAsync("FachTaeglich", new Dictionary<string, string> { ["fach"] = "Hauptfächer" }, Haerte.Weich, Gewichtsstufe.Hoch));
            regeln.Add(await w.FormularAsync("NichtHintereinander", new Dictionary<string, string> { ["fach"] = "Hauptfächer" }, Haerte.Weich, Gewichtsstufe.Mittel));

            var planer = s.ServiceProvider.GetRequiredService<StundenplanerDienst>();
            var rahmen = await planer.RahmenAsync(Ab);
            rahmen.Faechergruppen["Hauptfächer"].ShouldBe(["D", "M"]);
            var nord = rahmen.Raeume.Single(r => r.Name == "Sporthalle Nord");
            nord.Zeiten.ShouldNotBeNull().ShouldStartWith("Mo; Di ab 10:00; Fr");
            rahmen.Raeume.Count(r => r.Merkmale.Contains("Sporthalle")).ShouldBe(3);

            var v = (await planer.PlanenAsync(Ab, 1, 30)).ShouldHaveSingleItem();
            v.Loesbar.ShouldBeTrue(string.Join("; ", v.Widerspruch));
            v.Regeln.Where(r => r.Hart).ShouldAllBe(r => r.Verletzungen == 0);
            v.Regeln.Count.ShouldBe(4);
            v.Raeume.Single(r => r.Name == "Sporthalle Nord").Nutzbar.ShouldBe(15, "Mo 6 + Di ab 10:00 (4.–6. Stunde) 3 + Fr 6");

            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var (_, _, befunde) = await planer.KennzahlenAsync(v.PlanstandId!.Value);
            befunde.ShouldBeEmpty();
            var hallen = rahmen.Raeume.Where(r => r.Merkmale.Contains("Sporthalle")).Select(r => r.Id).ToList();
            var sport = await db.Q<Planeintrag>().Where(e => e.PlanstandId == v.PlanstandId && e.RaumId != null && hallen.Contains(e.RaumId.Value)).ToListAsync();
            sport.Count.ShouldBe(48, "16 Klassen × 3 Stunden Sport, alle in einer Halle");
            sport.Where(e => e.RaumId == nord.Id).ShouldAllBe(e => nord.IstNutzbar(e.Wochentag, e.Stunde));

            foreach (var r in regeln)
            {
                await w.EntscheidenAsync(r, Regelstatus.Verworfen, null, "Test");
            }
        }
    }
}
