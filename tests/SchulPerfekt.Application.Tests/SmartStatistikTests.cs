using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Statistik;
using SchulPerfekt.Fachregeln;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>SmartStatistics (FK-13): Katalog nach Rechten, Ausführung mit Unterdrückung, Probelauf gegen die Übungsschule, Differenzschutz, Speichern.</summary>
[Collection("Organisation")]
public sealed class SmartStatistikTests(OrganisationUmgebung umgebung)
{
    private static Statistikbeschreibung B(string kennzahl, DateOnly von, DateOnly bis, params string[] dims) =>
        new(kennzahl, dims, new Dictionary<string, IReadOnlyList<string>>(), von, bis);

    [Fact]
    public async Task Schulleitung_wertet_aus_Lehrkraft_sieht_nur_ihren_Katalog()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<SmartStatistikDienst>();
            (await d.KatalogAsync()).ShouldNotContain(k => k.Schluessel == "krankheitstage");
            var a = await d.AusfuehrenAsync(B("krankheitstage", heute.AddDays(-30), heute, "monat"));
            a.Gueltig.ShouldBeFalse();
            a.Fehler.Single().ShouldContain("Leserecht");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<SmartStatistikDienst>();
            var a = await d.AusfuehrenAsync(B("schueler", heute, heute, "jahrgang"));
            a.Gueltig.ShouldBeTrue();
            a.Ergebnis!.Zellen.Select(z => z.Schluessel[0]).ShouldBe(["1", "2", "3", "4"]);
            a.Ergebnis.Gesamt!.Value.ShouldBeGreaterThan(300);
            a.Mindestzellgroesse.ShouldBe(5);
            var meta = System.Text.Json.JsonSerializer.Serialize(a.Metadaten);
            meta.ShouldContain("\"zeilen\":4");
            meta.Contains(a.Ergebnis.Gesamt.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal).ShouldBeFalse("Agenten erfahren keine Werte");

            var klein = await d.AusfuehrenAsync(B("schueler", heute, heute, "klasse", "geschlecht"));
            klein.Ergebnis!.Unterdrueckt.ShouldBeGreaterThanOrEqualTo(0);
            SmartStatistikDienst.Csv(a).ShouldStartWith("Jahrgang;");

            var probe = await d.ProbelaufAsync(B("schueler", heute, heute, "jahrgang"));
            probe.Gueltig.ShouldBeTrue();
            probe.Ergebnis!.Gesamt!.Value.ShouldBeLessThan(a.Ergebnis.Gesamt.Value, "Übungsschule hat nur einen Zug");

            var id = await d.SpeichernAsync("Schülerzahl je Jahrgang", B("schueler", heute, heute, "jahrgang"), true, true);
            (await d.StatistikenAsync()).ShouldContain(x => x.Id == id && x.Kachel);
            (await d.AusfuehrenAsync(id)).Ergebnis!.Zellen.Count.ShouldBe(4);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.SpeichernAsync("x", B("geheim", heute, heute), false, false))).Grundcode.ShouldBe("BESCHREIBUNG_UNGUELTIG");
        }
    }

    [Fact]
    public async Task Wiederholte_Abfrage_die_sich_um_eine_Person_unterscheidet_wird_abgelehnt()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        var von = heute.AddDays(-20);
        var kinder = new List<Guid>();
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            kinder.AddRange(await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(umgebung.Demo.Klassen["3c"], heute));
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var k = s.ServiceProvider.GetRequiredService<KommunikationDienst>();
            foreach (var kind in kinder.Take(8))
            {
                await k.KrankmeldenAsync([kind], heute.AddDays(-3), heute.AddDays(-2), null, "Statistiktest");
            }
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            (await s.ServiceProvider.GetRequiredService<SmartStatistikDienst>().AusfuehrenAsync(B("fehltage", von, heute, "jahrgang"))).Gueltig.ShouldBeTrue();
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([kinder[9]], heute.AddDays(-3), heute.AddDays(-2), null, "eine Person mehr");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var a = await s.ServiceProvider.GetRequiredService<SmartStatistikDienst>().AusfuehrenAsync(B("fehltage", von, heute, "jahrgang"));
            a.Gueltig.ShouldBeFalse();
            a.Fehler.Single().ShouldContain("Differenzschutz");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Statistiklauf>().CountAsync(l => l.Abgelehnt && l.Grund!.Contains("Differenzschutz"))).ShouldBeGreaterThan(0, "Ablehnung steht im Protokoll");
        }
    }
}
