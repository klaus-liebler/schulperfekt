using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Wohlbefinden;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Wohlbefinden;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Wohlbefinden (Modul 24): anonyme Stimmungsabfrage mit Mindestgröße k = 5 (FA-2403) und Kummerkasten nur für das Beratungsteam (FA-2401).</summary>
[Collection("Organisation")]
public sealed class WohlbefindenTests(OrganisationUmgebung umgebung)
{
    private AsyncServiceScope AlsKind(Guid kind)
    {
        var s = umgebung.Dienste.CreateAsyncScope();
        var a = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
        (a.PersonId, a.SchuleId, a.Kanal) = (kind, umgebung.Demo.SchuleId, Kanal.Elternportal);
        return s;
    }

    [Fact]
    public async Task Stimmung_ist_anonym_einmalig_und_erst_ab_fuenf_Antworten_auswertbar()
    {
        var klasse = umgebung.Demo.Klassen["3c"];
        var heute = Schulzeit.Heute(umgebung.Zeit);
        IReadOnlyList<Guid> kinder;
        Guid abfrage;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<WohlbefindenDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AbfrageStartenAsync(umgebung.Demo.Klassen["1a"], "Wie geht es dir?"))).Grundcode.ShouldBe("JAHRGANG");
            abfrage = await d.AbfrageStartenAsync(klasse, "Wie geht es dir?");
            kinder = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse, heute);
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().AbfrageStartenAsync(klasse, "x")))
                .Grundcode.ShouldBe("KEIN_RECHT", "nur die eigene Klasse");
        }

        for (var i = 0; i < 4; i++)
        {
            await using var s = AlsKind(kinder[i]);
            await s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().AntwortenAsync(abfrage, i == 0 ? Stimmung.Schlecht : Stimmung.Gut);
        }

        await using (var s = AlsKind(kinder[0]))
        {
            var d = s.ServiceProvider.GetRequiredService<WohlbefindenDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AntwortenAsync(abfrage, Stimmung.Gut))).Grundcode.ShouldBe("SCHON_GEANTWORTET");
            (await d.OffenAsync()).Single(a => a.Id == abfrage).Beantwortet.ShouldBeTrue();
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var e = (await s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().ErgebnisseAsync()).Single(x => x.Id == abfrage);
            e.Antworten.ShouldBe(4);
            e.Auswertbar.ShouldBeFalse("unter k = 5 keine Anteile");
        }

        await using (var s = AlsKind(kinder[4]))
        {
            await s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().AntwortenAsync(abfrage, Stimmung.Mittel);
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var e = (await s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().ErgebnisseAsync()).Single(x => x.Id == abfrage);
            (e.Gut, e.Mittel, e.Schlecht).ShouldBe((3, 1, 1));
            (await s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().SchuleAsync()).ShouldNotBeNull().ProzentGut.ShouldNotBeNull();
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Stimmungsantwort>().CountAsync(x => x.StimmungsabfrageId == abfrage)).ShouldBe(5);
        }
    }

    [Fact]
    public async Task Kummerkasten_lesen_nur_das_Beratungsteam_und_das_Kind_liest_die_Antwort_mit_dem_Fallcode()
    {
        var kind = umgebung.Demo.Personen["lena"];
        string code;
        await using (var s = AlsKind(kind))
        {
            code = await s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().MeldenAsync(Kummerart.StreitMobbing, "In der Pause lässt mich niemand mitspielen.");
            code.Length.ShouldBe(9);
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<WohlbefindenDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.KummerkastenAsync())).Grundcode.ShouldBe("KEIN_RECHT", "auch die Schulleitung liest nicht mit");
            (await d.SchuleAsync()).ShouldNotBeNull().NeueMeldungen.ShouldBeGreaterThan(0);
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Kummermeldung>().AnyAsync(m => m.FallcodePruefwert == code)).ShouldBeFalse("nur der Prüfwert des Codes ist gespeichert");
        }

        await using (var s = umgebung.Als("lehrkraft-som"))
        {
            var d = s.ServiceProvider.GetRequiredService<WohlbefindenDienst>();
            var m = (await d.KummerkastenAsync()).First(x => x.Text.Contains("mitspielen", StringComparison.Ordinal));
            await d.BeantwortenAsync(m.Id, "Komm morgen in der großen Pause zu mir in Raum 12.");
        }

        await using (var s = AlsKind(kind))
        {
            var (gefunden, antwort, _) = await s.ServiceProvider.GetRequiredService<WohlbefindenDienst>().AntwortAsync(code.ToLowerInvariant());
            gefunden.ShouldBeTrue();
            antwort.ShouldNotBeNull().ShouldContain("Raum 12");
        }
    }
}
