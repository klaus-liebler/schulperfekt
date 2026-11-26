namespace SchulPerfekt.Fachregeln;

/// <summary>Ein Terminwunsch: Familie (Eltern bzw. Haushalt) möchte Lehrkraft sprechen; dringende Wünsche zuerst.</summary>
public sealed record Sprechwunsch(Guid Id, Guid Familie, Guid Lehrkraft, bool Dringend = false);

/// <summary>Ergebnis: Zeitfenster (0-basiert) je Wunsch oder ein Grund, warum es keinen Termin gibt.</summary>
public sealed record Sprechzuteilung(Guid WunschId, int? Fenster, string? Grund);

/// <summary>
/// Terminverteilung für den Elternsprechtag (UC-806, FA-807): leerlaufarm für Lehrkräfte, Geschwister bzw. mehrere Lehrkräfte einer Familie
/// direkt hintereinander, keine Doppelbelegung. Deterministisch (gleiche Eingabe, gleiches Ergebnis), damit die Planung nachvollziehbar ist.
/// Vorgehen: Familien mit vielen bzw. dringenden Wünschen zuerst; je Familie der früheste Block aufeinanderfolgender Fenster, in dem alle ihre
/// Lehrkräfte frei sind; geht das nicht, einzeln je Lehrkraft das früheste freie Fenster. Frühe Fenster zuerst füllen hält die Pläne der
/// Lehrkräfte ohne Lücken am Anfang.
/// </summary>
public static class Sprechtagsverteilung
{
    public static IReadOnlyList<Sprechzuteilung> Verteilen(IReadOnlyList<Sprechwunsch> wuensche, int fenster, IReadOnlyCollection<Guid> lehrkraefte)
    {
        var belegtLehrkraft = new Dictionary<Guid, bool[]>();
        bool[] Plan(Guid l) => belegtLehrkraft.TryGetValue(l, out var p) ? p : belegtLehrkraft[l] = new bool[fenster];
        var belegtFamilie = new Dictionary<Guid, bool[]>();
        bool[] Familie(Guid f) => belegtFamilie.TryGetValue(f, out var p) ? p : belegtFamilie[f] = new bool[fenster];
        var ergebnis = new Dictionary<Guid, Sprechzuteilung>();

        foreach (var w in wuensche.Where(w => !lehrkraefte.Contains(w.Lehrkraft)))
        {
            ergebnis[w.Id] = new Sprechzuteilung(w.Id, null, "Die Lehrkraft nimmt am Sprechtag nicht teil.");
        }

        var familien = wuensche.Where(w => lehrkraefte.Contains(w.Lehrkraft))
            .GroupBy(w => w.Familie)
            .Select(g => g.DistinctBy(w => w.Lehrkraft).OrderByDescending(w => w.Dringend).ThenBy(w => w.Lehrkraft).ToList())
            .OrderByDescending(g => g.Any(w => w.Dringend)).ThenByDescending(g => g.Count).ThenBy(g => g[0].Familie)
            .ToList();
        foreach (var doppelt in wuensche.Where(w => lehrkraefte.Contains(w.Lehrkraft)).GroupBy(w => (w.Familie, w.Lehrkraft)).SelectMany(g => g.Skip(1)))
        {
            ergebnis[doppelt.Id] = new Sprechzuteilung(doppelt.Id, null, "Doppelter Wunsch: Die Familie hat bei dieser Lehrkraft schon einen Termin.");
        }

        foreach (var liste in familien)
        {
            var f = Familie(liste[0].Familie);
            var block = BlockSuchen(liste, f, fenster, Plan);
            if (block is { } start)
            {
                for (var i = 0; i < liste.Count; i++)
                {
                    Plan(liste[i].Lehrkraft)[start + i] = true;
                    f[start + i] = true;
                    ergebnis[liste[i].Id] = new Sprechzuteilung(liste[i].Id, start + i, null);
                }

                continue;
            }

            foreach (var w in liste)
            {
                var p = Plan(w.Lehrkraft);
                var frei = Enumerable.Range(0, fenster).FirstOrDefault(i => !p[i] && !f[i], -1);
                if (frei < 0)
                {
                    ergebnis[w.Id] = new Sprechzuteilung(w.Id, null, p.All(x => x)
                        ? "Die Lehrkraft ist ausgebucht – bitte einen Termin außerhalb des Sprechtags vereinbaren."
                        : "Kein freies Zeitfenster, in dem Lehrkraft und Familie beide können.");
                    continue;
                }

                p[frei] = true;
                f[frei] = true;
                ergebnis[w.Id] = new Sprechzuteilung(w.Id, frei, null);
            }
        }

        return wuensche.Select(w => ergebnis[w.Id]).ToList();
    }

    /// <summary>Frühester Start, an dem die Familie alle Lehrkräfte direkt hintereinander sprechen kann (Reihenfolge der Liste).</summary>
    private static int? BlockSuchen(IReadOnlyList<Sprechwunsch> liste, bool[] familie, int fenster, Func<Guid, bool[]> plan)
    {
        for (var start = 0; start + liste.Count <= fenster; start++)
        {
            var passt = true;
            for (var i = 0; i < liste.Count && passt; i++)
            {
                passt = !plan(liste[i].Lehrkraft)[start + i] && !familie[start + i];
            }

            if (passt)
            {
                return start;
            }
        }

        return null;
    }

    /// <summary>Leerlauf einer Lehrkraft: freie Fenster zwischen dem ersten und dem letzten Termin.</summary>
    public static int Leerlauf(IEnumerable<int> fensterDerLehrkraft)
    {
        var f = fensterDerLehrkraft.Order().ToList();
        return f.Count == 0 ? 0 : f[^1] - f[0] + 1 - f.Count;
    }
}
