using SchulPerfekt.Planung;

namespace SchulPerfekt.Planung.Tests;

/// <summary>Planungsschicht (FK-05): Prüfer gegen Löser, Grenzfälle aus FK-06, FK-03, FK-12.</summary>
public sealed class VertretungsloeserTests
{
    private static readonly DateOnly Montag = new(2026, 11, 23);
    private static readonly Guid Klasse3b = Guid.NewGuid();
    private static readonly Guid Krank = Guid.NewGuid();

    private static Kandidat K(string kuerzel, string[] faecher, (DateOnly, int)[]? belegt = null, Guid[]? gruppen = null, bool lehrkraft = true, int woche = 0, bool teilzeit = false) =>
        new(Guid.NewGuid(), kuerzel, lehrkraft, (belegt ?? []).ToHashSet(), new HashSet<(DateOnly, int)>(), faecher.ToHashSet(), (gruppen ?? []).ToHashSet(),
            new HashSet<Guid>(), teilzeit, woche);

    private static Regelwerte R(string baustein, Haerte h = Haerte.Weich, Gewicht g = Gewicht.Mittel, params (string, string)[] p) =>
        new(Guid.NewGuid(), baustein, h, g, p.ToDictionary(x => x.Item1, x => x.Item2), "Schulregel");

    private static readonly Regelwerte[] Schulregeln =
    [
        R("FachgleichBevorzugt"), R("LerngruppeKennt"), R("KlassenleitungBevorzugt"), R("TeilzeitSchonen"), R("Stabilitaet"),
        R("VertretungsartVorrang", Haerte.Hart, Gewicht.SehrHoch, ("bisJahrgang", "4")),
    ];

    private static Fall F(int stunde, string fach = "M", int jg = 3) => new(Guid.NewGuid(), Montag, stunde, fach, [Klasse3b], "3b", jg, Krank);

    [Fact]
    public void Fachgleiche_Lehrkraft_wird_bevorzugt_und_begruendet()
    {
        var mathe = K("KRA", ["M", "D"]);
        var sport = K("BRA", ["SP"]);
        var p = new Vertretungsproblem([F(3)], [sport, mathe], Schulregeln);
        var v = Vertretungsloeser.Loesen(p);
        v.Entscheidungen.Single().PersonId.ShouldBe(mathe.PersonId);
        v.Entscheidungen.Single().Begruendung.ShouldContain("KRA");
        v.Entscheidungen.Single().Begruendung.ShouldContain("statt");
        v.Entscheidungen.Single().Begruendung.ShouldContain("fachfremd");
    }

    [Fact]
    public void Niemand_an_zwei_Orten_zugleich()
    {
        var einzige = K("KRA", ["M"]);
        var paed = K("ROT", [], lehrkraft: false);
        var faelle = new[] { F(3), new Fall(Guid.NewGuid(), Montag, 3, "D", [Guid.NewGuid()], "3c", 3, Krank) };
        var v = Vertretungsloeser.Loesen(new Vertretungsproblem(faelle, [einzige, paed], Schulregeln));
        v.Entscheidungen.Select(e => e.PersonId).Distinct().Count().ShouldBe(2);
        v.Entscheidungen.ShouldContain(e => e.Art == Massnahmeart.Betreuung);
    }

    [Fact]
    public void Grundschule_nie_Entfall_ausser_es_ist_niemand_frei()
    {
        var belegt = K("KRA", ["M"], [(Montag, 4)]);
        var v = Vertretungsloeser.Loesen(new Vertretungsproblem([F(4)], [belegt], Schulregeln));
        v.Entscheidungen.Single().Art.ShouldBe(Massnahmeart.Entfall);
        v.Verletzungen.ShouldContain(x => x.Gewicht == Gewicht.SehrHoch);

        var frei = K("HAN", ["E"]);
        var v2 = Vertretungsloeser.Loesen(new Vertretungsproblem([F(4)], [belegt, frei], Schulregeln));
        v2.Entscheidungen.Single().PersonId.ShouldBe(frei.PersonId);
        v2.Verletzungen.ShouldContain(x => x.Text.Contains("fachfremd"));
    }

    [Fact]
    public void Harter_Wunsch_nicht_verfuegbar_wird_eingehalten_weicher_nur_gewichtet()
    {
        var a = K("ALB", ["M"]);
        var b = K("BUS", ["SP"]);
        var hart = R("NichtVerfuegbar", Haerte.Hart, Gewicht.Hoch, ("person", a.PersonId.ToString()), ("tage", "Mo"), ("von", "1"), ("bis", "2"));
        var v = Vertretungsloeser.Loesen(new Vertretungsproblem([F(1)], [a, b], [.. Schulregeln, hart]));
        v.Entscheidungen.Single().PersonId.ShouldBe(b.PersonId);
    }

    [Fact]
    public void Stabilitaet_laesst_freigegebene_Zuordnung_stehen()
    {
        var a = K("ALB", ["M"]);
        var b = K("BUS", ["M"]);
        var fall = F(2) with { BisherigeArt = Massnahmeart.Vertretung, BisherigePerson = b.PersonId };
        var v = Vertretungsloeser.Loesen(new Vertretungsproblem([fall], [a, b], Schulregeln));
        v.Entscheidungen.Single().PersonId.ShouldBe(b.PersonId);
        v.Entscheidungen.Single().GeaendertGegenueberFreigabe.ShouldBeFalse();
    }

    [Fact]
    public void Fuenfzig_Faelle_in_unter_60_Sekunden_NFA_05()
    {
        var kandidaten = Enumerable.Range(0, 30).Select(i => K($"L{i:00}", [i % 2 == 0 ? "M" : "D"], [(Montag, 1 + (i % 6))])).ToList();
        var faelle = Enumerable.Range(0, 50).Select(i => new Fall(Guid.NewGuid(), Montag, 1 + (i % 6), i % 2 == 0 ? "M" : "D", [Guid.NewGuid()], $"K{i}", 3, Krank)).ToList();
        var v = Vertretungsloeser.Loesen(new Vertretungsproblem(faelle, kandidaten, Schulregeln, ZeitgrenzeSekunden: 20));
        v.Dauer.ShouldBeLessThan(TimeSpan.FromSeconds(60));
        Pruefer.Pruefen(new Vertretungsproblem(faelle, kandidaten, Schulregeln), v).ShouldBeEmpty();
    }
}

public sealed class KlassenbildungTests
{
    private static Klassenkind Kind(string name, bool w = false) => new(Guid.NewGuid(), name, w, false, false, null, []);

    [Fact]
    public void Freundeswuensche_im_Dreieck_landen_zusammen()
    {
        var mia = Kind("Mia", true);
        var lena = Kind("Lena", true);
        var ben = Kind("Ben");
        var andere = Enumerable.Range(0, 9).Select(i => Kind($"K{i}", i % 2 == 0)).ToList();
        var p = new Klassenbildungsproblem([mia, lena, ben, .. andere], [new("1a", 6), new("1b", 6)],
            [new(mia.Id, lena.Id, 1), new(lena.Id, ben.Id, 1), new(ben.Id, mia.Id, 1)], [], true, 2);
        var e = Klassenbildner.Loesen(p);
        e.Zuordnung[mia.Id].ShouldBe(e.Zuordnung[lena.Id]);
        e.Zuordnung[lena.Id].ShouldBe(e.Zuordnung[ben.Id]);
        e.KinderMitErfuelltemWunsch.ShouldBe(3);
    }

    [Fact]
    public void Trennung_gewinnt_gegen_Freundeswunsch()
    {
        var a = Kind("A");
        var b = Kind("B");
        var p = new Klassenbildungsproblem([a, b, Kind("C"), Kind("D")], [new("1a", 2), new("1b", 2)], [new(a.Id, b.Id, 1)], [(a.Id, b.Id)], false, 2);
        Klassenbildner.Vorpruefung(p).ShouldNotBeEmpty();
        var e = Klassenbildner.Loesen(p);
        e.Zuordnung[a.Id].ShouldNotBe(e.Zuordnung[b.Id]);
    }

    [Fact]
    public void Gleicher_Startwert_gleiches_Ergebnis()
    {
        var kinder = Enumerable.Range(0, 20).Select(i => Kind($"K{i}", i % 3 == 0)).ToList();
        var p = new Klassenbildungsproblem(kinder, [new("1a", 10), new("1b", 10)], [], [], false, 2, Startwert: 7);
        Klassenbildner.Loesen(p).Zuordnung.ShouldBe(Klassenbildner.Loesen(p).Zuordnung);
    }
}

public sealed class KriterienketteTests
{
    [Fact]
    public void Geschwister_vor_Schulweg_Gleichstand_an_der_Grenze_braucht_Los()
    {
        var kette = new[] { new Kriterium(1, "Geschwister", null, "AO-GS"), new Kriterium(2, "Schulweg", 2000, "AO-GS"), new Kriterium(3, "Los", null, "AO-GS") };
        var b = new[]
        {
            new Bewerbung(Guid.NewGuid(), "A", false, "Lena (4d)", 3000, true),
            new Bewerbung(Guid.NewGuid(), "B", false, null, 500, false),
            new Bewerbung(Guid.NewGuid(), "C", false, null, 800, true),
            new Bewerbung(Guid.NewGuid(), "D", false, null, 4000, false),
        };
        var ohneLos = Kriterienkette.Anwenden(b, kette, 2, null);
        ohneLos.LosNoetig.ShouldBeTrue();
        var mitLos = Kriterienkette.Anwenden(b, kette, 2, 4711);
        mitLos.LosNoetig.ShouldBeFalse();
        mitLos.Ergebnisse.Single(e => e.AnmeldungId == b[0].AnmeldungId).Begruendung.ShouldContain("Geschwisterkind Lena");
        mitLos.Ergebnisse.Count(e => e.Aufgenommen).ShouldBe(2);
        mitLos.Ergebnisse.Single(e => e.AnmeldungId == b[3].AnmeldungId).Aufgenommen.ShouldBeFalse();
        Kriterienkette.Anwenden(b, kette, 2, 4711).Ergebnisse.Select(e => e.AnmeldungId).ShouldBe(mitLos.Ergebnisse.Select(e => e.AnmeldungId));
    }
}

public sealed class BausteinkatalogTests
{
    [Fact]
    public void Unbekannte_Bausteine_und_falsche_Parameter_werden_abgelehnt()
    {
        var person = Guid.NewGuid();
        Bausteinkatalog.Pruefen("Gibtsnicht", new Dictionary<string, string>(), new HashSet<string>(), 6, new HashSet<Guid>()).Gueltig.ShouldBeFalse();
        Bausteinkatalog.Pruefen("NichtVerfuegbar", new Dictionary<string, string> { ["person"] = person.ToString(), ["tage"] = "Di", ["von"] = "1", ["bis"] = "9" },
            new HashSet<string>(), 6, new HashSet<Guid> { person }).Gueltig.ShouldBeFalse();
        Bausteinkatalog.Pruefen("NichtVerfuegbar", new Dictionary<string, string> { ["person"] = person.ToString(), ["tage"] = "Di", ["von"] = "1", ["bis"] = "2" },
            new HashSet<string>(), 6, new HashSet<Guid> { person }).Gueltig.ShouldBeTrue();
    }
}
