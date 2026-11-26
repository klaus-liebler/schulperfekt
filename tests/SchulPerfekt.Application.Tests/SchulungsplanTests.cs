using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Bedienhilfen;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Querschnitt;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Schulungsverwaltung (FA-3215): Zuweisung durch die Schulleitung, Anzeige in „Was als Nächstes?“, Fortschritt nur als Anzahl ab k.</summary>
[Collection("Organisation")]
public sealed class SchulungsplanTests(OrganisationUmgebung umgebung)
{
    private sealed class Katalog : ITourverzeichnis
    {
        public IReadOnlyList<Tourangabe> Alle() =>
        [
            new("test-lehrkraft", "Testtour Lehrkraft", ["Lehrkraft"], 3, "klassenbuch"),
            new("test-haus", "Testtour Haustechnik", ["Haustechnik"], 2, "maengel"),
        ];
    }

    private static SchulungsplanDienst Dienst(IServiceProvider sp) => new(sp.GetRequiredService<Datenbank>(), sp.GetRequiredService<Ausfuehrung>(),
        sp.GetRequiredService<Rechtepruefer>(), sp.GetRequiredService<Schulregeln>(), new Katalog());

    [Fact]
    public async Task Zuweisung_erscheint_bei_der_Zielgruppe_und_der_Fortschritt_nur_als_Anzahl()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => Dienst(s.ServiceProvider).ZuweisenAsync("test-lehrkraft", heute.AddDays(7)))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = Dienst(s.ServiceProvider);
            await d.ZuweisenAsync("test-lehrkraft", heute.AddDays(7));
            await d.ZuweisenAsync("test-haus", heute.AddDays(7));
            (await Should.ThrowAsync<FachlicherFehler>(() => d.ZuweisenAsync("test-lehrkraft", heute.AddDays(9)))).Grundcode.ShouldBe("DOPPELT");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = Dienst(s.ServiceProvider);
            (await d.MeineAsync()).Select(x => x.Tour.Id).ShouldBe(["test-lehrkraft"]);
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            db.Add(new Lernstand { PersonId = s.ServiceProvider.GetRequiredService<Ausfuehrung>().Person, TourId = "test-lehrkraft", Status = Tourstatus.Abgeschlossen,
                Zeitpunkt = umgebung.Zeit.GetUtcNow() });
            await db.SaveChangesAsync();
            (await d.MeineAsync()).ShouldBeEmpty("abgeschlossen");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var u = await Dienst(s.ServiceProvider).UebersichtAsync();
            var lehr = u.Single(x => x.TourId == "test-lehrkraft");
            lehr.Personen.ShouldBeGreaterThanOrEqualTo(5);
            lehr.Abgeschlossen.ShouldBe(1);
            u.Single(x => x.TourId == "test-haus").Abgeschlossen.ShouldBeNull("Gruppe unter k: keine Anzahl");
            foreach (var z in u)
            {
                await Dienst(s.ServiceProvider).AufhebenAsync(z.Id);
            }
        }
    }
}
