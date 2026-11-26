using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Aufsicht;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Application.Traeger;
using SchulPerfekt.Domain.Aufsicht;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Schulträger (FA-1802, FA-1803, UC-1803) und Schulaufsicht (FA-1901, FA-1902): nur Zahlen bzw. Gebäudedaten, Meldungen mit Eingangsbestätigung.</summary>
[Collection("Organisation")]
public sealed class TraegerTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Traeger_sieht_Zahlen_und_Maengel_ohne_Namen_und_setzt_den_Auftrag()
    {
        Guid mangel;
        await using (var s = umgebung.Als("hausmeister"))
        {
            var raum = (await s.ServiceProvider.GetRequiredService<RaumDienst>().BelegungAsync(new DateOnly(2026, 11, 23)))[0].RaumId;
            mangel = await s.ServiceProvider.GetRequiredService<GebaeudeDienst>().MeldenAsync(raum, null, "Dach undicht", "Wasser tropft bei Regen", Dringlichkeit.Hoch, null);
        }

        await using (var s = umgebung.Als("traeger"))
        {
            var t = s.ServiceProvider.GetRequiredService<TraegerDienst>();
            var schule = (await t.SchulenAsync()).ShouldHaveSingleItem();
            var k = (await t.KennzahlenAsync()).ShouldHaveSingleItem();
            k.Schueler.ShouldBeGreaterThan(300, "vierzügige Grundschule");
            k.Klassen.ShouldBe(16);
            k.Jahrgaenge.Select(j => j.Jahrgang).ShouldBe([1, 2, 3, 4]);
            var m = (await t.MaengelAsync()).Single(x => x.MangelId == mangel);
            m.Schule.ShouldBe(schule.Name);
            await t.MangelStatusAsync(schule.Id, mangel, Mangelstatus.InArbeit, "Dachdecker beauftragt");
            var p = await t.PrognoseAsync(schule.Id, 3);
            p.Count.ShouldBe(3);
            p[0].Jahrgaenge.Single(j => j.Jahrgang == 2).Kinder.ShouldBe(k.Jahrgaenge.Single(j => j.Jahrgang == 1).Gesamt, "Jahrgang 1 rückt auf");
            p.ShouldAllBe(x => x.Zuege >= 1);
            // das Verzeichnis der Kinder bleibt verschlossen
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<Personen.Personenakte>().MitgliederAsync(umgebung.Demo.Klassen["2b"]))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("hausmeister"))
        {
            (await s.ServiceProvider.GetRequiredService<GebaeudeDienst>().MaengelAsync()).Single(x => x.Id == mangel).Status.ShouldBe(Mangelstatus.InArbeit);
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<TraegerDienst>().KennzahlenAsync())).Grundcode.ShouldBe("KEIN_RECHT");
        }
    }

    [Fact]
    public async Task Schule_meldet_versiegelt_Aufsicht_bestaetigt_den_Eingang_und_sieht_Kennzahlen()
    {
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<AufsichtDienst>().MeldenAsync(Meldungsart.Sonstiges, "x", "y")))
                .Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var folge = await s.ServiceProvider.GetRequiredService<AufsichtDienst>().MeldenAsync(Meldungsart.BesonderesVorkommnis, "Wasserschaden Turnhalle",
                "Die Turnhalle ist bis auf Weiteres gesperrt; Sportunterricht findet im Klassenraum statt.");
            folge.Hauptschritt!.Adresse.ShouldStartWith("pruefen/");
        }

        Meldungszeile meldung;
        await using (var s = umgebung.Als("aufsicht"))
        {
            var a = s.ServiceProvider.GetRequiredService<AufsichtDienst>();
            meldung = (await a.EingangAsync()).First(m => m.Betreff == "Wasserschaden Turnhalle");
            meldung.EingangBestaetigtUm.ShouldBeNull();
            await a.BestaetigenAsync(meldung.SchuleId, meldung.Id, "Bitte Termin der Begehung mitteilen.");
            var k = (await a.KennzahlenAsync(2)).ShouldHaveSingleItem();
            k.Schueler.ShouldBeGreaterThan(300);
            k.Ausfall.ShouldNotBeEmpty();
            (await Should.ThrowAsync<FachlicherFehler>(() => a.MeldenAsync(Meldungsart.Sonstiges, "x", "y"))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var eigene = (await s.ServiceProvider.GetRequiredService<AufsichtDienst>().EigeneAsync()).Single(m => m.Id == meldung.Id);
            eigene.EingangBestaetigtUm.ShouldNotBeNull();
            eigene.Rueckfrage.ShouldBe("Bitte Termin der Begehung mitteilen.");
            eigene.RueckfrageOffen.ShouldBeTrue();
            (await s.ServiceProvider.GetRequiredService<Aufgaben.AufgabenDienst>().MeineAsync()).ShouldContain(x => x.Aufgabe.Titel.Contains("Rückfrage der Schulaufsicht"));
            var d = s.ServiceProvider.GetRequiredService<AufsichtDienst>();
            await d.RueckfrageBeantwortenAsync(meldung.Id, "Begehung am Donnerstag, 10 Uhr, mit dem Schulträger.");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.RueckfrageBeantwortenAsync(meldung.Id, "nochmal"))).Grundcode.ShouldBe("KEINE_RUECKFRAGE");
            (await s.ServiceProvider.GetRequiredService<Aufgaben.AufgabenDienst>().MeineAsync()).ShouldNotContain(x => x.Aufgabe.Titel.Contains("Rückfrage der Schulaufsicht"));
            var heute = Schulzeit.Heute(umgebung.Zeit);
            var befunde = await Should.ThrowAsync<FachlicherFehler>(() => d.StatistikMeldenAsync(heute));
            befunde.Grundcode.ShouldBe("PLAUSIBILITAET", "die Demodaten haben Befunde (z. B. Masernschutz)");
            (await d.StatistikMeldenAsync(heute, true)).Hauptschritt!.Adresse.ShouldStartWith("pruefen/");
        }

        await using (var s = umgebung.Als("aufsicht"))
        {
            var e = await s.ServiceProvider.GetRequiredService<AufsichtDienst>().EingangAsync();
            e.Single(m => m.Id == meldung.Id).AntwortPruefcode.ShouldNotBeNull();
            e.ShouldContain(m => m.Art == Meldungsart.AmtlicheStatistik);
        }
    }
}
