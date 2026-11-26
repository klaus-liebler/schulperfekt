using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Personal;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personal;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Phase 3, Modul 13: Deputat mit Anrechnungen, Mehrarbeit aus dem Tagesplan, Fortbildung mit Vertretungswirkung, Nachweise mit Fristen.</summary>
[Collection("Organisation")]
public sealed class PersonalTests(OrganisationUmgebung umgebung)
{
    private static readonly DateOnly Montag = new(2026, 11, 23);

    [Fact]
    public async Task Deputat_Soll_Ist_mit_Anrechnung_und_Fortbildung_wirkt_auf_die_Vertretung()
    {
        Guid lorenz;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            lorenz = s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Kern.Ausfuehrung>().Person;
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<PersonalDienst>().DeputateAsync(Montag))).Grundcode.ShouldBe("KEIN_RECHT");
            var antrag = await s.ServiceProvider.GetRequiredService<PersonalDienst>().FortbildungBeantragenAsync("Lesen durch Schreiben", "ZfsL (Beispiel)", Montag.AddDays(10),
                Montag.AddDays(10), null);
            (await s.ServiceProvider.GetRequiredService<PersonalDienst>().FortbildungenAsync(nurEigene: true)).ShouldContain(f => f.Id == antrag && f.Genehmigt == null);
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var p = s.ServiceProvider.GetRequiredService<PersonalDienst>();
            await p.AnrechnungAsync(lorenz, "Altersermäßigung ⚑", 1m);
            var z = (await p.DeputateAsync(Montag)).Single(x => x.PersonId == lorenz);
            z.Anrechnungen.ShouldBe(1m);
            z.Soll.ShouldBe(z.Deputat - 1m);
            z.Ist.ShouldBeGreaterThan(0m, "Wochenstunden aus der Unterrichtsverteilung");

            var antrag = (await p.FortbildungenAsync(nurEigene: false)).First(f => f.Titel == "Lesen durch Schreiben");
            (await Should.ThrowAsync<FachlicherFehler>(() => p.FortbildungEntscheidenAsync(antrag.Id, false, null))).Grundcode.ShouldBe("GRUND_FEHLT");
            (await p.FortbildungEntscheidenAsync(antrag.Id, true, null)).Meldung.ShouldContain("Vertretungsplanung");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Abwesenheit>().Where(a => a.PersonId == lorenz).Join(db.Gueltig<Abwesenheitszeitraum>(Montag.AddDays(10)), a => a.Id, x => x.AbwesenheitId, (a, x) => x.Art)
                .ToListAsync()).ShouldContain(Abwesenheitsart.Fortbildung);
        }
    }

    [Fact]
    public async Task Mehrarbeit_aus_Vertretungen_und_Nachweise_mit_Erinnerung()
    {
        await using var s = umgebung.Als("schulleitung");
        var p = s.ServiceProvider.GetRequiredService<PersonalDienst>();
        var mehrarbeit = await p.MehrarbeitAsync(2026, 11);
        mehrarbeit.ShouldAllBe(z => z.Saldo == z.Vertretungen - z.Minderstunden);
        (await p.MehrarbeitsmeldungAsync(2026, 11)).ShouldStartWith("Monat;Kürzel;Name");

        var person = s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Kern.Ausfuehrung>().Person;
        (await p.NachweiseAsync()).ShouldContain(z => z.PersonId == person && z.Art == Nachweisart.Infektionsschutz && z.Faellig);
        await p.NachweisAsync(person, Nachweisart.Infektionsschutz, Montag.AddDays(-30), null);
        var z = (await p.NachweiseAsync()).Single(x => x.PersonId == person && x.Art == Nachweisart.Infektionsschutz);
        z.GueltigBis.ShouldBe(Montag.AddDays(-30).AddMonths(24));
        z.Faellig.ShouldBeFalse();
        (await p.NachweiseErinnernAsync(umgebung.Demo.SchuleId)).ShouldBeGreaterThan(20, "Führungszeugnis und Datenschutz fehlen in den Demodaten");
        await s.ServiceProvider.GetRequiredService<Datenbank>().SaveChangesAsync();
        (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Aufgabe>().AnyAsync(a => a.Regel == "NachweisFuehrungszeugnis" && a.KorbPersonId == person)).ShouldBeTrue();
    }
}
