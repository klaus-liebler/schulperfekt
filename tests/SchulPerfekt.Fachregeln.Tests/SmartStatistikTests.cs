using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>SmartStatistics (FK-13): Prüfer, Mindestzellgröße mit komplementärer Unterdrückung, Differenzschutz.</summary>
public sealed class SmartStatistikTests
{
    private static readonly Dimensionsbeschreibung[] Dimensionen =
        [new("jahrgang", "Jahrgang", ["1", "2", "3", "4"]), new("klasse", "Klasse"), new("monat", "Monat"), new("fach", "Fach")];

    private static readonly Kennzahlbeschreibung Fehltage = new("fehltage", "gemeldete Fehltage", "Tage", "Anwesenheit", "Schulorganisation", false, true, "Anzahl",
        ["jahrgang", "klasse", "monat"]);

    private static readonly Kennzahlbeschreibung Unfaelle = new("unfaelle", "Unfälle", "Unfälle", "Unfall", "Unfallverhütung", true, true, "Anzahl", ["monat"]);

    private static Statistikbeschreibung B(params string[] dims) =>
        new("fehltage", dims, new Dictionary<string, IReadOnlyList<string>>(), new DateOnly(2026, 9, 1), new DateOnly(2026, 11, 30));

    [Fact]
    public void Pruefer_erklaert_was_nicht_geht()
    {
        Statistikpruefer.Pruefen(B("jahrgang"), [Fehltage], Dimensionen, _ => true).ShouldBeEmpty();
        Statistikpruefer.Pruefen(B("name"), [Fehltage], Dimensionen, _ => true).Single().ShouldContain("Personen lassen sich grundsätzlich nicht auswählen");
        Statistikpruefer.Pruefen(B("fach"), [Fehltage], Dimensionen, _ => true).Single().ShouldContain("nicht nach „Fach“");
        Statistikpruefer.Pruefen(B("jahrgang"), [Fehltage], Dimensionen, _ => false).Single().ShouldContain("Leserecht");
        Statistikpruefer.Pruefen(B("jahrgang") with { Kennzahl = "geheim" }, [Fehltage], Dimensionen, _ => true).Single().ShouldContain("gibt es im Katalog nicht");
        Statistikpruefer.Pruefen(B("jahrgang") with { Filter = new Dictionary<string, IReadOnlyList<string>> { ["jahrgang"] = ["7"] } }, [Fehltage], Dimensionen, _ => true)
            .Single().ShouldContain("kein Wert");
        Statistikpruefer.Pruefen(B("jahrgang") with { Bis = new DateOnly(2026, 1, 1) }, [Fehltage], Dimensionen, _ => true).Single().ShouldContain("endet vor");
        Statistikpruefer.Pruefen(B("jahrgang") with { Darstellung = "SQL" }, [Fehltage], Dimensionen, _ => true).Single().ShouldContain("Darstellung");
    }

    private static List<Fakt> Fakten(params (string Klasse, int Kinder)[] klassen) =>
        klassen.SelectMany(k => Enumerable.Range(0, k.Kinder).SelectMany(i => new[]
        {
            new Fakt($"{k.Klasse}-{i}", new Dictionary<string, string> { ["klasse"] = k.Klasse, ["jahrgang"] = k.Klasse[..1] }, 1),
            new Fakt($"{k.Klasse}-{i}", new Dictionary<string, string> { ["klasse"] = k.Klasse, ["jahrgang"] = k.Klasse[..1] }, 1),
        })).ToList();

    [Fact]
    public void Kleine_Zellen_werden_unterdrueckt_und_komplementaer_geschuetzt()
    {
        var e = Statistikpruefer.Auswerten(Fakten(("2a", 9), ("2b", 3), ("2c", 6), ("2d", 12)), B("klasse"), Fehltage, 5);
        e.Zellen.Single(z => z.Schluessel[0] == "2b").Unterdrueckt.ShouldBeTrue();
        e.Zellen.Single(z => z.Schluessel[0] == "2c").Unterdrueckt.ShouldBeTrue("sonst ließe sich 2b aus der Summe zurückrechnen");
        e.Zellen.Single(z => z.Schluessel[0] == "2a").Wert.ShouldBe(18);
        e.Unterdrueckt.ShouldBe(2);
        e.Gesamt.ShouldBe(60);
        e.Zellen.Where(z => z.Unterdrueckt).ShouldAllBe(z => z.Wert == null && z.Personen == 0);
    }

    [Fact]
    public void Besondere_Daten_brauchen_die_hoehere_Schwelle_und_die_Summe_kann_verschwinden()
    {
        var fakten = Enumerable.Range(0, 7).Select(i => new Fakt($"k{i}", new Dictionary<string, string> { ["monat"] = i < 4 ? "2026-10" : "2026-11" }, 1)).ToList();
        var e = Statistikpruefer.Auswerten(fakten, new("unfaelle", ["monat"], new Dictionary<string, IReadOnlyList<string>>(), new(2026, 9, 1), new(2026, 11, 30)), Unfaelle, 10);
        e.Zellen.ShouldAllBe(z => z.Unterdrueckt);
        e.Gesamt.ShouldBeNull();
        e.GesamtUnterdrueckt.ShouldBeTrue();
    }

    [Fact]
    public void Differenzabfragen_mit_weniger_als_k_Personen_werden_erkannt()
    {
        var alle = Enumerable.Range(0, 25).Select(i => $"p{i}").ToHashSet();
        var ohneZwei = alle.Skip(2).ToHashSet();
        Statistikpruefer.Differenzgefahr(ohneZwei, alle, 5).ShouldBeTrue();
        Statistikpruefer.Differenzgefahr(alle.Skip(10).ToHashSet(), alle, 5).ShouldBeFalse("Differenz von 10 Personen ist zulässig");
        Statistikpruefer.Differenzgefahr(alle, alle, 5).ShouldBeFalse("gleiche Grundgesamtheit");
        Statistikpruefer.Differenzgefahr(Enumerable.Range(100, 25).Select(i => $"p{i}").ToHashSet(), alle, 5).ShouldBeFalse("andere Gruppe");
    }
}
