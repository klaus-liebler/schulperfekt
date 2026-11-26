using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Funde aus dem Durchklicken der Oberfläche (22.11.2026).</summary>
[Collection("Demoschule")]
public sealed partial class OberflaechenfundeTests(Testumgebung umgebung)
{
    [Fact]
    public void Mehrwortige_Aufzaehlungswerte_haben_einen_Anzeigetext()
    {
        var fehlend = new[] { typeof(Ids).Assembly, typeof(Rechtepruefer).Assembly }
            .SelectMany(a => a.GetTypes()).Where(t => t.IsEnum && t.IsPublic)
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (Enum)f.GetValue(null)!))
            .Where(w => Mehrwort().IsMatch(w.ToString()) && !Anzeige.HatBeschreibung(w))
            .Select(w => $"{w.GetType().Name}.{w}").ToList();
        fehlend.ShouldBeEmpty("Diese Werte brauchen [Description(\"…\")], sonst zeigt die Oberfläche den internen Namen.");
    }

    [GeneratedRegex("[a-zäöü][A-ZÄÖÜ]")]
    private static partial Regex Mehrwort();

    [Fact]
    public async Task Zweite_Krankmeldung_fuer_denselben_Tag_bestaetigt_statt_Fehler_und_Verlaengerung_wird_zusammengefuehrt()
    {
        var tag = new DateOnly(2026, 12, 7);
        await using var s = umgebung.Als("lehrkraft-gra", kanal: Kanal.LehrkraefteApp);
        var dienst = s.ServiceProvider.GetRequiredService<VertretungDienst>();
        var a = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
        var erste = await dienst.MeldenAsync(a.Person, Abwesenheitsart.Krank, tag, tag, null, null);
        var zweite = await dienst.MeldenAsync(a.Person, Abwesenheitsart.Krank, tag, tag, null, null);
        zweite.Wert.ShouldBe(erste.Wert);
        zweite.Folgeschritte.Meldung.ShouldContain("schon gemeldet");

        // länger krank: überlappende Meldung wird zusammengeführt (früher: „Eine Korrektur braucht einen Grund“)
        var dritte = await dienst.MeldenAsync(a.Person, Abwesenheitsart.Krank, tag, tag.AddDays(1), null, null);
        dritte.Wert.ShouldBe(erste.Wert);
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        (await db.Gueltig<Abwesenheitszeitraum>(tag.AddDays(1)).CountAsync(z => z.AbwesenheitId == erste.Wert)).ShouldBe(1);
    }

    [Fact]
    public async Task Warum_darf_nennt_die_gepruefte_Person_und_Klartext()
    {
        await using var s = umgebung.Als("schulleitung");
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        var brandt = await db.Q<Konto>().Where(k => k.Id == umgebung.Demo.Konten["lehrkraft-bra"]).Select(k => k.PersonId).SingleAsync();
        var a = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
        var p = await s.ServiceProvider.GetRequiredService<Rechtepruefer>()
            .PruefenMitSchrittenAsync(brandt, Taetigkeit.Lesen, Datenkategorie.Fehlzeitgruende, Gegenstandsbereich.Schule(a.Schule), a.Heute);
        p.Ergebnis.Erlaubt.ShouldBeFalse();
        p.Ergebnis.Text.ShouldBe("Jonas Brandt fehlt dafür das Recht (Lesen: Fehlzeitgründe).");
        p.Schritte.ShouldContain(x => x.Text.Contains("„Fehlzeitgründe“"));
    }

    [Fact]
    public async Task Personenakte_zeigt_Wohnen_im_Wechselmodell()
    {
        await using var s = umgebung.Als("schulleitung");
        var akte = await s.ServiceProvider.GetRequiredService<Personenakte>().AkteAsync(umgebung.Demo.Personen["mia"]);
        akte.Wohnen.Count.ShouldBe(2);
        akte.Wohnen[0].Hauptwohnung.ShouldBeTrue();
        akte.Wohnen[1].Hauptwohnung.ShouldBeFalse();
        akte.Wohnen.SelectMany(w => w.Erwachsene).Count().ShouldBe(2);
        akte.Wohnen.ShouldAllBe(w => w.Anschrift != null && w.Anschrift.Contains("Lindenbrück"));
        akte.Zugehoerigkeiten.ShouldContain(z => z.StartsWith("Schüler/in seit", StringComparison.Ordinal));
    }
}
