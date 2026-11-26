using System.Text.RegularExpressions;

namespace SchulPerfekt.Fachregeln;

/// <summary>Eine geänderte Stunde für die Monitoranzeige (Eingabe).</summary>
public sealed record Aenderungsstunde(int Stunde, TimeOnly Ende, string Klasse, int? Jahrgang, string Fach, string Raum, string Massnahme, bool Entfall, string? Statt,
    string? Durch);

/// <summary>Eine Zeile des Vertretungsplans auf dem Monitor: zusammengefasste Stunden („3.–4.“) oder der ganze Tag einer Klasse.</summary>
public sealed record Anzeigezeile(int StundeVon, int StundeBis, string Klasse, int? Jahrgang, string Fach, string Raum, string Massnahme, bool Entfall, string? Statt,
    string? Durch, bool GanzerTag)
{
    public string Stunden => GanzerTag ? "ganzer Tag" : StundeVon == StundeBis ? $"{StundeVon}." : $"{StundeVon}.–{StundeBis}.";
}

/// <summary>
/// Aufbereitung langer Vertretungspläne für Monitore (Klaus, 24.11.2026): vergangene Stunden ausblenden (10 Minuten nach Stundenende), gleiche
/// Änderungen aufeinanderfolgender Stunden zusammenfassen, eine Klasse mit lauter gleichen Änderungen als „ganzer Tag“, Sortierung nach Jahrgang und
/// Klasse statt nach Stunde. Reine Funktionen, damit sie testbar sind.
/// </summary>
public static partial class Vertretungsanzeige
{
    public static readonly TimeSpan Nachlauf = TimeSpan.FromMinutes(10);

    /// <summary>Ab so vielen gleichen Änderungen gilt eine Klasse als „ganzer Tag“ betroffen (sofern alle ihre Stunden gleich geändert sind).</summary>
    public const int GanzerTagAb = 4;

    public static IReadOnlyList<Anzeigezeile> Aufbereiten(IEnumerable<Aenderungsstunde> stunden, IReadOnlyDictionary<string, int> stundenJeKlasse, TimeOnly? jetzt)
    {
        var zeilen = new List<Anzeigezeile>();
        foreach (var klasse in stunden.GroupBy(s => s.Klasse))
        {
            var alle = klasse.OrderBy(s => s.Stunde).ToList();
            // ganzer Tag: alle Stunden der Klasse gleich geändert (z. B. Klassenfahrt, Wandertag); steht bis zum Ende der letzten Stunde
            if (alle.Count >= GanzerTagAb && alle.Count >= stundenJeKlasse.GetValueOrDefault(klasse.Key) && alle.Select(s => (s.Massnahme, s.Entfall)).Distinct().Count() == 1)
            {
                if (jetzt is not { } j0 || alle[^1].Ende.Add(Nachlauf) > j0)
                {
                    var e = alle[0];
                    zeilen.Add(new Anzeigezeile(alle[0].Stunde, alle[^1].Stunde, e.Klasse, e.Jahrgang, "", "", e.Massnahme, e.Entfall, null, null, true));
                }

                continue;
            }

            var liste = alle.Where(s => jetzt is not { } j || s.Ende.Add(Nachlauf) > j).ToList();
            Anzeigezeile? laufend = null;
            foreach (var s in liste)
            {
                if (laufend is not null && laufend.StundeBis + 1 == s.Stunde && laufend.Fach == s.Fach && laufend.Raum == s.Raum && laufend.Massnahme == s.Massnahme
                    && laufend.Statt == s.Statt && laufend.Durch == s.Durch)
                {
                    laufend = laufend with { StundeBis = s.Stunde };
                    continue;
                }

                if (laufend is not null)
                {
                    zeilen.Add(laufend);
                }

                laufend = new Anzeigezeile(s.Stunde, s.Stunde, s.Klasse, s.Jahrgang, s.Fach, s.Raum, s.Massnahme, s.Entfall, s.Statt, s.Durch, false);
            }

            if (laufend is not null)
            {
                zeilen.Add(laufend);
            }
        }

        return zeilen.OrderBy(z => z.Jahrgang ?? int.MaxValue).ThenBy(z => Klassenschluessel(z.Klasse)).ThenBy(z => z.StundeVon).ToList();
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex Zahl();

    /// <summary>Natürliche Sortierung („5a“ vor „10a“).</summary>
    public static string Klassenschluessel(string klasse) => Zahl().Replace(klasse, m => m.Value.PadLeft(4, '0'));

    /// <summary>Jahrgangsbereich einer Seite als Text, z. B. „Jahrgang 5–6“.</summary>
    public static string Bereich(IEnumerable<int?> jahrgaenge)
    {
        var j = jahrgaenge.Where(x => x is not null).Select(x => x!.Value).Distinct().Order().ToList();
        return j.Count == 0 ? "" : j.Count == 1 ? $"Jahrgang {j[0]}" : $"Jahrgang {j[0]}–{j[^1]}";
    }

    /// <summary>Seiten für den Monitor: Tageskopf, Jahrgangsköpfe beim Wechsel, je Seite höchstens <paramref name="zeilenJeSeite"/> Einträge.</summary>
    public static IReadOnlyList<Planseite> Blaettern(IReadOnlyList<(string Tag, IReadOnlyList<Anzeigezeile> Zeilen)> tage, int zeilenJeSeite)
    {
        var eintraege = new List<Planeintrag>();
        foreach (var (tag, zeilen) in tage)
        {
            eintraege.Add(new Planeintrag(tag, null, true));
            if (zeilen.Count == 0)
            {
                eintraege.Add(new Planeintrag(null, null, false));
                continue;
            }

            int? jg = -1;
            foreach (var z in zeilen)
            {
                if (z.Jahrgang != jg)
                {
                    jg = z.Jahrgang;
                    if (jg is { } j)
                    {
                        eintraege.Add(new Planeintrag($"Jahrgang {j}", null, false));
                    }
                }

                eintraege.Add(new Planeintrag(null, z, false));
            }
        }

        var je = Math.Max(4, zeilenJeSeite);
        // Seiten füllen; ein Kopf (Tag oder Jahrgang) steht nie allein am Seitenende, sondern wandert auf die nächste Seite
        var seiten = new List<List<Planeintrag>>();
        var aktuell = new List<Planeintrag>();
        foreach (var e in eintraege)
        {
            if (aktuell.Count == je || aktuell.Count == je - 1 && e.Kopf is not null)
            {
                seiten.Add(aktuell);
                aktuell = [];
            }

            aktuell.Add(e);
        }

        if (aktuell.Count > 0)
        {
            seiten.Add(aktuell);
        }

        if (seiten.Count == 0)
        {
            seiten.Add([]);
        }

        var bereiche = seiten.Select(p => Bereich(p.Where(e => e.Zeile is not null).Select(e => e.Zeile!.Jahrgang))).ToList();
        return seiten.Select((p, n) => new Planseite(p, bereiche[n],
            n + 1 < seiten.Count && bereiche[n + 1].Length > 0 ? $"weiter: {bereiche[n + 1]} auf Seite {n + 2}/{seiten.Count}" : null)).ToList();
    }
}

/// <summary>Eintrag einer Monitorseite: Kopf (Tag oder Jahrgang), Planzeile oder „keine Änderungen“ (beides null).</summary>
public sealed record Planeintrag(string? Kopf, Anzeigezeile? Zeile, bool Tageskopf);

public sealed record Planseite(IReadOnlyList<Planeintrag> Eintraege, string Bereich, string? Weiter);
