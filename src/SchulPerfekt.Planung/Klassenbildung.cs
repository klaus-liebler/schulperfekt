using System.Diagnostics;
using System.Globalization;
using Google.OrTools.Sat;

namespace SchulPerfekt.Planung;

/// <summary>Kind für die Klassenbildung mit den Angaben, die die Regeln brauchen (FK-03 Schritt 4).</summary>
public sealed record Klassenkind(Guid Id, string Anzeige, bool Weiblich, bool Wiederholer, bool Foerderbedarf, string? Klassenwunsch, IReadOnlyList<Guid> Geschwister);

public sealed record Zielklasse(string Name, int Kapazitaet);

public sealed record Wunsch(Guid Kind, Guid Gewuenscht, int Rang);

public sealed record Klassenbildungsproblem(
    IReadOnlyList<Klassenkind> Kinder,
    IReadOnlyList<Zielklasse> Klassen,
    IReadOnlyList<Wunsch> Freundeswuensche,
    IReadOnlyList<(Guid A, Guid B)> Trennungen,
    bool MindestensEinWunschHart,
    int HoechstensWiederholerJeKlasse,
    int Startwert = 4711,
    double ZeitgrenzeSekunden = 30);

/// <summary>Erfüllungsbericht (FA-229) ohne vertrauliche Angaben (Trennungen erscheinen nur als „Regel erfüllt“, R6).</summary>
public sealed record Klassenbildungsergebnis(
    IReadOnlyDictionary<Guid, string> Zuordnung,
    IReadOnlyDictionary<string, (int Erfuellt, int Gesamt)> WuenscheJeKlasse,
    int KinderMitWunsch,
    int KinderMitErfuelltemWunsch,
    int GegenseitigErfuellt,
    IReadOnlyList<string> Befunde,
    TimeSpan Dauer,
    bool Optimal);

/// <summary>
/// Klassenbildung mit CP-SAT (FK-05 „Klassenbildung“): je Kind genau eine Klasse, Kapazität und Trennung hart, gegenseitige Wünsche höher
/// gewichtet als einseitige, Rang 1 höher als Rang 2, „mindestens ein Wunsch je Kind“ wahlweise hart, Ausgewogenheit (Geschlecht, Förderbedarf),
/// Wiederholer verteilt (R7). Reproduzierbar über den Startwert (FA-317). Vorprüfung meldet Widersprüche ohne Lösen (FA-318).
/// </summary>
public static class Klassenbildner
{
    public static IReadOnlyList<string> Vorpruefung(Klassenbildungsproblem p)
    {
        var befunde = new List<string>();
        var plaetze = p.Klassen.Sum(k => k.Kapazitaet);
        if (plaetze < p.Kinder.Count)
        {
            befunde.Add($"Zu wenig Plätze: {p.Kinder.Count} Kinder, {plaetze} Plätze. Bitte Kapazität erhöhen oder eine Klasse ergänzen.");
        }

        foreach (var (a, b) in p.Trennungen)
        {
            if (p.Freundeswuensche.Any(w => (w.Kind == a && w.Gewuenscht == b) || (w.Kind == b && w.Gewuenscht == a)))
            {
                befunde.Add("Ein Freundeswunsch widerspricht einer vertraulichen Trennung; die Trennung gewinnt (FK-03 R6).");
            }
        }

        return befunde;
    }

    public static Klassenbildungsergebnis Loesen(Klassenbildungsproblem p)
    {
        var uhr = Stopwatch.StartNew();
        var m = new CpModel();
        var kinder = p.Kinder.Select(k => k.Id).ToList();
        var x = new Dictionary<(Guid, int), BoolVar>();
        for (var i = 0; i < p.Kinder.Count; i++)
        {
            var vars = new List<ILiteral>();
            for (var c = 0; c < p.Klassen.Count; c++)
            {
                var v = m.NewBoolVar($"x{i}_{c}");
                x[(p.Kinder[i].Id, c)] = v;
                vars.Add(v);
            }

            m.AddExactlyOne(vars);
        }

        var befunde = Vorpruefung(p).ToList();
        for (var c = 0; c < p.Klassen.Count; c++)
        {
            m.Add(LinearExpr.Sum(kinder.Select(k => x[(k, c)])) <= p.Klassen[c].Kapazitaet);
        }

        foreach (var (a, b) in p.Trennungen.Where(t => kinder.Contains(t.A) && kinder.Contains(t.B)))
        {
            for (var c = 0; c < p.Klassen.Count; c++)
            {
                m.AddBoolOr([x[(a, c)].Not(), x[(b, c)].Not()]);
            }
        }

        var ziel = LinearExpr.Constant(0);
        // Freundeswünsche: Erfüllungsvariable je Wunsch (zusammen in einer Klasse)
        var wunschVars = new Dictionary<Wunsch, BoolVar>();
        var gueltige = p.Freundeswuensche.Where(w => kinder.Contains(w.Kind) && kinder.Contains(w.Gewuenscht)
                                                     && !p.Trennungen.Any(t => (t.A == w.Kind && t.B == w.Gewuenscht) || (t.B == w.Kind && t.A == w.Gewuenscht))).ToList();
        foreach (var w in gueltige)
        {
            var erf = m.NewBoolVar("w");
            var zusammen = new List<ILiteral>();
            for (var c = 0; c < p.Klassen.Count; c++)
            {
                var beide = m.NewBoolVar("b");
                m.AddImplication(beide, x[(w.Kind, c)]);
                m.AddImplication(beide, x[(w.Gewuenscht, c)]);
                zusammen.Add(beide);
            }

            m.AddBoolOr(zusammen.Append(erf.Not()));
            foreach (var z in zusammen)
            {
                m.AddImplication(z, erf);
            }

            wunschVars[w] = erf;
            var gegenseitig = gueltige.Any(v => v.Kind == w.Gewuenscht && v.Gewuenscht == w.Kind);
            var gewicht = (gegenseitig ? (int)Gewicht.SehrHoch : (int)Gewicht.Hoch) * (w.Rang == 1 ? 2 : 1);
            ziel -= erf * gewicht;
        }

        foreach (var kind in kinder.Where(k => gueltige.Any(w => w.Kind == k)))
        {
            var eigene = gueltige.Where(w => w.Kind == kind).Select(w => (ILiteral)wunschVars[w]).ToList();
            if (p.MindestensEinWunschHart)
            {
                m.AddBoolOr(eigene);
            }
            else
            {
                var mind = m.NewBoolVar("m");
                m.AddBoolOr(eigene.Append(mind.Not()));
                ziel -= mind * (int)Gewicht.SehrHoch;
            }
        }

        // Geschwister: weiches Ziel „getrennt“ nur, wenn die Schule es will – hier neutral; Ausgewogenheit und Wiederholer:
        var n = p.Klassen.Count;
        AusgewogenAddieren(m, x, p, k => k.Weiblich, n, ref ziel, (int)Gewicht.Mittel);
        AusgewogenAddieren(m, x, p, k => k.Foerderbedarf, n, ref ziel, (int)Gewicht.Hoch);
        for (var c = 0; c < n; c++)
        {
            var wiederholer = p.Kinder.Where(k => k.Wiederholer).Select(k => x[(k.Id, c)]).ToList();
            if (wiederholer.Count > 0)
            {
                var ueber = m.NewIntVar(0, wiederholer.Count, "wu");
                m.Add(LinearExpr.Sum(wiederholer) - ueber <= p.HoechstensWiederholerJeKlasse);
                ziel += ueber * (int)Gewicht.Hoch;
            }

            foreach (var k in p.Kinder.Where(k => k.Klassenwunsch == p.Klassen[c].Name))
            {
                ziel -= x[(k.Id, c)] * (int)Gewicht.Mittel;
            }
        }

        m.Minimize(ziel);
        // reproduzierbar (Losverfahren, FK-12): ein Suchstrang und deterministische Zeitgrenze; die Wanduhr-Grenze ist nur Notbremse
        var loeser = new CpSolver
        {
            StringParameters = $"max_deterministic_time:{p.ZeitgrenzeSekunden.ToString(CultureInfo.InvariantCulture)} "
                               + $"max_time_in_seconds:{(p.ZeitgrenzeSekunden * 4).ToString(CultureInfo.InvariantCulture)} random_seed:{p.Startwert} num_workers:1",
        };
        var status = loeser.Solve(m);
        if (status is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible))
        {
            befunde.Add(p.MindestensEinWunschHart
                ? "Das harte Ziel „mindestens ein erfüllter Wunsch je Kind“ ist nicht erfüllbar. Vorschlag: als weiches Ziel rechnen."
                : "Keine Klassenbildung möglich (Kapazität oder Trennungen).");
            return new(new Dictionary<Guid, string>(), new Dictionary<string, (int, int)>(), 0, 0, 0, befunde, uhr.Elapsed, false);
        }

        var zuordnung = p.Kinder.ToDictionary(k => k.Id, k => p.Klassen[Enumerable.Range(0, n).Single(c => loeser.BooleanValue(x[(k.Id, c)]))].Name);
        var jeKlasse = p.Klassen.ToDictionary(k => k.Name, k =>
        {
            var w = gueltige.Where(v => zuordnung[v.Kind] == k.Name).ToList();
            return (w.Count(v => zuordnung[v.Gewuenscht] == k.Name), w.Count);
        });
        var mitWunsch = p.Kinder.Where(k => gueltige.Any(w => w.Kind == k.Id)).ToList();
        var erfuellt = mitWunsch.Count(k => gueltige.Any(w => w.Kind == k.Id && zuordnung[w.Gewuenscht] == zuordnung[k.Id]));
        var gegenseitigErfuellt = gueltige.Count(w => w.Kind.CompareTo(w.Gewuenscht) < 0 && gueltige.Any(v => v.Kind == w.Gewuenscht && v.Gewuenscht == w.Kind)
                                                      && zuordnung[w.Kind] == zuordnung[w.Gewuenscht]);
        foreach (var (a, b) in p.Trennungen.Where(t => zuordnung.ContainsKey(t.A) && zuordnung.ContainsKey(t.B)))
        {
            if (zuordnung[a] == zuordnung[b])
            {
                throw new InvalidOperationException("Prüfer: Trennung verletzt.");
            }
        }

        return new(zuordnung, jeKlasse, mitWunsch.Count, erfuellt, gegenseitigErfuellt, befunde, uhr.Elapsed, status == CpSolverStatus.Optimal);
    }

    private static void AusgewogenAddieren(CpModel m, Dictionary<(Guid, int), BoolVar> x, Klassenbildungsproblem p, Func<Klassenkind, bool> merkmal, int n,
        ref LinearExpr ziel, int gewicht)
    {
        var mit = p.Kinder.Where(merkmal).ToList();
        if (mit.Count == 0)
        {
            return;
        }

        var soll = (int)Math.Ceiling(mit.Count / (double)n);
        for (var c = 0; c < n; c++)
        {
            var ueber = m.NewIntVar(0, mit.Count, "a");
            m.Add(LinearExpr.Sum(mit.Select(k => x[(k.Id, c)])) - ueber <= soll);
            ziel += ueber * gewicht;
        }
    }
}

/// <summary>Anmeldung für die Kriterienkette (FK-12).</summary>
public sealed record Bewerbung(Guid AnmeldungId, string Anzeige, bool Haertefall, string? Geschwister, int? SchulwegMeter, bool Weiblich);

public sealed record Kriterium(int Reihenfolge, string Baustein, int? Parameter, string Quelle);

public sealed record Rangergebnis(Guid AnmeldungId, bool Aufgenommen, int Rang, string EntscheidendesKriterium, string Begruendung);

public sealed record Kettenergebnis(IReadOnlyList<Rangergebnis> Ergebnisse, bool LosNoetig, IReadOnlyList<string> Hinweise);

/// <summary>
/// Kriterienkette des Aufnahmeverfahrens (FK-12 R3, R6): jedes Kriterium trennt die verbleibenden Anmeldungen in „vor“, „gleich“, „nach“;
/// Gleichstand an der Kapazitätsgrenze wird nur mit Losprotokoll aufgelöst (deterministisch aus dem Zufallswert).
/// </summary>
public static class Kriterienkette
{
    public static Kettenergebnis Anwenden(IReadOnlyList<Bewerbung> bewerbungen, IReadOnlyList<Kriterium> kette, int plaetze, long? zufallswert)
    {
        var hinweise = new List<string>();
        // Gruppen gleicher Wertigkeit nacheinander: Liste von Ebenen (Ebene = Kinder mit gleichem Wert in allen bisherigen Kriterien)
        var ebenen = new List<List<Bewerbung>> { bewerbungen.ToList() };
        var entscheidend = bewerbungen.ToDictionary(b => b.AnmeldungId, _ => (Kriterium: "–", Wert: ""));
        foreach (var k in kette.OrderBy(k => k.Reihenfolge).Where(k => k.Baustein != "Los"))
        {
            var neu = new List<List<Bewerbung>>();
            foreach (var e in ebenen)
            {
                var gruppen = e.GroupBy(b => Wert(k, b)).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
                if (gruppen.Count > 1)
                {
                    foreach (var g in gruppen)
                    {
                        foreach (var b in g)
                        {
                            entscheidend[b.AnmeldungId] = (k.Baustein, Beschreibung(k, b));
                        }
                    }
                }

                neu.AddRange(gruppen);
            }

            ebenen = neu;
        }

        var ergebnis = new List<Rangergebnis>();
        var rang = 0;
        var losNoetig = false;
        foreach (var e in ebenen)
        {
            var reihenfolge = e;
            var grenzeInnerhalb = rang < plaetze && rang + e.Count > plaetze;
            if (grenzeInnerhalb)
            {
                if (zufallswert is null)
                {
                    losNoetig = true;
                    hinweise.Add($"Gleichstand von {e.Count} Anmeldungen auf {plaetze - rang} Plätze: Losverfahren mit Protokoll nötig.");
                    reihenfolge = e.OrderBy(b => b.AnmeldungId).ToList();
                }
                else
                {
                    var zufall = new Random(unchecked((int)(zufallswert.Value ^ (zufallswert.Value >> 32))));
                    reihenfolge = e.OrderBy(b => b.AnmeldungId).OrderBy(_ => zufall.Next()).ToList();
                    foreach (var b in e)
                    {
                        entscheidend[b.AnmeldungId] = ("Los", $"Losverfahren (Zufallswert {zufallswert})");
                    }
                }
            }

            foreach (var b in reihenfolge)
            {
                rang++;
                var auf = rang <= plaetze;
                var (kriterium, wert) = entscheidend[b.AnmeldungId];
                ergebnis.Add(new(b.AnmeldungId, auf, rang, kriterium,
                    auf ? (kriterium == "–" ? "aufgenommen: genug Plätze" : $"aufgenommen: {wert}") : $"Nachrückliste Platz {rang - plaetze}: {wert}"));
            }
        }

        return new(ergebnis, losNoetig, hinweise);
    }

    private static int Wert(Kriterium k, Bewerbung b) => k.Baustein switch
    {
        "Haertefall" => b.Haertefall ? 0 : 1,
        "Geschwister" => b.Geschwister is not null ? 0 : 1,
        "Schulweg" => b.SchulwegMeter is { } m && m <= (k.Parameter ?? 2000) ? 0 : 1,
        _ => 0,
    };

    private static string Beschreibung(Kriterium k, Bewerbung b) => k.Baustein switch
    {
        "Haertefall" => b.Haertefall ? "Härtefall" : "kein Härtefall",
        "Geschwister" => b.Geschwister is { } g ? $"Geschwisterkind {g}" : "kein Geschwisterkind an der Schule",
        "Schulweg" => b.SchulwegMeter is { } m ? $"Schulweg {m / 1000.0:0.0} km (Grenze {(k.Parameter ?? 2000) / 1000.0:0.0} km)" : "Schulweg unbekannt",
        _ => k.Baustein,
    };
}
