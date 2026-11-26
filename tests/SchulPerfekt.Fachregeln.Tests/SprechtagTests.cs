using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Terminverteilung Elternsprechtag (UC-806, FA-807).</summary>
public sealed class SprechtagTests
{
    private static Guid G(int n) => new($"00000000-0000-0000-0000-{n:D12}");

    [Fact]
    public void Keine_Doppelbelegung_Familien_hintereinander_Lehrkraefte_ohne_Leerlauf()
    {
        var lehrkraefte = new[] { G(1), G(2), G(3) };
        var wuensche = new List<Sprechwunsch>();
        var nr = 100;
        // 12 Familien, je 1–3 Lehrkräfte (Geschwister in verschiedenen Klassen)
        for (var f = 0; f < 12; f++)
        {
            foreach (var l in lehrkraefte.Take(1 + (f % 3)))
            {
                wuensche.Add(new Sprechwunsch(G(nr++), G(500 + f), l, Dringend: f == 11));
            }
        }

        var z = Sprechtagsverteilung.Verteilen(wuensche, 16, lehrkraefte);
        z.ShouldAllBe(x => x.Fenster != null);
        var mitWunsch = wuensche.Zip(z, (w, x) => (w, x.Fenster!.Value)).ToList();
        mitWunsch.GroupBy(p => (p.w.Lehrkraft, p.Item2)).ShouldAllBe(g => g.Count() == 1, "eine Lehrkraft hat je Fenster höchstens einen Termin");
        mitWunsch.GroupBy(p => (p.w.Familie, p.Item2)).ShouldAllBe(g => g.Count() == 1, "eine Familie ist nie an zwei Orten zugleich");
        foreach (var familie in mitWunsch.GroupBy(p => p.w.Familie))
        {
            var f = familie.Select(p => p.Item2).Order().ToList();
            (f[^1] - f[0] + 1).ShouldBe(f.Count, "Termine einer Familie direkt hintereinander");
        }

        mitWunsch.Where(p => p.w.Dringend).ShouldAllBe(p => p.Item2 < 3, "dringende Wünsche zuerst");
        foreach (var l in lehrkraefte)
        {
            Sprechtagsverteilung.Leerlauf(mitWunsch.Where(p => p.w.Lehrkraft == l).Select(p => p.Item2)).ShouldBeLessThanOrEqualTo(2);
        }
    }

    [Fact]
    public void Ausgebuchte_und_fremde_Lehrkraft_sowie_doppelte_Wuensche_werden_erklaert()
    {
        var wuensche = new[]
        {
            new Sprechwunsch(G(1), G(10), G(1)),
            new Sprechwunsch(G(2), G(11), G(1)),
            new Sprechwunsch(G(3), G(12), G(1)),
            new Sprechwunsch(G(4), G(13), G(9)),
            new Sprechwunsch(G(5), G(10), G(1)),
        };
        var z = Sprechtagsverteilung.Verteilen(wuensche, 2, [G(1)]);
        z.Count(x => x.Fenster is not null).ShouldBe(2);
        z.Single(x => x.WunschId == G(3)).Grund!.ShouldContain("ausgebucht");
        z.Single(x => x.WunschId == G(4)).Grund!.ShouldContain("nicht teil");
        z.Single(x => x.WunschId == G(5)).Grund!.ShouldContain("Doppelter Wunsch");
        Sprechtagsverteilung.Verteilen(wuensche, 2, [G(1)]).ShouldBe(z, "deterministisch");
    }
}
