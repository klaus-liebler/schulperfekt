using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Finanzen;
using SchulPerfekt.Domain.Finanzen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Phase 3, Modul 16: Einsammlung mit Preisregeln und Vorschau, Zahlungen, Abschluss; Kassenbuch mit Vier-Augen-Prinzip; Auslagen.</summary>
[Collection("Organisation")]
public sealed class FinanzTests(OrganisationUmgebung umgebung)
{
    private static readonly DateOnly Montag = new(2026, 11, 23);

    [Fact]
    public async Task Einsammlung_Geschwister_und_Befreiung_Eltern_sehen_nur_ihr_Kind_Abschluss_ohne_Namen()
    {
        var klasse = umgebung.Demo.Klassen["2b"];
        var mia = umgebung.Demo.Personen["mia"];
        Guid id;
        Guid befreit;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var f = s.ServiceProvider.GetRequiredService<FinanzDienst>();
            var kinder = (await f.VorschauAsync(klasse, 12m, 50, [])).ToList();
            befreit = kinder.First(k => k.KindId != mia).KindId;
            var vorschau = await f.VorschauAsync(klasse, 12m, 50, [befreit]);
            vorschau.Single(p => p.KindId == befreit).Betrag.ShouldBe(0m);
            vorschau.Single(p => p.KindId == befreit).Begruendung.ShouldStartWith("befreit");
            vorschau.Where(p => !p.Befreit).ShouldAllBe(p => p.Betrag == 12m || p.Betrag == 6m);
            id = await f.AnlegenAsync(klasse, "Theaterbesuch", 12m, 50, Montag.AddDays(14), [befreit]);
            (await f.StartenAsync(id)).Meldung.ShouldContain("Schulsiegel");
            await f.ZahlungAsync(id, mia, 12m, Zahlungsart.Bar, "Q-001");
            (await Should.ThrowAsync<FachlicherFehler>(() => f.ZahlungAsync(id, mia, 5m, Zahlungsart.Bar, null))).Grundcode.ShouldBe("ANGABE_FEHLT");
            var stand = await f.StandAsync(id);
            stand.Posten.Single(p => p.KindId == mia).Status.ShouldBe("bezahlt");
            stand.Posten.Single(p => p.KindId == befreit).Status.ShouldBe("befreit");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var e = await db.Q<Einsammlung>().SingleAsync(x => x.Id == id);
            (await db.Q<Nachricht>().SingleAsync(n => n.Id == e.NachrichtId)).Inhalt.ShouldNotContain("6,00", Case.Sensitive, "keine Beträge anderer Familien im Brief");
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var eigene = await s.ServiceProvider.GetRequiredService<FinanzDienst>().EigeneAsync();
            eigene.ShouldAllBe(x => x.Posten.KindId == mia, "Eltern sehen nur das eigene Kind");
            eigene.Single(x => x.Zweck == "Theaterbesuch").Posten.Status.ShouldBe("bezahlt");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var f = s.ServiceProvider.GetRequiredService<FinanzDienst>();
            await f.ZahlungAsync(id, mia, 2m, Zahlungsart.Ueberweisung, null);
            (await Should.ThrowAsync<FachlicherFehler>(() => f.AbschliessenAsync(id, 200m))).Grundcode.ShouldBe("UEBERZAHLUNG");
            await f.ZahlungAsync(id, mia, 2m, Zahlungsart.Erstattung, null);
            var folge = await f.AbschliessenAsync(id, 10m);
            folge.Hauptschritt!.Adresse.ShouldStartWith("pruefen/");
            var dok = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Domain.Dokumente.Dokument>().SingleAsync(d => d.Titel == "Abrechnung Theaterbesuch");
            dok.Inhalt.ShouldNotContain("Mia", Case.Sensitive);
        }
    }

    [Fact]
    public async Task Kassenbuch_Ausgabe_ab_Grenze_braucht_zweite_Person_Auslage_mit_Dublettenpruefung()
    {
        Guid kasse, ausgabe;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var f = s.ServiceProvider.GetRequiredService<FinanzDienst>();
            kasse = await f.KassenbuchAsync("Klassenkasse 2b", umgebung.Demo.Klassen["2b"]);
            await f.BuchenAsync(kasse, Montag, 120m, "Einzahlung Elternabend", null);
            (await Should.ThrowAsync<FachlicherFehler>(() => f.BuchenAsync(kasse, Montag, -200m, "zu viel", "B1"))).Grundcode.ShouldBe("KASSE_LEER");
            (await Should.ThrowAsync<FachlicherFehler>(() => f.BuchenAsync(kasse, Montag, -10m, "ohne Beleg", null))).Grundcode.ShouldBe("ANGABE_FEHLT");
            ausgabe = await f.BuchenAsync(kasse, Montag, -80m, "Bastelmaterial", "B-17");
            (await f.KassenstandAsync(kasse)).OffeneFreigaben.ShouldContain(ausgabe);
            (await Should.ThrowAsync<FachlicherFehler>(() => f.FreigebenAsync(ausgabe))).Grundcode.ShouldBe("VIER_AUGEN");

            var beleg = new byte[] { 0x25, 0x50, 0x44, 0x46, 1, 2, 3 };
            var a = await f.AuslageEinreichenAsync(Montag.AddDays(-3), 23.40m, "Bastelladen (Beispiel)", "Material Laternen", "Klassenkasse 2b", beleg, "application/pdf");
            (await Should.ThrowAsync<FachlicherFehler>(() => f.AuslageEinreichenAsync(Montag.AddDays(-3), 23.40m, "Anderer", "x", "y", beleg, "application/pdf"))).Grundcode.ShouldBe("DUBLETTE");
            (await Should.ThrowAsync<FachlicherFehler>(() => f.AuslageStatusAsync(a, Auslagenstatus.Freigegeben, null))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        Guid auslage;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var f = s.ServiceProvider.GetRequiredService<FinanzDienst>();
            await f.FreigebenAsync(ausgabe);
            (await f.KassenstandAsync(kasse)).Bestand.ShouldBe(40m);
            auslage = (await f.AuslagenAsync(false)).Single(x => x.Zweck == "Material Laternen").Id;
            await f.AuslageStatusAsync(auslage, Auslagenstatus.Freigegeben, null);
            (await Should.ThrowAsync<FachlicherFehler>(() => f.AuslageStatusAsync(auslage, Auslagenstatus.Erstattet, null))).Grundcode.ShouldBe("STATUS");
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var f = s.ServiceProvider.GetRequiredService<FinanzDienst>();
            (await f.AuslagenExportAsync()).ShouldContain("Material Laternen");
            await f.AuslageStatusAsync(auslage, Auslagenstatus.Angewiesen, null);
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var f = s.ServiceProvider.GetRequiredService<FinanzDienst>();
            await f.AuslageStatusAsync(auslage, Auslagenstatus.Erstattet, null);
            (await f.AuslagenAsync(true)).Single(x => x.Id == auslage).Status.ShouldBe(Auslagenstatus.Erstattet);
        }
    }
}
