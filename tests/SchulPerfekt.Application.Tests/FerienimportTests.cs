using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Infrastructure.Startdaten;
using SchulPerfekt.Tests.Gemeinsam;
using CorePerfect.Kalender;

namespace SchulPerfekt.Application.Tests;

/// <summary>Eigene Demoschule für den Schuljahreskalender, damit geänderte Ferien keine anderen Abläufe stören.</summary>
public sealed class KalenderUmgebung : Testumgebung;

/// <summary>Ferien aus der amtlichen Kalenderdatei und berechnete Feiertage (UC-301, FA-328). Ferien über Kennung und Zeitraum prüfen: Wie der Titel heißt, entscheidet CorePerfect.Kalender.</summary>
public sealed class FerienimportTests(KalenderUmgebung umgebung) : IClassFixture<KalenderUmgebung>
{
    private static byte[] Datei(params (string Uid, string Name, string Von, string Danach)[] ferien) => Encoding.UTF8.GetBytes(
        "BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" + string.Concat(ferien.Select(f =>
            $"BEGIN:VEVENT\r\nUID:{f.Uid}\r\nDTSTART;VALUE=DATE:{f.Von}\r\nDTEND;VALUE=DATE:{f.Danach}\r\nSUMMARY:{f.Name}\r\nEND:VEVENT\r\n")) + "END:VCALENDAR\r\n");

    private static string Kurz(Kalendereintrag e) => $"{e.Herkunft}|{e.Art}|{e.Bezeichnung}|{e.Von:yyyy-MM-dd}|{e.Bis:yyyy-MM-dd}|{e.Kennung}";

    /// <summary>Alles in einem Ablauf, weil jeder Schritt auf dem Kalenderstand des vorigen aufbaut.</summary>
    [Fact]
    public async Task Vorschau_Import_Wiederholung_und_Beurlaubung_aus_dem_Kalender()
    {
        var sj = umgebung.Demo.SchuljahrId;
        await using var s = umgebung.Als("schulleitung");
        var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        var vorher = await plan.KalenderAsync(sj);

        // Demoschule: Ferien mit Kennung aus der Datei, auf das Schuljahr zugeschnitten; Feiertage NRW berechnet
        vorher.Count(e => e.Herkunft == Kalenderherkunft.Ferienkalender && e.Kennung is not null).ShouldBe(5);
        vorher.Single(e => e.Herkunft == Kalenderherkunft.Ferienkalender && e.Von == new DateOnly(2027, 7, 19)).Bis.ShouldBe(new DateOnly(2027, 7, 31));
        var feiertage = vorher.Where(e => e.Herkunft == Kalenderherkunft.Feiertagsberechnung).ToList();
        feiertage.Count.ShouldBe(11);
        feiertage.ShouldContain(e => e.Bezeichnung == "Fronleichnam" && e.Von == new DateOnly(2027, 5, 27));
        feiertage.ShouldContain(e => e.Bezeichnung == "Allerheiligen" && e.Von == new DateOnly(2026, 11, 1));
        feiertage.ShouldNotContain(e => e.Bezeichnung == "Heilige Drei Könige");

        // dieselbe Datei wie in den Startdaten: kein Unterschied, kein neuer Stand
        var stand = await db.Q<Kalenderstand>().CountAsync(k => k.SchuljahrId == sj);
        var gleich = await plan.FerienimportVorschauAsync(sj, Demoschule.Ferienbeispiel());
        gleich.Aenderungen.ShouldBeFalse();
        gleich.Uebernahme.Grundcode.ShouldBe("KEINE_AENDERUNG");
        await plan.FerienImportierenAsync(sj, Demoschule.Ferienbeispiel());
        (await db.Q<Kalenderstand>().CountAsync(k => k.SchuljahrId == sj)).ShouldBe(stand);

        // andere Datei: Herbstferien verlängert (gleiche Kennung), Winterferien neu, der Rest fällt weg, 2025 liegt außerhalb
        var herbst = vorher.Single(e => e.Herkunft == Kalenderherkunft.Ferienkalender && e.Von == new DateOnly(2026, 10, 17));
        var datei = Datei((herbst.Kennung!, "Herbstferien", "20261017", "20261103"), ("winter", "Winterferien", "20270201", "20270206"), ("alt", "Herbstferien 2025", "20251013", "20251026"),
            ("kaputt", "Osterferien", "2027", "2027"));
        var vorschau = await plan.FerienimportVorschauAsync(sj, datei);
        vorschau.Geaendert.Single().Neu.Bis.ShouldBe(new DateOnly(2026, 11, 2));
        vorschau.Neu.Single().Kennung.ShouldBe("winter");
        vorschau.Weggefallen.Count.ShouldBe(4);
        vorschau.Uebersprungen.Count.ShouldBe(1);
        vorschau.NurRegional.ShouldBeEmpty();
        vorschau.Uebernahme.Erlaubt.ShouldBeTrue();
        (await plan.KalenderAsync(sj)).Select(Kurz).ShouldBe(vorher.Select(Kurz), ignoreOrder: true); // die Vorschau speichert nichts

        (await plan.FerienImportierenAsync(sj, datei)).Meldung.ShouldContain("1 neu, 1 geändert, 4 weggefallen");
        var nachher = await plan.KalenderAsync(sj);
        nachher.Where(e => e.Herkunft == Kalenderherkunft.Ferienkalender).Select(e => (e.Kennung, e.Von, e.Bis))
            .ShouldBe([(herbst.Kennung, new DateOnly(2026, 10, 17), new DateOnly(2026, 11, 2)), ("winter", new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 5))]);
        string[] Eigene(IEnumerable<Kalendereintrag> l) => l.Where(e => e.Herkunft == Kalenderherkunft.Schule).Select(Kurz).Order().ToArray();
        Eigene(nachher).ShouldBe(Eigene(vorher));
        Eigene(nachher).Length.ShouldBe(5);
        nachher.Count(e => e.Herkunft == Kalenderherkunft.Feiertagsberechnung).ShouldBe(11);
        var staende = await db.Q<Kalenderstand>().AsNoTracking().Where(k => k.SchuljahrId == sj).OrderBy(k => k.Nummer).ToListAsync();
        staende.Count(k => k.Status == Planstatus.Freigegeben).ShouldBe(1);
        staende[^1].Status.ShouldBe(Planstatus.Freigegeben);

        // Wiederholung: keine Dubletten, kein neuer Stand
        await plan.FerienImportierenAsync(sj, datei);
        (await db.Q<Kalenderstand>().CountAsync(k => k.SchuljahrId == sj)).ShouldBe(staende.Count);
        (await plan.KalenderAsync(sj)).Count.ShouldBe(nachher.Count);

        // R5 greift weiter: 3 bewegliche Ferientage sind eingetragen, 4 erlaubt
        (await Should.ThrowAsync<FachlicherFehler>(() => plan.KalendereintragAsync(sj, new DateOnly(2027, 6, 7), new DateOnly(2027, 6, 8), Kalendertagart.BeweglicherFerientag, "zu viel")))
            .Grundcode.ShouldBe("FERIENTAGE_UEBERSCHRITTEN");

        // Beurlaubung: Freitag vor den neuen Winterferien entscheidet die Schulleitung, vor den weggefallenen Weihnachtsferien die Klassenleitung
        await using var m = umgebung.Als("mutter-ben", kanal: Kanal.Elternportal);
        var kommunikation = m.ServiceProvider.GetRequiredService<KommunikationDienst>();
        var ben = umgebung.Demo.Personen["ben"];
        (await kommunikation.BeurlaubungBeantragenAsync(ben, new DateOnly(2027, 1, 29), new DateOnly(2027, 1, 29), "Familienfeier", null)).Folgeschritte.Meldung.ShouldContain("Schulleitung");
        (await kommunikation.BeurlaubungBeantragenAsync(ben, new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22), "Familienfeier", null)).Folgeschritte.Meldung.ShouldContain("Klassenleitung");
    }

    [Fact]
    public async Task Import_lehnt_fremde_Dateien_andere_Jahre_und_fehlende_Rechte_ab()
    {
        var sj = umgebung.Demo.SchuljahrId;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => plan.FerienimportVorschauAsync(sj, "kein Kalender"u8.ToArray()))).Grundcode.ShouldBe("KALENDERDATEI");
            var fremd = Datei(("x", "Osterferien", "20300415", "20300427"));
            (await plan.FerienimportVorschauAsync(sj, fremd)).Uebernahme.Grundcode.ShouldBe("KEINE_FERIEN");
            (await Should.ThrowAsync<FachlicherFehler>(() => plan.FerienImportierenAsync(sj, fremd))).Grundcode.ShouldBe("KEINE_FERIEN");
            (await Should.ThrowAsync<FachlicherFehler>(() => plan.FerienimportVorschauAsync(Guid.NewGuid(), fremd))).Grundcode.ShouldBe("SCHULJAHR_UNBEKANNT");
        }

        await using (var s = umgebung.Als("lehrkraft-web"))
        {
            var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
            await Should.ThrowAsync<FachlicherFehler>(() => plan.FerienimportVorschauAsync(sj, Demoschule.Ferienbeispiel()));
            await Should.ThrowAsync<FachlicherFehler>(() => plan.FerienImportierenAsync(sj, Demoschule.Ferienbeispiel()));
        }
    }

    [Fact]
    public void Feiertage_folgen_dem_Landesprofil_und_regionale_werden_nur_genannt()
    {
        var profile = umgebung.Dienste.GetRequiredService<ILandesprofile>();
        profile.Profil("nrw").Bundesland.ShouldBe(Bundesland.NordrheinWestfalen);
        profile.Profil("bw").Bundesland.ShouldBe(Bundesland.BadenWuerttemberg);
        var sj = new Schuljahr { Beginn = new DateOnly(2026, 8, 1), Ende = new DateOnly(2027, 7, 31) };
        Schulkalender.Feiertagseintraege(sj, Bundesland.BadenWuerttemberg).ShouldContain(e => e.Bezeichnung == "Heilige Drei Könige");
        Schulkalender.Feiertagseintraege(sj, Bundesland.Thueringen).ShouldNotContain(e => e.Bezeichnung == "Fronleichnam");
        Schulkalender.RegionaleFeiertage(sj, Bundesland.Thueringen).Single().Name.ShouldBe("Fronleichnam");
    }
}
