using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Phase 3, Module 10 und 11: Raumbelegung und Buchung, Mängel, Prüffristen, Schlüssel, Ausleihe.</summary>
[Collection("Organisation")]
public sealed class OrganisationTests(OrganisationUmgebung umgebung)
{
    private static readonly DateOnly Montag = new(2026, 11, 23);

    [Fact]
    public async Task Raum_frei_finden_buchen_Konflikt_und_Sperre_durch_Mangel()
    {
        var tag = Montag.AddDays(7);
        await using var s = umgebung.Als("lehrkraft-lor");
        var r = s.ServiceProvider.GetRequiredService<RaumDienst>();
        var belegung = await r.BelegungAsync(tag);
        belegung.ShouldContain(z => z.Belegung.Any(b => !b.Buchung), "Unterricht laut Plan");
        var frei = await r.FreiAsync(tag, 3, 3, 20);
        frei.ShouldNotBeEmpty();
        var raum = frei[0].RaumId;
        await r.BuchenAsync(raum, null, tag, 3, 3, "Elterngespräch");
        (await r.BelegungAsync(tag)).Single(z => z.RaumId == raum).Belegung.ShouldContain(b => b.Buchung && b.Stunde == 3);
        (await Should.ThrowAsync<FachlicherFehler>(() => r.BuchenAsync(raum, null, tag, 2, 4, "Doppelt"))).Grundcode.ShouldBe("BELEGT");
        var belegt = belegung.First(z => z.Belegung.Any(b => b.Stunde == 1 && !b.Buchung)).RaumId;
        (await Should.ThrowAsync<FachlicherFehler>(() => r.BuchenAsync(belegt, null, tag, 1, 1, "x"))).Grundcode.ShouldBe("BELEGT");
        var koffer = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Ressource>().Where(x => x.SchuleId == umgebung.Demo.SchuleId).Select(x => x.Id).FirstAsync();
        await r.BuchenAsync(null, koffer, tag, 1, 2, "Lese-App");
        (await Should.ThrowAsync<FachlicherFehler>(() => r.BuchenAsync(null, koffer, tag, 2, 3, "x"))).Grundcode.ShouldBe("BELEGT");

        // Mangel „sofort“ sperrt den Raum
        await s.ServiceProvider.GetRequiredService<GebaeudeDienst>().MeldenAsync(raum, null, "Fenster gesprungen", "Scherben am Boden", Dringlichkeit.Sofort, null);
        (await r.BelegungAsync(tag)).Single(z => z.RaumId == raum).Gesperrt.ShouldBeTrue();
        (await Should.ThrowAsync<FachlicherFehler>(() => r.BuchenAsync(raum, null, tag, 5, 5, "x"))).Grundcode.ShouldBe("GESPERRT");
    }

    [Fact]
    public async Task Mangel_mit_Aufgabe_fuer_die_Haustechnik_Weitergabe_nur_mit_Angabe_Erledigt_schliesst()
    {
        Guid mangel;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var raum = (await s.ServiceProvider.GetRequiredService<RaumDienst>().BelegungAsync(Montag))[0].RaumId;
            mangel = await s.ServiceProvider.GetRequiredService<GebaeudeDienst>().MeldenAsync(raum, null, "Beamer flackert", "seit Freitag", Dringlichkeit.Normal, FotoMetadatenTests.JpegMitOrt());
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GebaeudeDienst>().StatusAsync(mangel, Mangelstatus.Erledigt, null)))
                .Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("hausmeister"))
        {
            var g = s.ServiceProvider.GetRequiredService<GebaeudeDienst>();
            (await g.MaengelAsync()).ShouldContain(m => m.Id == mangel && m.Foto);
            (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Aufgabe>().AnyAsync(a => a.Regel == "Mangel" && a.BezugId == mangel)).ShouldBeTrue();
            (await Should.ThrowAsync<FachlicherFehler>(() => g.StatusAsync(mangel, Mangelstatus.Weitergegeben, null))).Grundcode.ShouldBe("BEMERKUNG_FEHLT");
            await g.StatusAsync(mangel, Mangelstatus.Weitergegeben, "Schulträger, Ticket 4711");
            await g.StatusAsync(mangel, Mangelstatus.Erledigt, "Lampe getauscht");
            (await g.MaengelAsync()).ShouldNotContain(m => m.Id == mangel);
        }
    }

    [Fact]
    public async Task Prueffristen_werden_Aufgaben_nicht_bestanden_sperrt_bestanden_schliesst()
    {
        await using var s = umgebung.Als("hausmeister");
        var g = s.ServiceProvider.GetRequiredService<GebaeudeDienst>();
        var fristen = await g.FristenAsync();
        var piano = fristen.Single(f => f.Anlage == "E-Piano Musikraum");
        piano.Zuletzt.ShouldBeNull();
        piano.Faellig.ShouldBe(Montag, "noch nie geprüft: sofort fällig");
        fristen.Single(f => f.Anlage == "Klettergerüst Schulhof").Faellig.ShouldBe(new DateOnly(2026, 12, 1));
        (await g.FristenPruefenAsync(umgebung.Demo.SchuleId)).ShouldBe(3, "E-Piano (nie geprüft), Sportgeräte (überfällig), Klettergerüst (in 8 Tagen); Feuerlöscher erst 2027");
        (await g.FristenAsync()).Single(f => f.Anlage == "Sprossenwand und Barren").Ueberfaellig.ShouldBeTrue();
        await s.ServiceProvider.GetRequiredService<Datenbank>().SaveChangesAsync();

        await g.PruefungAsync(piano.AnlageId, piano.Pruefart, Montag, bestanden: false, "Elektro Meier (erfunden), Prüfnr. 17");
        (await g.FristenAsync()).Single(f => f.AnlageId == piano.AnlageId).Gesperrt.ShouldBeTrue();
        await g.PruefungAsync(piano.AnlageId, piano.Pruefart, Montag, bestanden: true, "Elektro Meier, Nachprüfung");
        var neu = (await g.FristenAsync()).Single(f => f.AnlageId == piano.AnlageId);
        neu.Gesperrt.ShouldBeFalse();
        neu.Faellig.ShouldBe(Montag.AddMonths(24));
    }

    [Fact]
    public async Task Schluessel_ausgeben_zuruecknehmen_und_beim_Abgang_zurueckfordern()
    {
        await using (var s = umgebung.Als("hausmeister"))
        {
            var g = s.ServiceProvider.GetRequiredService<GebaeudeDienst>();
            var erster = (await g.SchluesselAsync()).First(x => x.BeiPerson is not null);
            (await Should.ThrowAsync<FachlicherFehler>(() => g.AusgebenAsync(erster.Id, Guid.NewGuid()))).Grundcode.ShouldBe("AUSGEGEBEN");
            await g.ZurueckAsync(erster.Id, verloren: false);
            (await g.SchluesselAsync()).Single(x => x.Id == erster.Id).BeiPerson.ShouldBeNull();
        }

        // Abgang einer Lehrkraft mit Schlüssel: Aufgabe für die Haustechnik
        Guid person;
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            person = await db.Q<Schluesselausgabe>().Where(a => a.RueckgabeUm == null).Select(a => a.PersonId).FirstAsync();
            var a = s.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(umgebung.Demo.SchuleId, "Test");
            var vg = s.ServiceProvider.GetRequiredService<Vorgaenge>();
            var v = vg.Neu("Zugehörigkeit beendet (Test)");
            vg.Ereignis(v, Ereignisarten.ZugehoerigkeitBeendet, "Person", person, a.Heute);
            await db.SaveChangesAsync();
        }

        await umgebung.HintergrundAsync();
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Aufgabe>().AnyAsync(x => x.Regel == "SchluesselRueckgabe" && x.BezugId == person)).ShouldBeTrue();
        }
    }

    [Fact]
    public async Task Ausleihe_per_Code_Schulbuch_bis_Schuljahresende_Mahnung_bei_Ueberfaelligkeit()
    {
        var mia = umgebung.Demo.Personen["mia"];
        string buchCode, schulbuchCode;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var a = s.ServiceProvider.GetRequiredService<AusleiheDienst>();
            var schulbuch = await a.TitelAsync("Lollipop Fibel (Beispiel)", Medienart.Schulbuch, null, 0, 3);
            var buch = await a.TitelAsync("Der kleine Drache Kokosnuss (Beispiel)", Medienart.Buch, null, 14, 1);
            schulbuchCode = (await a.CodesAsync(schulbuch))[0];
            buchCode = (await a.CodesAsync(buch))[0];
            (await a.AusleihenAsync(schulbuchCode, mia)).ShouldBe(new DateOnly(2027, 7, 31));
            (await Should.ThrowAsync<FachlicherFehler>(() => a.AusleihenAsync(schulbuchCode, mia))).Grundcode.ShouldBe("AUSGELIEHEN");
            (await a.AusleihenAsync(buchCode, mia)).ShouldBe(Montag.AddDays(14));
        }

        var zuvor = umgebung.Zeit.GetUtcNow();
        umgebung.Zeit.AdjustTime(zuvor.AddDays(20));
        try
        {
            await using var s = umgebung.Als("sekretariat");
            var a = s.ServiceProvider.GetRequiredService<AusleiheDienst>();
            (await a.MahnenAsync(umgebung.Demo.SchuleId)).ShouldBe(1);
            await s.ServiceProvider.GetRequiredService<Datenbank>().SaveChangesAsync();
            (await a.OffenAsync(mia)).Single(z => z.Code == buchCode).Ueberfaellig.ShouldBeTrue();
            (await a.ZurueckAsync(buchCode, "Seite eingerissen")).ShouldContain("Ersatzforderung prüfen");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var mahnung = await db.Q<Aufgabe>().SingleAsync(x => x.Regel == "Mahnung");
            (await db.Q<Aufgabenstatuswechsel>().AnyAsync(w => w.AufgabeId == mahnung.Id && w.Status == Aufgabenstatus.AutomatischGeschlossen)).ShouldBeTrue();
        }
        finally
        {
            umgebung.Zeit.AdjustTime(zuvor);
        }
    }
}
