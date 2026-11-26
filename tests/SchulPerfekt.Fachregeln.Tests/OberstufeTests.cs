using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Belegprüfung der Kurswahl (FA-308) und Notenpunkte der Oberstufe (FA-604).</summary>
public sealed class OberstufeTests
{
    private static readonly Belegregel[] Regeln =
    [
        new("Q1", "pflicht", ["D", "M"], 0, null, "Deutsch und Mathematik", "⚑"),
        new("Q1", "mindestens", ["E", "F", "L"], 1, null, "eine Fremdsprache", "⚑"),
        new("Q1", "lk", [], 2, null, "zwei Leistungskurse", "⚑"),
        new("Q1", "lk-aus", ["D", "M", "E", "F", "L", "PH", "CH", "BI"], 0, null, "ein LK aus D, M, FS oder NW", "⚑"),
        new("Q1", "faecher", [], 8, 11, "8 bis 11 Fächer", "⚑"),
        new("Q1", "schriftlich", [], 4, null, "mindestens 4 schriftlich", "⚑"),
        new("Q1", "schriftlich-pflicht", ["D", "M"], 0, null, "D und M schriftlich", "⚑"),
        new("Q1", "wochenstunden", [], 34, null, "mindestens 34 Wochenstunden", "⚑"),
        new("EF", "pflicht", ["SP"], 0, null, "Sport (nur EF)", "⚑"),
    ];

    private static int Stunden(Fachwahl w) => w.Niveau == Kursniveau.LK ? 5 : 3;

    private static List<Fachwahl> GueltigeWahl() =>
    [
        new("D", Kursniveau.LK, true), new("BI", Kursniveau.LK, true), new("M", Kursniveau.GK, true), new("E", Kursniveau.GK, true),
        new("GE", Kursniveau.GK, false), new("PH", Kursniveau.GK, false), new("KU", Kursniveau.GK, false), new("SP", Kursniveau.GK, false),
        new("PL", Kursniveau.GK, false), new("SW", Kursniveau.GK, false),
    ];

    [Fact]
    public void Gueltige_Wahl_erfuellt_alle_Regeln_der_Stufe()
    {
        var b = Belegpruefung.Pruefen("Q1", GueltigeWahl(), Regeln, Stunden);
        b.Count.ShouldBe(8);
        b.ShouldAllBe(x => x.Erfuellt);
    }

    [Fact]
    public void Fehlende_Pflicht_und_falsche_LK_Zahl_werden_gemeldet()
    {
        var wahl = GueltigeWahl();
        wahl.RemoveAll(w => w.Fach == "M");
        wahl.Add(new("CH", Kursniveau.LK, true));
        var offen = Belegpruefung.Pruefen("Q1", wahl, Regeln, Stunden).Where(x => !x.Erfuellt).Select(x => x.Text).ToList();
        offen.ShouldContain("Deutsch und Mathematik");
        offen.ShouldContain("zwei Leistungskurse");
    }

    [Fact]
    public void Nur_muendlich_gewaehltes_Pflichtfach_verletzt_Schriftlichkeit()
    {
        var wahl = GueltigeWahl().Select(w => w.Fach == "M" ? w with { Schriftlich = false } : w).ToList();
        Belegpruefung.Pruefen("Q1", wahl, Regeln, Stunden).Single(x => x.Text == "D und M schriftlich").Erfuellt.ShouldBeFalse();
    }

    [Fact]
    public void Regeln_anderer_Stufen_bleiben_unberuecksichtigt()
    {
        Belegpruefung.Pruefen("EF", GueltigeWahl(), Regeln, Stunden).Select(x => x.Text).ShouldBe(["Sport (nur EF)"]);
    }

    [Theory]
    [InlineData(1, 1, 15)]
    [InlineData(1, 0, 14)]
    [InlineData(1, -1, 13)]
    [InlineData(2, 1, 12)]
    [InlineData(3, 0, 8)]
    [InlineData(4, -1, 4)]
    [InlineData(5, 0, 2)]
    [InlineData(5, -1, 1)]
    [InlineData(6, 0, 0)]
    public void Punkte_und_Noten_entsprechen_sich(int note, int tendenz, int punkte)
    {
        Notenpunkte.Punkte(note, tendenz).ShouldBe(punkte);
        Notenpunkte.AusPunkten(punkte).ShouldBe((note, tendenz));
    }
}
