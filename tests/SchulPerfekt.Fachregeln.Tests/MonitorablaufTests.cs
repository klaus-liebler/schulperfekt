using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Wechsel zwischen SchulPerfekt-Ansicht und Präsentationsfolien auf Monitoren (FA-417).</summary>
public sealed class MonitorablaufTests
{
    [Fact]
    public void Ohne_Folien_nur_die_Planseiten()
    {
        Monitorablauf.Berechnen(2, 0, 20, 10, 0).Select(s => (s.Art, s.Index)).ShouldBe([("plan", 0), ("plan", 1)]);
    }

    [Fact]
    public void Erst_alle_Folien_dann_wieder_der_Plan()
    {
        var a = Monitorablauf.Berechnen(1, 3, 20, 8, 0);
        a.Select(s => (s.Art, s.Index, s.Sekunden)).ShouldBe([("plan", 0, 20), ("folie", 0, 8), ("folie", 1, 8), ("folie", 2, 8)]);
    }

    [Fact]
    public void Nach_jeder_zweiten_Folie_der_Plan_mit_allen_Seiten()
    {
        var a = Monitorablauf.Berechnen(2, 5, 15, 10, 2);
        string.Join(" ", a.Select(s => $"{s.Art[0]}{s.Index}")).ShouldBe("p0 p1 f0 f1 p0 p1 f2 f3 p0 p1 f4");
    }

    [Fact]
    public void Zeiten_werden_begrenzt_und_Seiten_gerundet()
    {
        Monitorablauf.Berechnen(1, 1, 1, 1, 0).Select(s => s.Sekunden).ShouldBe([5, 3]);
        Monitorablauf.Seiten(0, 12).ShouldBe(1);
        Monitorablauf.Seiten(13, 12).ShouldBe(2);
    }
}
