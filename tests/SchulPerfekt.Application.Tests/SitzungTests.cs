using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Mitwirkung;
using SchulPerfekt.Application.Termine;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Termine;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Modul 9: Schulterminkalender mit Konflikten und Zielgruppen (FA-901), Konferenzen mit Einladung, Beschlussfähigkeit und Beschlussverfolgung (FA-902).</summary>
[Collection("Organisation")]
public sealed class SitzungTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Termin_nennt_Konflikte_und_ist_nur_fuer_die_Zielgruppe_sichtbar()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        var samstag = heute.AddDays(((int)DayOfWeek.Saturday - (int)heute.DayOfWeek + 7) % 7);
        Guid kollegium, klasse;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<SchulterminDienst>();
            (kollegium, _) = await d.AnlegenAsync(new Terminangaben("Pädagogischer Tag", samstag.AddDays(5), null, null, null, "Aula", Terminzielgruppe.Kollegium, null, false));
            var (k, konflikte) = await d.AnlegenAsync(new Terminangaben("Elternabend 2a", samstag.AddDays(5), null, new TimeOnly(19, 0), new TimeOnly(20, 30), "Raum 2a",
                Terminzielgruppe.Lerngruppe, umgebung.Demo.Klassen["2a"], false));
            klasse = k;
            (await d.KonflikteAsync(new Terminangaben("Sportfest", samstag, null, null, null, null, Terminzielgruppe.Alle, null, false))).ShouldBeEmpty("Wochenende zählt nicht");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AnlegenAsync(new Terminangaben("x", heute, null, null, null, null, Terminzielgruppe.Lerngruppe, null, false))))
                .Grundcode.ShouldBe("ANGABE_UNGUELTIG");
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var k = await s.ServiceProvider.GetRequiredService<SchulterminDienst>().KalenderAsync(heute, heute.AddDays(20));
            k.ShouldNotContain(e => e.Id == kollegium, "Kollegiumstermine nicht für Eltern");
            k.ShouldNotContain(e => e.Id == klasse, "Mia ist in der 2b");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await s.ServiceProvider.GetRequiredService<SchulterminDienst>().KalenderAsync(heute, heute.AddDays(20))).ShouldContain(e => e.Id == kollegium);
        }
    }

    [Fact]
    public async Task Konferenz_mit_Einladung_Anwesenheit_und_Beschluss_als_Aufgabe()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        Guid id;
        Guid bra;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<SitzungDienst>();
            id = await d.AnlegenAsync(Sitzungsart.Lehrerkonferenz, "Lehrerkonferenz Test", Schulzeit.AlsUtc(heute.AddDays(3), new TimeOnly(15, 0)), "Lehrerzimmer",
                ["Begrüßung", "Medienkonzept", "Verschiedenes"]);
            (await d.EinladenAsync(id)).ShouldNotBeNull("Frist von 7 Tagen unterschritten");
            var a = (await d.ListeAsync()).Single(x => x.Id == id);
            a.Teilnehmende.Count.ShouldBeGreaterThan(5);
            a.Beschlussfaehig.ShouldBeFalse();
            foreach (var t in a.Teilnehmende)
            {
                await d.AnwesenheitAsync(id, t.PersonId, Sitzungsanwesenheit.Anwesend);
            }

            bra = a.Teilnehmende.First(t => t.Name.Contains("Brandt", StringComparison.Ordinal)).PersonId;
            (await Should.ThrowAsync<FachlicherFehler>(() => d.BeschlussAsync(id, 2, "zu viele", 100, 0, 0, null, null))).Grundcode.ShouldBe("ANGABE_UNGUELTIG");
            await d.BeschlussAsync(id, 2, "Das Medienkonzept wird angenommen.", 8, 1, 1, bra, heute.AddDays(30));
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AbschliessenAsync(id))).Grundcode.ShouldBe("ANGABE_FEHLT");
            await d.ProtokollAsync(id, "TOP 1 Begrüßung …");
            await d.AbschliessenAsync(id);
            (await d.ListeAsync()).Single(x => x.Id == id).Beschluesse.Single().Punkt.ShouldBe(2);
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            (await s.ServiceProvider.GetRequiredService<AufgabenDienst>().MeineAsync()).ShouldContain(a => a.Aufgabe.Titel.Contains("Medienkonzept", StringComparison.Ordinal));
            var b = (await s.ServiceProvider.GetRequiredService<SitzungDienst>().ListeAsync()).Single(x => x.Id == id).Beschluesse.Single();
            await s.ServiceProvider.GetRequiredService<SitzungDienst>().UmgesetztAsync(b.Id);
            (await s.ServiceProvider.GetRequiredService<AufgabenDienst>().MeineAsync()).ShouldNotContain(a => a.Aufgabe.Titel.Contains("Medienkonzept", StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Jahresuebersicht_der_Wahlen_nur_fuer_die_Schulleitung()
    {
        await using (var s = umgebung.Als("schulleitung"))
        {
            var u = await s.ServiceProvider.GetRequiredService<MitwirkungDienst>().JahresuebersichtAsync();
            u.Count.ShouldBe(umgebung.Demo.Klassen.Count * 2, "je Klasse Vorsitz und Stellvertretung");
            u.Select(x => x.WaehlenBis).Distinct().ShouldHaveSingleItem();
        }

        await using (var s = umgebung.Als("lehrkraft-han"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<MitwirkungDienst>().JahresuebersichtAsync())).Grundcode.ShouldBe("KEIN_RECHT");
        }
    }
}
