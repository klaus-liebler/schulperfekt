using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Punkte und Notenvorschlag einer Podium-Runde (FA-1421, FA-1425).</summary>
public sealed class QuizwertungTests
{
    [Fact]
    public void Punkte_wie_Podium_schnell_mehr_Serie_Bonus_Faktor()
    {
        Quizwertung.Punkte(false, 0, 20, 1, 1).ShouldBe(0);
        Quizwertung.Punkte(true, 0, 20, 1, 1).ShouldBe(1000);
        Quizwertung.Punkte(true, 20000, 20, 1, 1).ShouldBe(500);
        Quizwertung.Punkte(true, 10000, 20, 3, 1).ShouldBe(750 + 200);
        Quizwertung.Punkte(true, 0, 20, 99, 2).ShouldBe((1000 + 500) * 2);
        Quizwertung.Punkte(true, 0, 20, 1, 0).ShouldBe(0);
    }

    [Fact]
    public void Nur_die_exakt_richtige_Auswahl_zaehlt()
    {
        Quizwertung.Richtig([1, 0], [0, 1]).ShouldBeTrue();
        Quizwertung.Richtig([0], [0, 1]).ShouldBeFalse();
        Quizwertung.Richtig(Array.Empty<int>(), [0]).ShouldBeFalse();
    }

    [Fact]
    public void Reihenfolge_zaehlt_nur_vollstaendig_richtig()
    {
        Quizwertung.ReihenfolgeRichtig([1, 2, 3], [1, 2, 3]).ShouldBeTrue();
        Quizwertung.ReihenfolgeRichtig([2, 1, 3], [1, 2, 3]).ShouldBeFalse();
        Quizwertung.ReihenfolgeRichtig(Array.Empty<int>(), [1]).ShouldBeFalse();
    }

    [Fact]
    public void Schaetzung_zaehlt_innerhalb_der_Toleranz()
    {
        Quizwertung.SchaetzungRichtig(200, 206, 10).ShouldBeTrue();
        Quizwertung.SchaetzungRichtig(216, 206, 10).ShouldBeTrue("Grenze zählt mit");
        Quizwertung.SchaetzungRichtig(217, 206, 10).ShouldBeFalse();
        Quizwertung.SchaetzungRichtig(0.3, 0.1 + 0.2, 0).ShouldBeTrue("Rundungsfehler ausgeglichen");
        Quizwertung.SchaetzungRichtig(null, 206, 10).ShouldBeFalse();
    }

    [Fact]
    public void Gesamt_rechnet_Serien_je_Teilnehmer()
    {
        var fragen = new List<(int, int)> { (20, 1), (20, 1), (20, 1) };
        var antworten = new Dictionary<string, IReadOnlyDictionary<int, (bool, int)>>
        {
            ["a"] = new Dictionary<int, (bool, int)> { [0] = (true, 0), [1] = (true, 0), [2] = (true, 0) },
            ["b"] = new Dictionary<int, (bool, int)> { [0] = (true, 0), [2] = (true, 0) },
        };
        var g = Quizwertung.Gesamt(fragen, antworten);
        g["a"].ShouldBe((1000 + 1100 + 1200, 3));
        g["b"].ShouldBe((2000, 2), "Serie reißt bei fehlender Antwort");
    }

    [Theory]
    [InlineData(10, 10, 1, 0)]
    [InlineData(9, 10, 1, -1)]
    [InlineData(5, 10, 4, -1)]
    [InlineData(0, 10, 6, 0)]
    [InlineData(0, 0, 6, 0)]
    public void Notenvorschlag_aus_Prozent(int richtig, int gesamt, int note, int tendenz) =>
        Quizwertung.Notenvorschlag(richtig, gesamt).ShouldBe((note, tendenz));
}
