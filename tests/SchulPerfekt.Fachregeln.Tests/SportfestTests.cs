using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Sportfestwertung (FA-2701): schneller und weiter gibt mehr Punkte, Urkunde nach Grenzen des Jahrgangs.</summary>
public sealed class SportfestTests
{
    [Fact]
    public void Schneller_und_weiter_gibt_mehr_Punkte()
    {
        Sportfestwertung.Punkte(Disziplin.Sprint50, 8.5m).ShouldBeGreaterThan(Sportfestwertung.Punkte(Disziplin.Sprint50, 9.5m));
        Sportfestwertung.Punkte(Disziplin.Weitsprung, 3.2m).ShouldBeGreaterThan(Sportfestwertung.Punkte(Disziplin.Weitsprung, 2.4m));
        Sportfestwertung.Punkte(Disziplin.Wurf80, 0m).ShouldBe(0);
    }

    [Fact]
    public void Urkunde_nach_Summe_und_Jahrgang()
    {
        var durchschnitt = new Dictionary<Disziplin, decimal> { [Disziplin.Sprint50] = 9.0m, [Disziplin.Weitsprung] = 3.0m, [Disziplin.Wurf80] = 20m };
        Sportfestwertung.Werten(durchschnitt, 3).Urkunde.ShouldBe("Siegerurkunde");
        Sportfestwertung.Werten(durchschnitt, 1).Urkunde.ShouldBe("Ehrenurkunde");
        var schwach = new Dictionary<Disziplin, decimal> { [Disziplin.Sprint50] = 11.5m, [Disziplin.Weitsprung] = 1.8m, [Disziplin.Wurf80] = 8m };
        Sportfestwertung.Werten(schwach, 4).Urkunde.ShouldBe("Teilnahmeurkunde");
    }
}
