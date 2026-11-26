using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personal;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personal;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 28: Gefährdungsbeurteilung mit Maßnahme als Aufgabe, Unterweisung mit Fehlenden, Ausbildung mit Besuchen.</summary>
[Collection("Organisation")]
public sealed class ArbeitsschutzTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Beurteilung_Massnahme_Unterweisung_und_Ausbildung()
    {
        await using var s = umgebung.Als("schulleitung");
        var d = s.ServiceProvider.GetRequiredService<ArbeitsschutzDienst>();
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        var heute = s.ServiceProvider.GetRequiredService<Ausfuehrung>().Heute;

        await d.BeurteilungAsync("Werkraum", "Absaugung schwach", 24, [("Absaugung warten lassen", heute.AddDays(14))]);
        var b = (await d.BeurteilungenAsync()).Single(x => x.Gegenstand == "Werkraum");
        b.NaechsteBis.ShouldBe(heute.AddMonths(24));
        var m = b.Massnahmen.Single();
        (await db.Q<Aufgabe>().AnyAsync(a => a.Regel == "Arbeitsschutzmassnahme" && a.BezugId == m.Id)).ShouldBeTrue("Aufgabe für die Haustechnik");
        await d.MassnahmeErledigtAsync(m.Id);
        (await d.BeurteilungenAsync()).Single(x => x.Gegenstand == "Werkraum").Massnahmen.Single().Erledigt.ShouldBe(heute);

        var lorenz = (await d.BeschaeftigteSuchenAsync("lorenz")).Single();
        await d.UnterweisungAsync("Brandschutz", heute, 12, [lorenz.Id]);
        var u = (await d.UnterweisungenAsync()).Single(x => x.Thema == "Brandschutz");
        u.Teilnehmende.ShouldBe(1);
        u.Fehlende.ShouldNotContain(lorenz.Anzeigename);
        u.Fehlende.Count.ShouldBeGreaterThan(5);

        var neumann = (await d.BeschaeftigteSuchenAsync("neumann")).Single();
        var a = await d.AusbildungAsync(neumann.Id, Ausbildungsart.Vorbereitungsdienst, lorenz.Id, "ZfsL Lindenbrück", heute.AddMonths(-2), heute.AddMonths(16));
        await d.BesuchAsync(a, heute.AddDays(7), 3, "Mathematik 2b", "Fachleiterin");
        (await Should.ThrowAsync<FachlicherFehler>(() => d.BesuchAsync(a, heute.AddYears(3), 1, "Sport", null))).Grundcode.ShouldBe("AUSSERHALB");
        (await d.AusbildungenAsync()).Single(x => x.Id == a).Besuche.Count.ShouldBe(1);

        // die Ausbildungslehrkraft sieht „ihre“ Ausbildung, auch ohne Rolle Ausbildungsbeauftragte
        await using var l = umgebung.Als("lehrkraft-lor");
        (await l.ServiceProvider.GetRequiredService<ArbeitsschutzDienst>().AusbildungenAsync()).ShouldContain(x => x.Id == a);
        await Should.ThrowAsync<FachlicherFehler>(() => l.ServiceProvider.GetRequiredService<ArbeitsschutzDienst>().BeurteilungAsync("x", null, 12, []));
    }
}
