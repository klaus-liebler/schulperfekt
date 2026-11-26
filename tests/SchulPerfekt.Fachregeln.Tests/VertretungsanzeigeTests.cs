using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Lange Vertretungspläne auf Monitoren (Klaus, 24.11.2026): vergangene Stunden aus, zusammenfassen, ganzer Tag, nach Jahrgang und Klasse, blättern.</summary>
public sealed class VertretungsanzeigeTests
{
    private static Aenderungsstunde S(int stunde, string klasse, int jg, string massnahme = "entfällt", string fach = "M") =>
        new(stunde, new TimeOnly(7, 0).AddMinutes(stunde * 50), klasse, jg, fach, "R1", massnahme, massnahme == "entfällt", null, null);

    [Fact]
    public void Zusammenfassen_ganzer_Tag_und_Sortierung_nach_Jahrgang_und_Klasse()
    {
        var stunden = new[] { S(3, "10a", 10), S(4, "10a", 10), S(6, "10a", 10), S(1, "8b", 8, "Vertretung", "D"), S(2, "8b", 8, "Vertretung", "D") }
            .Concat(Enumerable.Range(1, 5).Select(i => S(i, "7c", 7, "Fahrt")));
        var z = Vertretungsanzeige.Aufbereiten(stunden, new Dictionary<string, int> { ["10a"] = 6, ["8b"] = 6, ["7c"] = 5 }, null);
        z.Select(x => $"{x.Klasse} {x.Stunden}").ShouldBe(["7c ganzer Tag", "8b 1.–2.", "10a 3.–4.", "10a 6."]);
    }

    [Fact]
    public void Vergangene_Stunden_verschwinden_zehn_Minuten_nach_Stundenende()
    {
        // Stunde 1 endet 7:50, Stunde 2 um 8:40
        var z = Vertretungsanzeige.Aufbereiten([S(1, "5a", 5), S(3, "5a", 5)], new Dictionary<string, int> { ["5a"] = 6 }, new TimeOnly(8, 1));
        z.Single().StundeVon.ShouldBe(3);
        Vertretungsanzeige.Aufbereiten([S(1, "5a", 5)], new Dictionary<string, int> { ["5a"] = 6 }, new TimeOnly(7, 59)).ShouldHaveSingleItem();
    }

    [Fact]
    public void Blaettern_mit_Jahrgangskoepfen_und_Hinweis_auf_die_naechste_Seite()
    {
        var zeilen = Enumerable.Range(5, 6).SelectMany(jg => Enumerable.Range(0, 4).Select(i => new Anzeigezeile(i + 1, i + 1, $"{jg}a", jg, "M", "R", "entfällt", true, null, null, false)))
            .ToList();
        var seiten = Vertretungsanzeige.Blaettern([("Heute", zeilen)], 12);
        seiten.Count.ShouldBe(3, "31 Einträge, Köpfe nie allein am Seitenende");
        seiten[0].Bereich.ShouldBe("Jahrgang 5–6", "kein Jahrgangskopf allein am Seitenende");
        seiten[0].Weiter.ShouldBe("weiter: Jahrgang 7–9 auf Seite 2/3");
        seiten[^1].Weiter.ShouldBeNull();
        Vertretungsanzeige.Klassenschluessel("5a").CompareTo(Vertretungsanzeige.Klassenschluessel("10a")).ShouldBeLessThan(0);
    }
}
