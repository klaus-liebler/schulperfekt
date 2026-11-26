using SchulPerfekt.Planung;

namespace SchulPerfekt.Planung.Tests;

/// <summary>Kursbildung mit Schienen (FA-308), Wahlzuteilung (FA-309) und Klausurplan (FA-602): Prüfer gegen Löser.</summary>
public sealed class OberstufenplanungTests
{
    private static Kursschueler S(int nr, params string[] belegung) =>
        new(Guid.NewGuid(), $"S{nr}", belegung.Select(b => b.Split(':')).Select(t => new Kursbelegung(t[0], t[1])).ToList());

    [Fact]
    public void Kurse_werden_ueberschneidungsfrei_auf_Schienen_verteilt()
    {
        var faecher = new[] { "D", "M", "E", "BI", "GE", "SP", "KU", "PH" };
        var zufall = new Random(7);
        var schueler = Enumerable.Range(1, 60).Select(i =>
        {
            var lk = i % 3 == 0 ? new[] { "M", "PH" } : i % 3 == 1 ? ["D", "E"] : ["BI", "M"];
            var gk = faecher.Except(lk).ToList();
            return S(i, [.. lk.Select(f => f + ":LK"), .. gk.Select(f => f + ":GK")]);
        }).ToList();
        var vorgaben = faecher.SelectMany(f => new[] { new Kursvorgabe(f, "GK", 25), new Kursvorgabe(f, "LK", 22) }).ToList();
        var schienen = Enumerable.Range(1, 4).Select(n => new Schiene($"LK-Schiene {n}", "LK"))
            .Concat(Enumerable.Range(1, 9).Select(n => new Schiene($"GK-Schiene {n}", "GK"))).ToList();

        var e = Kursbildner.Loesen(new Kursbildungsproblem("Q1", schueler, vorgaben, schienen));

        e.Kollisionen.ShouldBeEmpty();
        e.Vollstaendig.ShouldBeTrue();
        e.Kurse.ShouldAllBe(k => k.Mitglieder.Count <= (k.Niveau == "LK" ? 22 : 25));
        foreach (var s in schueler)
        {
            var eigene = e.Kurse.Where(k => k.Mitglieder.Contains(s.Id)).ToList();
            eigene.Count.ShouldBe(s.Belegungen.Count);
            eigene.Select(k => k.Schiene).Distinct().Count().ShouldBe(eigene.Count);
        }

        // Mathe-LK hat 40 Belegungen → zwei Kurse, ausgeglichen
        var mlk = e.Kurse.Where(k => k.Fach == "M" && k.Niveau == "LK").ToList();
        mlk.Count.ShouldBe(2);
        Math.Abs(mlk[0].Mitglieder.Count - mlk[1].Mitglieder.Count).ShouldBeLessThanOrEqualTo(1);
        mlk[0].Schiene.ShouldNotBe(mlk[1].Schiene);
        mlk.Select(k => k.Name).ShouldBe(["Q1 M-LK1", "Q1 M-LK2"], ignoreOrder: true);
    }

    [Fact]
    public void Zu_wenige_Schienen_ergeben_Kollisionen_statt_Abbruch()
    {
        var schueler = new[] { S(1, "D:GK", "M:GK", "E:GK"), S(2, "D:GK", "M:GK") };
        var vorgaben = new[] { new Kursvorgabe("D", "GK", 25), new Kursvorgabe("M", "GK", 25), new Kursvorgabe("E", "GK", 25) };
        var e = Kursbildner.Loesen(new Kursbildungsproblem("EF", schueler, vorgaben, [new Schiene("GK 1", "GK"), new Schiene("GK 2", "GK")]));
        e.Kollisionen.Count.ShouldBe(1);
        e.Kollisionen[0].Anzeige.ShouldBe("S1");
        e.Befunde.ShouldContain(b => b.Contains("Schienen"));
        Kursbildner.Vorpruefung(new Kursbildungsproblem("EF", schueler, vorgaben, [new Schiene("GK 1", "GK")])).ShouldNotBeEmpty();
    }

    [Fact]
    public void Wahlzuteilung_ist_fair_und_sagt_zu_kleine_Angebote_ab()
    {
        var robotik = new Wahlangebot(Guid.NewGuid(), "Robotik", 3, 4);
        var theater = new Wahlangebot(Guid.NewGuid(), "Theater", 3, 6);
        var schach = new Wahlangebot(Guid.NewGuid(), "Schach", 4, 8);
        var teilnehmer = Enumerable.Range(1, 8).Select(i => new Wahlteilnehmer(Guid.NewGuid(), $"T{i}",
            i <= 6 ? [robotik.Id, theater.Id, schach.Id] : [theater.Id, robotik.Id, schach.Id])).ToList();

        var e = Wahlzuteiler.Loesen(new Zuteilungsproblem([robotik, theater, schach], teilnehmer));

        e.Zuteilung.Values.ShouldAllBe(a => a != null);
        e.Zuteilung.Values.Count(a => a == robotik.Id).ShouldBe(4);
        e.Zuteilung.Values.Count(a => a == theater.Id).ShouldBe(4);
        e.AbgesagteAngebote.ShouldBe([schach.Id]);
        e.JeWunschrang[1].ShouldBe(6);
        e.JeWunschrang[2].ShouldBe(2);
    }

    [Fact]
    public void Feste_Zuteilung_hat_Vorrang()
    {
        var a = new Wahlangebot(Guid.NewGuid(), "Latein", 1, 1);
        var b = new Wahlangebot(Guid.NewGuid(), "Französisch", 1, 2);
        var fest = new Wahlteilnehmer(Guid.NewGuid(), "fest", [b.Id], a.Id);
        var frei = new Wahlteilnehmer(Guid.NewGuid(), "frei", [a.Id, b.Id]);
        var e = Wahlzuteiler.Loesen(new Zuteilungsproblem([a, b], [frei, fest]));
        e.Zuteilung[fest.Id].ShouldBe(a.Id);
        e.Zuteilung[frei.Id].ShouldBe(b.Id);
    }

    [Fact]
    public void Klausurplan_haelt_Tages_und_Wochengrenzen_und_Sperrtage_ein()
    {
        var von = new DateOnly(2026, 11, 30);
        var bis = new DateOnly(2026, 12, 11);
        var schueler = Enumerable.Range(0, 30).Select(_ => Guid.NewGuid()).ToList();
        var klausuren = new List<Klausurauftrag>();
        foreach (var fach in new[] { "D", "M", "E", "BI", "GE", "PH" })
        {
            klausuren.Add(new(Guid.NewGuid(), $"Q1 {fach}-GK1", schueler, von, bis));
        }

        var sperr = new HashSet<DateOnly> { new(2026, 12, 2) };
        var e = Klausurplaner.Loesen(new Klausurplanproblem(klausuren, sperr, 1, 3));

        e.Vollstaendig.ShouldBeTrue();
        e.Termine.Count.ShouldBe(6);
        e.Termine.Values.ShouldNotContain(new DateOnly(2026, 12, 2));
        e.Termine.Values.ShouldAllBe(t => t.DayOfWeek != DayOfWeek.Saturday && t.DayOfWeek != DayOfWeek.Sunday);
        e.Termine.Values.Distinct().Count().ShouldBe(6);
        e.Termine.Values.GroupBy(Klausurplaner.Woche).ShouldAllBe(g => g.Count() <= 3);
    }

    [Fact]
    public void Zu_enges_Fenster_wird_erklaert()
    {
        var tag = new DateOnly(2026, 12, 1);
        var s = new[] { Guid.NewGuid() };
        var e = Klausurplaner.Loesen(new Klausurplanproblem(
            [new(Guid.NewGuid(), "A", s, tag, tag.AddDays(1)), new(Guid.NewGuid(), "B", s, tag, tag.AddDays(1)), new(Guid.NewGuid(), "C", s, tag, tag.AddDays(1))],
            new HashSet<DateOnly>(), 1, 3));
        e.Vollstaendig.ShouldBeFalse();
        e.Befunde.Single().ShouldContain("Zeitfenster");
    }
}
