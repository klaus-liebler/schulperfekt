using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Wechselrhythmus im Wechselmodell und Notfallkontakte nach NFA-21 (hervorheben, nie filtern), auch mit absichtlich falschen Daten.</summary>
[Collection("Demoschule")]
public sealed class WechselmodellTests(Testumgebung umgebung)
{
    [Fact]
    public async Task Rhythmus_wochenweise_mit_Ausnahme_ergibt_den_zustaendigen_Haushalt()
    {
        var mia = umgebung.Demo.Personen["mia"];
        var mutter = umgebung.Demo.Personen["mutter-mia"];
        var vater = umgebung.Demo.Personen["vater-mia"];
        await using var s = umgebung.Als("schulleitung");
        var familie = s.ServiceProvider.GetRequiredService<Familienmodell>();

        (await familie.ZustaendigAsync(mia, new DateOnly(2026, 11, 23))).ShouldNotBeNull().Erwachsene.ShouldBe([mutter]); // Woche 1 (Montag)
        (await familie.ZustaendigAsync(mia, new DateOnly(2026, 11, 29))).ShouldNotBeNull().Erwachsene.ShouldBe([mutter]); // Sonntag davor
        (await familie.ZustaendigAsync(mia, new DateOnly(2026, 11, 30))).ShouldNotBeNull().Erwachsene.ShouldBe([vater]);  // Wechsel montags
        (await familie.ZustaendigAsync(mia, new DateOnly(2026, 12, 21))).ShouldNotBeNull().Erwachsene.ShouldBe([mutter]);
        var weihnachten = (await familie.ZustaendigAsync(mia, new DateOnly(2026, 12, 24))).ShouldNotBeNull();
        weihnachten.Erwachsene.ShouldBe([vater]);
        weihnachten.Grundlage.ShouldContain("Weihnachten");
    }

    [Fact]
    public async Task Notfall_zeigt_immer_alle_Kontakte_und_hebt_den_zustaendigen_nur_hervor()
    {
        await using var s = umgebung.Als("schulleitung");
        var akte = await s.ServiceProvider.GetRequiredService<Personenakte>().AkteAsync(umgebung.Demo.Personen["mia"]);
        akte.Wechselrhythmus.ShouldBe("wochenweise im Wechsel, Wechsel montags");
        akte.Notfall.Count.ShouldBeGreaterThanOrEqualTo(3); // Mutter, Vater, Oma (andere Tests ergänzen evtl. Sorgebeziehungen)
        akte.Notfall.Count(n => n.HeuteZustaendig).ShouldBe(1);
        akte.Notfall.Single(n => n.HeuteZustaendig).Name.ShouldContain("Julia");
        akte.Notfall.Where(n => n.Name.Contains("Julia") || n.Name.Contains("Stefan")).ShouldAllBe(n => n.Telefon.Count > 0);
        akte.Wohnen.Single(w => w.HeuteZustaendig).Hauptwohnung.ShouldBeTrue();
    }

    [Fact]
    public async Task Falsche_Daten_im_Wechselmodell_verbergen_keinen_Kontakt()
    {
        // absichtlich falsch: Rhythmus verweist auf einen Haushalt, in dem niemand lebt
        var noah = umgebung.Demo.Personen["noah"];
        await using (var s = umgebung.Als("sekretariat"))
        {
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var v = s.ServiceProvider.GetRequiredService<Vorgaenge>().Neu("Testdaten: fehlerhaftes Wechselmodell");
            var leer = new Haushalt { Bezeichnung = "falsch erfasst" };
            db.Add(leer);
            db.Add(Zeitachse.Erfassen(new Wechselrhythmus { KindId = noah, Bezugstag = new DateOnly(2026, 8, 3), Zyklustage = 14 }, new DateOnly(2026, 8, 1), null, v));
            db.Add(Zeitachse.Erfassen(new Wechselabschnitt { KindId = noah, Zyklustag = 0, HaushaltId = leer.Id }, new DateOnly(2026, 8, 1), null, v));
            await db.SaveChangesAsync();
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            (await s.ServiceProvider.GetRequiredService<Familienmodell>().ZustaendigAsync(noah, new DateOnly(2026, 11, 23))).ShouldBeNull();
            var akte = await s.ServiceProvider.GetRequiredService<Personenakte>().AkteAsync(noah);
            akte.Notfall.ShouldNotBeEmpty();
            akte.Notfall.ShouldAllBe(n => !n.HeuteZustaendig);
            akte.HeuteZustaendig.ShouldBeNull();

            // Vater mit Abholverbot: sichtbar mit Warnung, nicht ausgeblendet
            akte.Notfall.Count(n => n.Funktion == "sorgeberechtigt").ShouldBe(2);
            akte.Notfall.ShouldContain(n => n.Warnung != null && n.Warnung.Contains("Abholverbot"));
        }
    }
}
