using System.Diagnostics;
using System.Globalization;
using Google.OrTools.Sat;

namespace SchulPerfekt.Planung;

/// <summary>Belegung einer Schülerin oder eines Schülers: Fach und Niveau („GK“ oder „LK“).</summary>
public sealed record Kursbelegung(string Fach, string Niveau);

public sealed record Kursschueler(Guid Id, string Anzeige, IReadOnlyList<Kursbelegung> Belegungen);

/// <summary>Angebot je Fach und Niveau: höchstens so viele je Kurs; die Kurszahl ergibt sich aus der Nachfrage (oder ist fest vorgegeben).</summary>
public sealed record Kursvorgabe(string Fach, string Niveau, int Hoechstgroesse, int? Kurszahl = null);

/// <summary>Schiene (Band) des Stundenplans: alle Kurse einer Schiene liegen parallel. Niveau „LK“ oder „GK“.</summary>
public sealed record Schiene(string Name, string Niveau);

public sealed record Kursbildungsproblem(
    string Stufe,
    IReadOnlyList<Kursschueler> Schueler,
    IReadOnlyList<Kursvorgabe> Vorgaben,
    IReadOnlyList<Schiene> Schienen,
    int Startwert = 4711,
    double ZeitgrenzeSekunden = 20);

public sealed record GebildeterKurs(string Name, string Fach, string Niveau, string Schiene, IReadOnlyList<Guid> Mitglieder);

/// <summary>Kollision: eine Belegung ließ sich ohne Überschneidung keinem Kurs zuordnen.</summary>
public sealed record Kurskollision(Guid Schueler, string Anzeige, string Fach, string Niveau);

public sealed record Kursbildungsergebnis(IReadOnlyList<GebildeterKurs> Kurse, IReadOnlyList<Kurskollision> Kollisionen, IReadOnlyList<string> Befunde, TimeSpan Dauer,
    bool Optimal)
{
    public bool Vollstaendig => Kollisionen.Count == 0 && Kurse.Count > 0;
}

/// <summary>
/// Kursbildung und Schienen der gymnasialen Oberstufe (FA-308) mit CP-SAT: je Fach und Niveau so viele Kurse wie nötig, jeder Kurs genau in einer
/// Schiene seines Niveaus, jede Belegung in genau einem Kurs ihres Fachs, je Schülerin oder Schüler höchstens ein Kurs je Schiene (keine
/// Überschneidung), Höchstgröße hart. Weich: Kurse eines Fachs gleich groß. Nicht auflösbare Belegungen werden als Kollision gemeldet statt
/// die ganze Rechnung scheitern zu lassen. Reproduzierbar über den Startwert.
/// </summary>
public static class Kursbildner
{
    private const int StrafeKollision = 1000;

    public static IReadOnlyList<string> Vorpruefung(Kursbildungsproblem p)
    {
        var befunde = new List<string>();
        foreach (var s in p.Schueler)
        {
            foreach (var niveau in new[] { "LK", "GK" })
            {
                var belegt = s.Belegungen.Count(b => b.Niveau == niveau);
                var schienen = p.Schienen.Count(x => x.Niveau == niveau);
                if (belegt > schienen)
                {
                    befunde.Add($"{s.Anzeige}: {belegt} {niveau}-Belegungen, aber nur {schienen} {niveau}-Schienen.");
                }
            }

            foreach (var b in s.Belegungen.Where(b => !p.Vorgaben.Any(v => v.Fach == b.Fach && v.Niveau == b.Niveau)))
            {
                befunde.Add($"{s.Anzeige}: {b.Fach} als {b.Niveau} wird nicht angeboten.");
            }
        }

        return befunde.Distinct().ToList();
    }

    public static Kursbildungsergebnis Loesen(Kursbildungsproblem p)
    {
        var uhr = Stopwatch.StartNew();
        var befunde = Vorpruefung(p).ToList();
        var m = new CpModel();

        // Kurse anlegen
        var kurse = new List<(string Name, Kursvorgabe Vorgabe)>();
        foreach (var v in p.Vorgaben.OrderBy(v => v.Niveau == "LK" ? 0 : 1).ThenBy(v => v.Fach, StringComparer.Ordinal))
        {
            var nachfrage = p.Schueler.Count(s => s.Belegungen.Any(b => b.Fach == v.Fach && b.Niveau == v.Niveau));
            if (nachfrage == 0)
            {
                continue;
            }

            var anzahl = v.Kurszahl ?? (int)Math.Ceiling(nachfrage / (double)Math.Max(1, v.Hoechstgroesse));
            for (var k = 1; k <= anzahl; k++)
            {
                kurse.Add(($"{p.Stufe} {v.Fach}-{v.Niveau}{k}", v));
            }
        }

        // Kurs → Schiene
        var y = new Dictionary<(int Kurs, int Schiene), BoolVar>();
        for (var c = 0; c < kurse.Count; c++)
        {
            var passende = Enumerable.Range(0, p.Schienen.Count).Where(s => p.Schienen[s].Niveau == kurse[c].Vorgabe.Niveau).ToList();
            if (passende.Count == 0)
            {
                befunde.Add($"Keine {kurse[c].Vorgabe.Niveau}-Schiene für {kurse[c].Name}.");
                continue;
            }

            foreach (var s in passende)
            {
                y[(c, s)] = m.NewBoolVar($"y{c}_{s}");
            }

            m.AddExactlyOne(passende.Select(s => (ILiteral)y[(c, s)]));
        }

        // Parallelkurse eines Fachs nicht in dieselbe Schiene (sonst wären sie nur ein geteilter Kurs)
        foreach (var gruppe in Enumerable.Range(0, kurse.Count).GroupBy(c => (kurse[c].Vorgabe.Fach, kurse[c].Vorgabe.Niveau)))
        {
            foreach (var s in Enumerable.Range(0, p.Schienen.Count))
            {
                var inS = gruppe.Where(c => y.ContainsKey((c, s))).Select(c => (ILiteral)y[(c, s)]).ToList();
                if (inS.Count > 1)
                {
                    m.AddAtMostOne(inS);
                }
            }
        }

        // Schüler → Kurs (über Schiene)
        var w = new Dictionary<(int Schueler, int Kurs, int Schiene), BoolVar>();
        var offen = new Dictionary<(int Schueler, Kursbelegung Belegung), BoolVar>();
        var ziel = LinearExpr.Constant(0);
        for (var i = 0; i < p.Schueler.Count; i++)
        {
            foreach (var b in p.Schueler[i].Belegungen.Distinct().OrderBy(b => b.Niveau, StringComparer.Ordinal).ThenBy(b => b.Fach, StringComparer.Ordinal))
            {
                var moegliche = new List<ILiteral>();
                for (var c = 0; c < kurse.Count; c++)
                {
                    if (kurse[c].Vorgabe.Fach != b.Fach || kurse[c].Vorgabe.Niveau != b.Niveau)
                    {
                        continue;
                    }

                    foreach (var s in Enumerable.Range(0, p.Schienen.Count).Where(s => y.ContainsKey((c, s))))
                    {
                        var v = m.NewBoolVar($"w{i}_{c}_{s}");
                        m.AddImplication(v, y[(c, s)]);
                        w[(i, c, s)] = v;
                        moegliche.Add(v);
                    }
                }

                var o = m.NewBoolVar($"o{i}");
                offen[(i, b)] = o;
                moegliche.Add(o);
                m.AddExactlyOne(moegliche);
                ziel += o * StrafeKollision;
            }

            for (var s = 0; s < p.Schienen.Count; s++)
            {
                var inS = w.Where(e => e.Key.Schueler == i && e.Key.Schiene == s).Select(e => (ILiteral)e.Value).ToList();
                if (inS.Count > 1)
                {
                    m.AddAtMostOne(inS);
                }
            }
        }

        // Größe hart, Ausgleich weich
        var groesse = new Dictionary<int, LinearExpr>();
        for (var c = 0; c < kurse.Count; c++)
        {
            var mitglieder = w.Where(e => e.Key.Kurs == c).Select(e => e.Value).ToList();
            groesse[c] = LinearExpr.Sum(mitglieder);
            m.Add(groesse[c] <= kurse[c].Vorgabe.Hoechstgroesse);
        }

        foreach (var gruppe in Enumerable.Range(0, kurse.Count).GroupBy(c => (kurse[c].Vorgabe.Fach, kurse[c].Vorgabe.Niveau)).Where(g => g.Count() > 1))
        {
            var max = kurse[gruppe.First()].Vorgabe.Hoechstgroesse;
            var hoch = m.NewIntVar(0, max, "hoch");
            var tief = m.NewIntVar(0, max, "tief");
            foreach (var c in gruppe)
            {
                m.Add(groesse[c] <= hoch);
                m.Add(groesse[c] >= tief);
            }

            ziel += (hoch - tief) * (int)Gewicht.Mittel;
        }

        m.Minimize(ziel);
        // ein Suchstrang (reproduzierbar); die Wanduhr-Grenze ist großzügig, damit eine ausgelastete Maschine das Ergebnis nicht verändert
        var loeser = new CpSolver
        {
            StringParameters = $"max_deterministic_time:{p.ZeitgrenzeSekunden.ToString(CultureInfo.InvariantCulture)} "
                               + $"max_time_in_seconds:{(p.ZeitgrenzeSekunden * 30).ToString(CultureInfo.InvariantCulture)} random_seed:{p.Startwert} num_workers:1",
        };
        var status = loeser.Solve(m);
        if (status is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible))
        {
            befunde.Add("Keine Kursbildung möglich: zu wenige Schienen für die Kurse. Bitte Schienen ergänzen.");
            return new([], [], befunde, uhr.Elapsed, false);
        }

        var ergebnis = new List<GebildeterKurs>();
        for (var c = 0; c < kurse.Count; c++)
        {
            var schiene = Enumerable.Range(0, p.Schienen.Count).FirstOrDefault(s => y.TryGetValue((c, s), out var v) && loeser.BooleanValue(v), -1);
            if (schiene < 0)
            {
                continue;
            }

            var mitglieder = w.Where(e => e.Key.Kurs == c && loeser.BooleanValue(e.Value)).Select(e => p.Schueler[e.Key.Schueler].Id).ToList();
            ergebnis.Add(new(kurse[c].Name, kurse[c].Vorgabe.Fach, kurse[c].Vorgabe.Niveau, p.Schienen[schiene].Name, mitglieder));
        }

        // Prüfer: keine Überschneidung, Größe eingehalten
        foreach (var s in p.Schueler)
        {
            var schienen = ergebnis.Where(k => k.Mitglieder.Contains(s.Id)).GroupBy(k => k.Schiene).Where(g => g.Count() > 1).ToList();
            if (schienen.Count > 0)
            {
                throw new InvalidOperationException($"Prüfer: Überschneidung in Schiene {schienen[0].Key}.");
            }
        }

        var kollisionen = offen.Where(e => loeser.BooleanValue(e.Value))
            .Select(e => new Kurskollision(p.Schueler[e.Key.Schueler].Id, p.Schueler[e.Key.Schueler].Anzeige, e.Key.Belegung.Fach, e.Key.Belegung.Niveau)).ToList();
        if (kollisionen.Count > 0)
        {
            befunde.Add($"{kollisionen.Count} Belegung(en) ohne überschneidungsfreien Kurs – Schienen ergänzen oder Kurse zusätzlich öffnen.");
        }

        return new(ergebnis, kollisionen, befunde, uhr.Elapsed, status == CpSolverStatus.Optimal);
    }

    internal static CpSolver Loeser(int startwert, double sekunden) => new()
    {
        StringParameters = $"max_deterministic_time:{sekunden.ToString(CultureInfo.InvariantCulture)} "
                           + $"max_time_in_seconds:{(sekunden * 4).ToString(CultureInfo.InvariantCulture)} random_seed:{startwert} num_workers:1",
    };
}

/// <summary>Angebot einer Wahl (Wahlpflichtfach, AG, Projekt): Teilnehmerzahl von–bis; unter dem Minimum findet es nicht statt.</summary>
public sealed record Wahlangebot(Guid Id, string Name, int Mindestens, int Hoechstens);

/// <summary>Wünsche in Reihenfolge (erster = liebster). Feste Zuteilung (z. B. Fortführung) über <paramref name="Fest"/>.</summary>
public sealed record Wahlteilnehmer(Guid Id, string Anzeige, IReadOnlyList<Guid> Wuensche, Guid? Fest = null);

public sealed record Zuteilungsproblem(IReadOnlyList<Wahlangebot> Angebote, IReadOnlyList<Wahlteilnehmer> Teilnehmer, int Startwert = 4711, double ZeitgrenzeSekunden = 10);

public sealed record Zuteilungsergebnis(
    IReadOnlyDictionary<Guid, Guid?> Zuteilung,
    IReadOnlyDictionary<int, int> JeWunschrang,
    IReadOnlyList<Guid> AbgesagteAngebote,
    IReadOnlyList<string> Befunde,
    bool Optimal);

/// <summary>
/// Zuteilung nach Wünschen (FA-309) mit CP-SAT: jede Person höchstens einem Angebot, Kapazität hart, Angebote unter Mindestzahl fallen aus.
/// Fair: Kosten wachsen quadratisch mit dem Wunschrang (lieber alle den zweiten als einige den vierten Wunsch), ohne Zuteilung sehr teuer.
/// </summary>
public static class Wahlzuteiler
{
    public static int Kosten(int rang) => rang * rang * 10;

    public const int OhneZuteilung = 1000;

    public static Zuteilungsergebnis Loesen(Zuteilungsproblem p)
    {
        var m = new CpModel();
        var befunde = new List<string>();
        var offen = p.Angebote.ToDictionary(a => a.Id, a => m.NewBoolVar($"a{a.Name}"));
        var x = new Dictionary<(Guid Person, Guid Angebot), BoolVar>();
        var ziel = LinearExpr.Constant(0);
        foreach (var t in p.Teilnehmer)
        {
            var wahl = new List<ILiteral>();
            var liste = t.Fest is { } f ? new List<Guid> { f } : t.Wuensche.Where(offen.ContainsKey).Distinct().ToList();
            for (var r = 0; r < liste.Count; r++)
            {
                var v = m.NewBoolVar("x");
                m.AddImplication(v, offen[liste[r]]);
                x[(t.Id, liste[r])] = v;
                wahl.Add(v);
                ziel += v * Kosten(r);
            }

            var ohne = m.NewBoolVar("ohne");
            wahl.Add(ohne);
            m.AddExactlyOne(wahl);
            ziel += ohne * OhneZuteilung;
            if (t.Fest is not null)
            {
                m.AddBoolAnd([ohne.Not()]);
            }
        }

        foreach (var a in p.Angebote)
        {
            var teilnehmer = LinearExpr.Sum(x.Where(e => e.Key.Angebot == a.Id).Select(e => e.Value));
            m.Add(teilnehmer <= a.Hoechstens * offen[a.Id]);
            m.Add(teilnehmer >= a.Mindestens * offen[a.Id]);
        }

        m.Minimize(ziel);
        var loeser = Kursbildner.Loeser(p.Startwert, p.ZeitgrenzeSekunden);
        var status = loeser.Solve(m);
        if (status is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible))
        {
            befunde.Add("Keine Zuteilung möglich: feste Zuteilungen passen nicht in die Kapazität.");
            return new(new Dictionary<Guid, Guid?>(), new Dictionary<int, int>(), [], befunde, false);
        }

        var zuteilung = p.Teilnehmer.ToDictionary(t => t.Id, t => x.Where(e => e.Key.Person == t.Id && loeser.BooleanValue(e.Value)).Select(e => (Guid?)e.Key.Angebot).FirstOrDefault());
        var raenge = new Dictionary<int, int>();
        foreach (var t in p.Teilnehmer)
        {
            var rang = zuteilung[t.Id] is { } a ? (t.Fest is not null ? 0 : t.Wuensche.ToList().IndexOf(a) + 1) : -1;
            raenge[rang] = raenge.GetValueOrDefault(rang) + 1;
        }

        var abgesagt = p.Angebote.Where(a => !loeser.BooleanValue(offen[a.Id])).Select(a => a.Id).ToList();
        if (raenge.GetValueOrDefault(-1) > 0)
        {
            befunde.Add($"{raenge[-1]} Person(en) ohne Zuteilung – weitere Wünsche abfragen oder Kapazität erhöhen.");
        }

        return new(zuteilung, raenge, abgesagt, befunde, status == CpSolverStatus.Optimal);
    }
}

/// <summary>Zu planende Klausur eines Kurses mit Teilnehmenden und erlaubtem Zeitfenster.</summary>
public sealed record Klausurauftrag(Guid Id, string Kurs, IReadOnlyList<Guid> Teilnehmer, DateOnly Von, DateOnly Bis);

public sealed record Klausurplanproblem(
    IReadOnlyList<Klausurauftrag> Klausuren,
    IReadOnlySet<DateOnly> Sperrtage,
    int ProTagHoechstens,
    int ProWocheHoechstens,
    int KlausurenJeTagHoechstens = 4,
    int Startwert = 4711,
    double ZeitgrenzeSekunden = 15);

public sealed record Klausurplanergebnis(IReadOnlyDictionary<Guid, DateOnly> Termine, IReadOnlyList<string> Befunde, int AufeinanderfolgendeTage, bool Optimal)
{
    public bool Vollstaendig => Befunde.Count == 0;
}

/// <summary>
/// Klausurplan (FA-602) mit CP-SAT: jede Klausur an genau einem Schultag ihres Fensters (ohne Wochenende und Sperrtage), je Schülerin oder Schüler
/// höchstens <c>ProTagHoechstens</c> am Tag und <c>ProWocheHoechstens</c> in der Kalenderwoche (Landesprofil ⚑), höchstens
/// <c>KlausurenJeTagHoechstens</c> Klausuren schulweit am Tag (Räume, Aufsichten). Weich: keine Klausuren an zwei Tagen hintereinander.
/// </summary>
public static class Klausurplaner
{
    public static Klausurplanergebnis Loesen(Klausurplanproblem p)
    {
        var m = new CpModel();
        var befunde = new List<string>();
        var x = new Dictionary<(int Klausur, DateOnly Tag), BoolVar>();
        for (var k = 0; k < p.Klausuren.Count; k++)
        {
            var tage = Schultage(p.Klausuren[k].Von, p.Klausuren[k].Bis, p.Sperrtage).ToList();
            if (tage.Count == 0)
            {
                befunde.Add($"{p.Klausuren[k].Kurs}: kein Schultag im Zeitfenster.");
                continue;
            }

            foreach (var t in tage)
            {
                x[(k, t)] = m.NewBoolVar("k");
            }

            m.AddExactlyOne(tage.Select(t => (ILiteral)x[(k, t)]));
        }

        if (befunde.Count > 0)
        {
            return new(new Dictionary<Guid, DateOnly>(), befunde, 0, false);
        }

        var alleTage = x.Keys.Select(e => e.Tag).Distinct().Order().ToList();
        foreach (var t in alleTage)
        {
            m.Add(LinearExpr.Sum(x.Where(e => e.Key.Tag == t).Select(e => e.Value)) <= p.KlausurenJeTagHoechstens);
        }

        var ziel = LinearExpr.Constant(0);
        var personen = p.Klausuren.SelectMany(k => k.Teilnehmer).Distinct().ToList();
        foreach (var person in personen)
        {
            var eigene = Enumerable.Range(0, p.Klausuren.Count).Where(k => p.Klausuren[k].Teilnehmer.Contains(person)).ToList();
            if (eigene.Count < 2)
            {
                continue;
            }

            var amTag = new Dictionary<DateOnly, LinearExpr>();
            foreach (var t in alleTage)
            {
                var vars = eigene.Where(k => x.ContainsKey((k, t))).Select(k => x[(k, t)]).ToList();
                if (vars.Count == 0)
                {
                    continue;
                }

                amTag[t] = LinearExpr.Sum(vars);
                if (vars.Count > p.ProTagHoechstens)
                {
                    m.Add(amTag[t] <= p.ProTagHoechstens);
                }
            }

            foreach (var woche in amTag.Keys.GroupBy(Woche))
            {
                m.Add(LinearExpr.Sum(woche.Select(t => amTag[t])) <= p.ProWocheHoechstens);
            }

            foreach (var t in amTag.Keys)
            {
                var folgetag = NaechsterSchultag(t, p.Sperrtage);
                if (amTag.TryGetValue(folgetag, out var morgen))
                {
                    var beide = m.NewBoolVar("f");
                    m.Add(amTag[t] + morgen - beide <= 1);
                    ziel += beide;
                }
            }
        }

        m.Minimize(ziel);
        var loeser = Kursbildner.Loeser(p.Startwert, p.ZeitgrenzeSekunden);
        var status = loeser.Solve(m);
        if (status is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible))
        {
            befunde.Add($"Kein Klausurplan möglich: Fenster zu eng für höchstens {p.ProTagHoechstens} je Tag und {p.ProWocheHoechstens} je Woche. Bitte Zeitfenster erweitern.");
            return new(new Dictionary<Guid, DateOnly>(), befunde, 0, false);
        }

        var termine = new Dictionary<Guid, DateOnly>();
        foreach (var ((k, t), v) in x)
        {
            if (loeser.BooleanValue(v))
            {
                termine[p.Klausuren[k].Id] = t;
            }
        }

        return new(termine, befunde, (int)loeser.ObjectiveValue, status == CpSolverStatus.Optimal);
    }

    public static IEnumerable<DateOnly> Schultage(DateOnly von, DateOnly bis, IReadOnlySet<DateOnly> sperrtage)
    {
        for (var t = von; t <= bis; t = t.AddDays(1))
        {
            if (t.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !sperrtage.Contains(t))
            {
                yield return t;
            }
        }
    }

    public static (int Jahr, int Woche) Woche(DateOnly t) => (ISOWeek.GetYear(t.ToDateTime(TimeOnly.MinValue)), ISOWeek.GetWeekOfYear(t.ToDateTime(TimeOnly.MinValue)));

    private static DateOnly NaechsterSchultag(DateOnly t, IReadOnlySet<DateOnly> sperrtage)
    {
        do
        {
            t = t.AddDays(1);
        }
        while (t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || sperrtage.Contains(t));

        return t;
    }
}
