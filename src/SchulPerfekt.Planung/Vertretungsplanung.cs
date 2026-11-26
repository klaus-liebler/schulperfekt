using System.Diagnostics;
using System.Globalization;
using Google.OrTools.Sat;

namespace SchulPerfekt.Planung;

public enum Massnahmeart
{
    Vertretung,
    Betreuung,
    Eva,
    Entfall,
}

/// <summary>Offener Fall: Stundeninstanz, die eine Maßnahme braucht (FK-06).</summary>
public sealed record Fall(
    Guid StundeninstanzId,
    DateOnly Datum,
    int Stunde,
    string Fach,
    IReadOnlyList<Guid> Lerngruppen,
    string Lerngruppentext,
    int? Jahrgang,
    Guid? AbwesendeLehrkraft,
    Massnahmeart? BisherigeArt = null,
    Guid? BisherigePerson = null);

/// <summary>Mögliche Vertretungsperson mit allem, was die Regeln brauchen (zur Laufzeit aus Stundenplan, Abwesenheiten, Lehrbefähigungen).</summary>
public sealed record Kandidat(
    Guid PersonId,
    string Kuerzel,
    bool Lehrkraft,
    IReadOnlySet<(DateOnly Tag, int Stunde)> Belegt,
    IReadOnlySet<(DateOnly Tag, int Stunde)> Abwesend,
    IReadOnlySet<string> Faecher,
    IReadOnlySet<Guid> Lerngruppen,
    IReadOnlySet<Guid> KlassenleitungVon,
    bool Teilzeit,
    int VertretungenDieseWoche);

public sealed record Vertretungsproblem(IReadOnlyList<Fall> Faelle, IReadOnlyList<Kandidat> Kandidaten, IReadOnlyList<Regelwerte> Regeln, int Startwert = 4711,
    double ZeitgrenzeSekunden = 30);

public sealed record Entscheidung(Guid StundeninstanzId, Massnahmeart Art, Guid? PersonId, string Begruendung, bool GeaendertGegenueberFreigabe);

public sealed record Planverletzung(Guid? RegelId, Guid? PersonId, Gewicht Gewicht, string Text);

public sealed record Vorschlag(IReadOnlyList<Entscheidung> Entscheidungen, IReadOnlyList<Planverletzung> Verletzungen, long Zielwert, TimeSpan Dauer, string Verfahren,
    bool Optimal);

/// <summary>Bewertung einer einzelnen Option für die Auswahlliste („frei, fachfremd, 3. Vertretung diese Woche“, FK-06 Schritt 5).</summary>
public sealed record Optionsbewertung(Massnahmeart Art, Guid? PersonId, bool Zulaessig, int Kosten, IReadOnlyList<string> Gruende);

/// <summary>
/// Vertretungsplanung als exaktes Zuordnungsproblem mit CP-SAT (FK-05, FK-06): je offenem Fall genau eine Maßnahme, niemand doppelt,
/// harte Regeln als Bedingungen, weiche Regeln als gewichtete Kosten. Entfall ist eine Maßnahme, keine Lücke (R4); wo die Schulregel
/// Entfall verbietet und kein Personal frei ist, wird er mit Höchstkosten und Verletzung gewählt, damit immer ein Ergebnis entsteht.
/// Ein unabhängiger Prüfer bestätigt jedes Ergebnis (R6), jede Entscheidung ist aus den Regeln begründet (FA-406).
/// </summary>
public static class Vertretungsloeser
{
    private const int Unzulaessig = 1_000_000;

    public static IReadOnlyList<Optionsbewertung> Optionen(Fall fall, Vertretungsproblem p)
    {
        var liste = new List<Optionsbewertung>();
        var bisJg = p.Regeln.Where(r => r.Baustein == "VertretungsartVorrang").Select(r => int.Parse(r.Wert("bisJahrgang") ?? "0", CultureInfo.InvariantCulture))
            .DefaultIfEmpty(0).Max();
        var geschuetzt = fall.Jahrgang is { } jg && jg <= bisJg;
        foreach (var k in p.Kandidaten)
        {
            liste.Add(Bewerten(fall, k, p));
        }

        var stab = Stabilitaet(fall, Massnahmeart.Eva, null, p);
        liste.Add(new(Massnahmeart.Eva, null, !geschuetzt, 120 + stab.Kosten,
            geschuetzt ? [$"eigenverantwortliches Arbeiten ausgeschlossen bis Jahrgang {bisJg}"] : ["eigenverantwortliches Arbeiten mit Aufgabe", .. stab.Gruende]));
        var stabE = Stabilitaet(fall, Massnahmeart.Entfall, null, p);
        liste.Add(new(Massnahmeart.Entfall, null, !geschuetzt, 200 + stabE.Kosten,
            geschuetzt ? [$"Schulregel: kein ersatzloser Entfall bis Jahrgang {bisJg}"] : ["ersatzloser Entfall", .. stabE.Gruende]));
        return liste;
    }

    private static (int Kosten, List<string> Gruende) Stabilitaet(Fall fall, Massnahmeart art, Guid? person, Vertretungsproblem p)
    {
        if (fall.BisherigeArt is null || !p.Regeln.Any(r => r.Baustein == "Stabilitaet"))
        {
            return (0, []);
        }

        return fall.BisherigeArt == art && fall.BisherigePerson == person ? (0, ["wie bisher freigegeben"]) : (50, ["ändert eine freigegebene Zuordnung"]);
    }

    private static Optionsbewertung Bewerten(Fall fall, Kandidat k, Vertretungsproblem p)
    {
        var gruende = new List<string>();
        var art = k.Lehrkraft ? Massnahmeart.Vertretung : Massnahmeart.Betreuung;
        if (k.PersonId == fall.AbwesendeLehrkraft || k.Abwesend.Contains((fall.Datum, fall.Stunde)))
        {
            return new(art, k.PersonId, false, Unzulaessig, ["abwesend"]);
        }

        if (k.Belegt.Contains((fall.Datum, fall.Stunde)))
        {
            return new(art, k.PersonId, false, Unzulaessig, [$"unterrichtet zur selben Zeit"]);
        }

        var kosten = k.Lehrkraft ? 10 : 30;
        gruende.Add("frei");
        var fachgleich = k.Faecher.Contains(fall.Fach);
        if (k.Lehrkraft && !fachgleich)
        {
            gruende.Add("fachfremd");
            if (p.Regeln.Any(r => r.Baustein == "FachgleichBevorzugt"))
            {
                kosten += 40;
            }
        }
        else if (fachgleich)
        {
            gruende.Add($"Fach {fall.Fach}");
        }

        var kennt = fall.Lerngruppen.Any(k.Lerngruppen.Contains);
        if (kennt)
        {
            gruende.Add($"unterrichtet {fall.Lerngruppentext}");
        }
        else if (p.Regeln.Any(r => r.Baustein == "LerngruppeKennt"))
        {
            kosten += 15;
        }

        if (fall.Lerngruppen.Any(k.KlassenleitungVon.Contains))
        {
            gruende.Add("Klassenleitung");
        }
        else if (p.Regeln.Any(r => r.Baustein == "KlassenleitungBevorzugt"))
        {
            kosten += 10;
        }

        if (k.Teilzeit && p.Regeln.Any(r => r.Baustein == "TeilzeitSchonen"))
        {
            kosten += 20;
            gruende.Add("Teilzeit");
        }

        kosten += 5 * k.VertretungenDieseWoche;
        if (k.VertretungenDieseWoche > 0)
        {
            gruende.Add($"bisher {k.VertretungenDieseWoche} Vertretung(en) diese Woche");
        }

        foreach (var r in p.Regeln.Where(r => r.PersonWert("person") == k.PersonId))
        {
            switch (r.Baustein)
            {
                case "UngernFach" when r.Wert("fach") == fall.Fach:
                    if (r.Haerte == Haerte.Hart)
                    {
                        return new(art, k.PersonId, false, Unzulaessig, [$"vertritt {fall.Fach} nicht ({r.Quelle})"]);
                    }

                    kosten += (int)r.Gewicht * 3;
                    gruende.Add($"ungern {fall.Fach} ({r.Quelle})");
                    break;
                case "NichtVerfuegbar" when Bausteinkatalog.Wochentage(r.Wert("tage")).Contains(fall.Datum.DayOfWeek)
                                            && fall.Stunde >= int.Parse(r.Wert("von")!, CultureInfo.InvariantCulture)
                                            && fall.Stunde <= int.Parse(r.Wert("bis")!, CultureInfo.InvariantCulture):
                    if (r.Haerte == Haerte.Hart)
                    {
                        return new(art, k.PersonId, false, Unzulaessig, [$"nicht verfügbar ({r.Quelle})"]);
                    }

                    kosten += (int)r.Gewicht * 4;
                    gruende.Add($"möglichst nicht verfügbar ({r.Quelle})");
                    break;
                case "KeineFreistundeErzeugen":
                    var tagStunden = k.Belegt.Where(b => b.Tag == fall.Datum).Select(b => b.Stunde).ToList();
                    if (tagStunden.Count > 0 && !tagStunden.Contains(fall.Stunde - 1) && !tagStunden.Contains(fall.Stunde + 1)
                        && (fall.Stunde < tagStunden.Min() - 1 || fall.Stunde > tagStunden.Max() + 1))
                    {
                        kosten += (int)r.Gewicht * 2;
                        gruende.Add("erzeugt eine Freistunde");
                    }

                    break;
            }
        }

        var stab = Stabilitaet(fall, art, k.PersonId, p);
        kosten += stab.Kosten;
        gruende.AddRange(stab.Gruende);
        return new(art, k.PersonId, true, kosten, gruende);
    }

    public static Vorschlag Loesen(Vertretungsproblem p)
    {
        var uhr = Stopwatch.StartNew();
        var modell = new CpModel();
        var optionen = p.Faelle.ToDictionary(f => f.StundeninstanzId, f => Optionen(f, p));
        var variablen = new Dictionary<(Guid Fall, int Option), BoolVar>();
        var ziel = new List<(BoolVar Var, long Kosten)>();
        var zusatz = new List<(IntVar Var, int Kosten)>();
        foreach (var f in p.Faelle)
        {
            var liste = optionen[f.StundeninstanzId];
            var zulaessige = Enumerable.Range(0, liste.Count).Where(i => liste[i].Zulaessig).ToList();
            // immer lösbar: ist nichts zulässig, darf Entfall bzw. Betreuung mit Höchstkosten gewählt werden (Verletzung wird gemeldet)
            var nutzbar = zulaessige.Count > 0 ? zulaessige : Enumerable.Range(0, liste.Count).Where(i => liste[i].Art == Massnahmeart.Entfall).ToList();
            var summe = new List<ILiteral>();
            foreach (var i in nutzbar)
            {
                var v = modell.NewBoolVar($"f{f.StundeninstanzId:N}_{i}");
                variablen[(f.StundeninstanzId, i)] = v;
                summe.Add(v);
                ziel.Add((v, liste[i].Zulaessig ? liste[i].Kosten : Unzulaessig));
            }

            modell.AddExactlyOne(summe);
        }

        // Niemand an zwei Orten zugleich (Grundbedingung im Prüfer und als Bedingung).
        foreach (var gruppe in variablen.Where(v => optionen[v.Key.Fall][v.Key.Option].PersonId is not null)
                     .GroupBy(v => (optionen[v.Key.Fall][v.Key.Option].PersonId, Zeit: p.Faelle.First(f => f.StundeninstanzId == v.Key.Fall) is var f ? (f.Datum, f.Stunde) : default)))
        {
            modell.AddAtMostOne(gruppe.Select(g => (ILiteral)g.Value));
        }

        // Höchstzahlen je Tag/Woche
        foreach (var r in p.Regeln.Where(r => r.Baustein is "HoechstensJeTag" or "HoechstensJeWoche"))
        {
            var person = r.PersonWert("person");
            var anzahl = int.Parse(r.Wert("anzahl")!, CultureInfo.InvariantCulture);
            var kandidat = p.Kandidaten.FirstOrDefault(k => k.PersonId == person);
            var vars = variablen.Where(v => optionen[v.Key.Fall][v.Key.Option].PersonId == person).ToList();
            if (kandidat is null || vars.Count == 0)
            {
                continue;
            }

            foreach (var tagGruppe in vars.GroupBy(v => r.Baustein == "HoechstensJeTag" ? p.Faelle.First(f => f.StundeninstanzId == v.Key.Fall).Datum : default))
            {
                var grenze = r.Baustein == "HoechstensJeWoche" ? Math.Max(0, anzahl - kandidat.VertretungenDieseWoche) : anzahl;
                var summe = LinearExpr.Sum(tagGruppe.Select(v => (LinearExpr)v.Value));
                if (r.Haerte == Haerte.Hart)
                {
                    modell.Add(summe <= grenze);
                }
                else
                {
                    var ueber = modell.NewIntVar(0, 100, $"ueber_{r.Id:N}");
                    modell.Add(summe - ueber <= grenze);
                    zusatz.Add((ueber, (int)r.Gewicht * 20));
                }
            }
        }

        var lin = LinearExpr.WeightedSum(ziel.Select(z => z.Var), ziel.Select(z => z.Kosten));
        foreach (var (v, k) in zusatz)
        {
            lin += v * k;
        }

        modell.Minimize(lin);
        var loeser = new CpSolver
        {
            StringParameters = $"max_time_in_seconds:{p.ZeitgrenzeSekunden.ToString(CultureInfo.InvariantCulture)} random_seed:{p.Startwert} num_workers:8",
        };
        var status = loeser.Solve(modell);
        if (status is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible))
        {
            throw new InvalidOperationException($"Der Löser fand keine Lösung ({status}).");
        }

        var entscheidungen = new List<Entscheidung>();
        var verletzungen = new List<Planverletzung>();
        foreach (var f in p.Faelle)
        {
            var liste = optionen[f.StundeninstanzId];
            var gewaehlt = variablen.Where(v => v.Key.Fall == f.StundeninstanzId && loeser.BooleanValue(v.Value)).Select(v => v.Key.Option).Single();
            var o = liste[gewaehlt];
            if (!o.Zulaessig)
            {
                verletzungen.Add(new(null, null, Gewicht.SehrHoch, $"{f.Lerngruppentext}, {f.Stunde}. Stunde: kein Personal frei – Entfall trotz Schulregel, bitte Aufsicht von Hand regeln"));
            }

            if (o.Gruende.Contains("ungern " + f.Fach, StringComparer.Ordinal) || o.Gruende.Any(g => g.StartsWith("ungern", StringComparison.Ordinal) || g.StartsWith("möglichst nicht", StringComparison.Ordinal)))
            {
                verletzungen.Add(new(p.Regeln.FirstOrDefault(r => r.PersonWert("person") == o.PersonId)?.Id, o.PersonId, Gewicht.Mittel, $"{Kuerzel(p, o.PersonId)}: {string.Join(", ", o.Gruende.Where(g => g.StartsWith("ungern", StringComparison.Ordinal) || g.StartsWith("möglichst", StringComparison.Ordinal)))}"));
            }

            if (o.Gruende.Contains("fachfremd"))
            {
                verletzungen.Add(new(null, o.PersonId, Gewicht.Gering, $"{f.Lerngruppentext} {f.Fach}: fachfremd durch {Kuerzel(p, o.PersonId)}"));
            }

            entscheidungen.Add(new(f.StundeninstanzId, o.Art, o.PersonId, Begruendung(f, o, liste, p), f.BisherigeArt is not null && (f.BisherigeArt != o.Art || f.BisherigePerson != o.PersonId)));
        }

        var vorschlag = new Vorschlag(entscheidungen, verletzungen, (long)loeser.ObjectiveValue, uhr.Elapsed, "CP-SAT (OR-Tools)", status == CpSolverStatus.Optimal);
        var befund = Pruefer.Pruefen(p, vorschlag);
        if (befund.Count > 0)
        {
            throw new InvalidOperationException("Der Prüfer hat das Ergebnis verworfen: " + string.Join("; ", befund));
        }

        return vorschlag;
    }

    private static string Kuerzel(Vertretungsproblem p, Guid? person) => p.Kandidaten.FirstOrDefault(k => k.PersonId == person)?.Kuerzel ?? "–";

    /// <summary>Begründung aus den Regeln: gewählte Alternative gegen die nächstbesten (FA-406); vertrauliche Regeln werden nicht genannt.</summary>
    private static string Begruendung(Fall f, Optionsbewertung gewaehlt, IReadOnlyList<Optionsbewertung> alle, Vertretungsproblem p)
    {
        string Text(Optionsbewertung o) => o.Art switch
        {
            Massnahmeart.Vertretung or Massnahmeart.Betreuung => $"{Kuerzel(p, o.PersonId)} ({string.Join(", ", o.Gruende)})",
            Massnahmeart.Eva => "EVA",
            _ => "Entfall",
        };
        var naechste = alle.Where(o => o != gewaehlt && o.Zulaessig).OrderBy(o => o.Kosten).Take(2).ToList();
        return naechste.Count == 0 ? $"{Text(gewaehlt)} – einzige zulässige Möglichkeit" : $"{Text(gewaehlt)} statt {string.Join(" und ", naechste.Select(Text))}";
    }
}

/// <summary>Unabhängiger Prüfer (FK-05 R6): Grundbedingungen und harte Regeln auf einem Ergebnis.</summary>
public static class Pruefer
{
    public static IReadOnlyList<string> Pruefen(Vertretungsproblem p, Vorschlag v)
    {
        var fehler = new List<string>();
        foreach (var f in p.Faelle)
        {
            var e = v.Entscheidungen.Where(x => x.StundeninstanzId == f.StundeninstanzId).ToList();
            if (e.Count != 1)
            {
                fehler.Add($"Fall {f.Lerngruppentext} {f.Stunde}. Std. hat {e.Count} Maßnahmen");
            }
        }

        foreach (var g in v.Entscheidungen.Where(e => e.PersonId is not null).GroupBy(e => (e.PersonId, p.Faelle.First(f => f.StundeninstanzId == e.StundeninstanzId) is var f ? (f.Datum, f.Stunde) : default)))
        {
            if (g.Count() > 1)
            {
                fehler.Add($"Person {g.Key.PersonId} zweimal zur selben Zeit");
            }
        }

        foreach (var e in v.Entscheidungen.Where(e => e.PersonId is not null))
        {
            var f = p.Faelle.First(x => x.StundeninstanzId == e.StundeninstanzId);
            var k = p.Kandidaten.First(x => x.PersonId == e.PersonId);
            if (k.Belegt.Contains((f.Datum, f.Stunde)) || k.Abwesend.Contains((f.Datum, f.Stunde)) || k.PersonId == f.AbwesendeLehrkraft)
            {
                fehler.Add($"{k.Kuerzel} ist {f.Stunde}. Std. nicht frei");
            }

            foreach (var r in p.Regeln.Where(r => r.Haerte == Haerte.Hart && r.PersonWert("person") == k.PersonId))
            {
                if (r.Baustein == "NichtVerfuegbar" && Bausteinkatalog.Wochentage(r.Wert("tage")).Contains(f.Datum.DayOfWeek)
                    && f.Stunde >= int.Parse(r.Wert("von")!, CultureInfo.InvariantCulture) && f.Stunde <= int.Parse(r.Wert("bis")!, CultureInfo.InvariantCulture))
                {
                    fehler.Add($"{k.Kuerzel} verletzt harte Regel NichtVerfuegbar");
                }
            }
        }

        return fehler;
    }
}
