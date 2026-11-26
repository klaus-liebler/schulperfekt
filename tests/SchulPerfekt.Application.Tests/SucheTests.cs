using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Bedienhilfen;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Alles-Suche streng nach Leserecht (FA-3231), fehlertolerante Zuordnung (FA-3227), Schlüssel an Beschäftigte.</summary>
[Collection("Demoschule")]
public sealed class SucheTests(Testumgebung umgebung)
{
    private static Allessuche Suche(IServiceProvider sp) => ActivatorUtilities.CreateInstance<Allessuche>(sp);

    [Fact]
    public async Task Personensuche_findet_trotz_Tippfehlern_und_Umlauten()
    {
        await using var s = umgebung.Als("sekretariat");
        var akte = s.ServiceProvider.GetRequiredService<Personenakte>();
        (await akte.SuchenAsync("anette brener")).ShouldContain(p => p.Anzeigename.Contains("Brenner"));
        (await akte.SuchenAsync("lornz")).ShouldContain(p => p.Nachname == "Lorenz");
    }

    [Fact]
    public async Task Alles_Suche_zeigt_dem_Sekretariat_Kinder_und_Klassen()
    {
        await using var s = umgebung.Als("sekretariat");
        var e = await Suche(s.ServiceProvider).SuchenAsync("2b");
        e.Treffer.ShouldContain(t => t.Gruppe == Allessuche.Klassen && t.Titel == "Klasse 2b");
        var kind = await KindDerKlasseAsync(s.ServiceProvider, "2b");
        (await Suche(s.ServiceProvider).SuchenAsync(kind.Nachname)).Treffer.ShouldContain(t => t.Ziel == $"personen/{kind.Id}");
    }

    [Fact]
    public async Task Alles_Suche_zeigt_nur_was_gelesen_werden_darf()
    {
        Personenkurz fremdesKind;
        await using (var s = umgebung.Als("sekretariat"))
        {
            // ein Kind aus einer Klasse, die Frau Lorenz (2b) nicht unterrichtet
            fremdesKind = await KindDerKlasseAsync(s.ServiceProvider, "4d");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var rechte = s.ServiceProvider.GetRequiredService<Rechtepruefer>();
            var a = s.ServiceProvider.GetRequiredService<Ausfuehrung>();
            var darf = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten,
                new Gegenstandsbereich(a.Schule, [fremdesKind.KlasseId!.Value], fremdesKind.Id))).Erlaubt;
            var treffer = (await Suche(s.ServiceProvider).SuchenAsync($"{fremdesKind.Vorname} {fremdesKind.Nachname}")).Treffer;
            // dieselbe Entscheidung wie beim Öffnen der Akte
            treffer.Any(t => t.Ziel == $"personen/{fremdesKind.Id}").ShouldBe(darf);
        }

        await using (var s = umgebung.Als("hausmeister"))
        {
            var e = await Suche(s.ServiceProvider).SuchenAsync(fremdesKind.Nachname);
            e.Treffer.ShouldNotContain(t => t.Gruppe == Allessuche.Personen, "Haustechnik liest keine Personendaten");
            e.Anzahl.ShouldNotContainKey(Allessuche.Personen, "auch nicht als Zahl");
            (await Suche(s.ServiceProvider).SuchenAsync("Turnhale")).Treffer.ShouldContain(t => t.Gruppe == Allessuche.Raeume);
        }

        await using (var s = umgebung.Als("mutter-mia"))
        {
            var e = await Suche(s.ServiceProvider).SuchenAsync(fremdesKind.Nachname);
            e.Treffer.ShouldNotContain(t => t.Ziel == $"personen/{fremdesKind.Id}", "Eltern sehen fremde Kinder nie");
        }
    }

    [Fact]
    public async Task Schluessel_gehen_an_Beschaeftigte_die_Haustechnik_findet_sie_fehlertolerant()
    {
        await using var s = umgebung.Als("hausmeister");
        var g = s.ServiceProvider.GetRequiredService<GebaeudeDienst>();
        var treffer = await g.EmpfaengerSuchenAsync("kathrin lornz");
        treffer.ShouldContain(p => p.Nachname == "Lorenz");
        treffer.ShouldAllBe(p => p.Klasse == null, "nur Beschäftigte, keine Kinder");
        // ohne Recht der Schlüsselverwaltung keine Suche
        await using var l = umgebung.Als("lehrkraft-lor");
        await Should.ThrowAsync<FachlicherFehler>(() => l.ServiceProvider.GetRequiredService<GebaeudeDienst>().EmpfaengerSuchenAsync("lorenz"));
    }

    private static async Task<Personenkurz> KindDerKlasseAsync(IServiceProvider sp, string klasse)
    {
        var akte = sp.GetRequiredService<Personenakte>();
        var k = (await akte.KlassenAsync()).Single(x => x.Name == klasse);
        return (await akte.MitgliederAsync(k.Id)).First();
    }
}
