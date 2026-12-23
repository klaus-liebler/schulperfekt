using System.Security.Claims;

using Microsoft.Extensions.DependencyInjection;

using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Web;
using SchulPerfekt.Web.Components;
using SchulPerfekt.Web.Components.Layout;

using CorePerfect.Oberflaeche;
using CorePerfect.Oberflaeche.Befehle;
using CorePerfect.Oberflaeche.Suche;

namespace SchulPerfekt.Web.Tests;

/// <summary>Befehlssuche und Tastaturbefehle (coreperfect): Gruppe „Befehle“ der Alles-Suche, Alt-Kürzel, Freigabe wie im Menü.</summary>
public sealed class BefehleTests
{
    private static readonly Befehlsregister Register = Befehlsregister.Erstellen(SchulPerfektBefehle.Registrieren);

    private static readonly ClaimsPrincipal Angemeldet = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Test")], "Test"));

    private static BefehlsSuche Suche(params Rolle[] rollen)
        => new ServiceCollection().AddAuthorizationCore().AddLogging()
            .AddBefehle(b => SchulPerfektBefehle.Registrieren(b, _ => ValueTask.FromResult<IReadOnlySet<Rolle>>(rollen.ToHashSet())))
            .BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<BefehlsSuche>();

    private static async Task<IReadOnlyList<string?>> Ziele(string eingabe, params Rolle[] rollen)
        => (await Suche(rollen).SuchenAsync(eingabe, Angemeldet, 5)).Select(t => t.Befehl.Ziel).ToList();

    [Fact]
    public void Jede_Seite_hat_einen_Befehl_oder_ist_ausgenommen()
    {
        Routenabdeckung.Fehlende(Register, typeof(App).Assembly, CorePerfect.Sicherheit.AnmeldeOberflaeche.Seiten).ShouldBeEmpty();
        Routenabdeckung.VerwaisteAusnahmen(Register, typeof(App).Assembly, CorePerfect.Sicherheit.AnmeldeOberflaeche.Seiten).ShouldBeEmpty();
    }

    [Fact]
    public void Jede_Ansicht_hat_eine_feste_Nummer()
    {
        Routenabdeckung.OhneNummer(Register, typeof(App).Assembly, CorePerfect.Sicherheit.AnmeldeOberflaeche.Seiten).ShouldBeEmpty();
        Register.Befehle.Where(b => b.Ziel is not null).ShouldAllBe(b => b.Nummer != null);
        Hauptmenue.Punkte(_ => true, testanmeldung: true).ShouldAllBe(p => p.Nummer != null);
    }

    [Fact]
    public void Nummern_1_bis_10_wie_bisher_die_ersten_zehn_Menuepunkte_in_Menue_Reihenfolge()
    {
        Enumerable.Range(1, 10).Select(n => Register.MitNummer(n)!.Titel).ShouldBe([
            "Was als Nächstes?", "Aufgaben", "Tagesplan", "Vertretung", "Klassenbuch", "Bildschirme", "Krankmeldungen", "Ganztag",
            "Schulbegleitung", "Noten und Kompetenzen"]);
        Register.Tooltip("ganztag").ShouldBe("Ganztag öffnen (Alt+8)");
        Register.Tooltip("termine").ShouldBe("Termine öffnen (Alt+90: Alt halten, 9 und 0 tippen)");
        Register.MitNummer(123)!.Ziel.ShouldBe("verwaltung/zugaenge");
        Register.Suchfeld!.Kuerzel.Select(k => k.ToString()).ShouldBe(["Strg+K", "/"]);
    }

    [Fact]
    public void Menue_Reihenfolge_gruppiert_wie_das_Layout()
    {
        var punkte = Hauptmenue.Punkte(_ => true, testanmeldung: false);

        Hauptmenue.InMenueReihenfolge(punkte).Select(p => p.Gruppe).Distinct().First().ShouldBe("Heute");
        Hauptmenue.InMenueReihenfolge(punkte).Count.ShouldBe(punkte.Count);
    }

    [Fact]
    public async Task Freigabe_wie_im_Menue()
    {
        (await Ziele("zeugnisse", Rolle.Sekretariat)).ShouldNotContain("zeugnisse");
        (await Ziele("zeugnisse", Rolle.Lehrkraft)).First().ShouldBe("zeugnisse");
        (await Ziele("schluessel", Rolle.Lehrkraft)).ShouldNotContain("schluessel");
        (await Ziele("schluessel", Rolle.Haustechnik)).First().ShouldBe("schluessel");
        (await Ziele("neuaufnahme", Rolle.Sekretariat)).First().ShouldBe("personen/neu");
        (await Ziele("postfach", Rolle.Schulleitung)).ShouldBeEmpty();   // nur mit Testanmeldung
        (await Ziele("geogebra", Rolle.Schueler)).ShouldBeEmpty();
        (await Ziele("geogebra", Rolle.Lehrkraft)).First().ShouldBe("werkzeuge");
    }

    [Theory]
    [InlineData("maengel", "maengel")]
    [InlineData("Mängel", "maengel")]
    [InlineData("klasenbuch", "klassenbuch")]
    [InlineData("wartung", "pruefungen")]
    public async Task Unscharf_ohne_Umlaute_und_Tippfehler(string eingabe, string ziel)
        => (await Ziele(eingabe, Rolle.Schulleitung, Rolle.Lehrkraft)).First().ShouldBe(ziel);

    [Fact]
    public async Task Ohne_Anmeldung_nichts()
        => (await Suche(Rolle.Schulleitung).ErlaubteAsync(new ClaimsPrincipal(new ClaimsIdentity()))).ShouldBeEmpty();
}
