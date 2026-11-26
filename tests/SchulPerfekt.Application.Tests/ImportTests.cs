using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Importe aus SchILD-NRW und Untis (Fahrplan I5) – mit absichtlich fehlerhaften Zeilen (NFA-21).</summary>
[Collection("Demoschule")]
public sealed class ImportTests(Testumgebung umgebung)
{
    [Fact]
    public void Untis_GPU001_wird_erkannt_und_in_Planzeilen_uebersetzt()
    {
        const string gpu = "1,\"1a\",\"KRA\",\"D\",\"R101\",1,1,,\n1,\"1a\",\"KRA\",\"D\",\"R101\",3,2,,\nkaputte Zeile\n";
        Untis.IstGpu001(gpu).ShouldBeTrue();
        Untis.IstGpu001("Mo;1;1a;KRA;D;R101").ShouldBeFalse();
        var zeilen = Untis.InPlanzeilen(gpu).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        zeilen[0].ShouldBe("Mo;1;1a;KRA;D;R101");
        zeilen[1].ShouldBe("Mi;2;1a;KRA;D;R101");
        zeilen[2].ShouldBe("kaputte Zeile", "nicht lesbare Zeilen verschwinden nicht, sondern werden Befund");
        Untis.Felder("7;\"2b\";\"LOR\";\"SU\";\"R106\";5;4").ShouldBe(["7", "2b", "LOR", "SU", "R106", "5", "4"]);
    }

    [Fact]
    public async Task SchILD_Vorschau_erkennt_Dubletten_und_Fehler_Uebernahme_nimmt_nur_neue_mit_Klasse_und_Anschrift()
    {
        const string csv = """
            Nachname;Vorname;Geburtsdatum;Geschlecht;Klasse;Straße;PLZ;Ort
            Sommerfeld;Ella;03.05.2020;w;1a;Lindenweg 3;59999;Lindenbrück
            Berger;Mia;12.04.2019;w;2b;Bergweg 4;59999;Lindenbrück
            Kaputt;Datum;31.02.2020;m;1a;;;
            Winter;Paul;07.09.2020;m;9z;Am Bach 1;59999;Lindenbrück
            """;
        await using var s = umgebung.Als("sekretariat");
        var import = s.ServiceProvider.GetRequiredService<SchildImport>();
        var vorschau = await import.VorschauAsync(csv);
        vorschau.Count.ShouldBe(4);
        vorschau.Single(z => z.Nachname == "Sommerfeld").Status.ShouldBe(Importstatus.Neu);
        vorschau.Single(z => z.Nachname == "Berger").Status.ShouldBe(Importstatus.SchonAnDerSchule);
        vorschau.Single(z => z.Nachname == "Kaputt").Status.ShouldBe(Importstatus.Fehler);
        vorschau.Single(z => z.Nachname == "Winter").Status.ShouldBe(Importstatus.Neu);

        var (anzahl, hinweise) = await import.UebernehmenAsync(csv, [1, 2, 3, 4], new DateOnly(2026, 11, 23));
        anzahl.ShouldBe(2);
        hinweise.ShouldContain(h => h.Contains("Berger") && h.Contains("nicht übernommen"));
        hinweise.ShouldContain(h => h.Contains("„9z“"));

        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        var ella = await db.Q<Personenname>().Where(n => n.Nachname == "Sommerfeld" && n.Vorname == "Ella").Select(n => n.PersonId).SingleAsync();
        (await db.Gueltig<Lerngruppenmitgliedschaft>(new DateOnly(2026, 11, 23)).AnyAsync(m => m.PersonId == ella && m.LerngruppeId == umgebung.Demo.Klassen["1a"])).ShouldBeTrue();
        var haushalt = await db.Gueltig<Haushaltsmitgliedschaft>(new DateOnly(2026, 11, 23)).Where(h => h.PersonId == ella).Select(h => h.HaushaltId).SingleAsync();
        (await db.Gueltig<Anschrift>(new DateOnly(2026, 11, 23)).SingleAsync(a => a.HaushaltId == haushalt)).Strasse.ShouldBe("Lindenweg 3");

        // fehlende Pflichtspalte wird erklärt
        (await Should.ThrowAsync<SchulPerfekt.Domain.Gemeinsam.FachlicherFehler>(() => import.VorschauAsync("Name;Klasse\nX;1a"))).Grundcode.ShouldBe("SPALTE_FEHLT");
    }
}
