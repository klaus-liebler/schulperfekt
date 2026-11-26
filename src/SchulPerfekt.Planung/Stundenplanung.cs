using System.Diagnostics;
using System.Globalization;
using Google.OrTools.Sat;

namespace SchulPerfekt.Planung;

/// <summary>
/// Ein Unterricht aus der Unterrichtsverteilung (FA-311): Wochenstunden, Lehrkräfte, betroffene Klassen (eine Lerngruppe aus mehreren Klassen
/// blockiert alle), Fach, Jahrgang, fester Raum (Fachraum) falls nötig, Kopplung (Religion/Ethik-Band: gleiche Kennung liegt zur selben Zeit).
/// </summary>
public sealed record Planunterricht(Guid Id, string Text, int Wochenstunden, IReadOnlyList<Guid> Lehrkraefte, IReadOnlyList<Guid> Klassen, string Fach, int? Jahrgang,
    Guid? Raum = null, string? Kopplung = null);

public sealed record Planperson(Guid Id, string Kuerzel);

public sealed record Planklasse(Guid Id, string Name);

/// <summary>Eingabe des Stundenplaners (UC-311, FA-316): Unterrichte, Tage, Stunden je Tag, Regeln aus dem Bausteinkatalog, Startwert.</summary>
public sealed record Stundenplanproblem(
    IReadOnlyList<Planunterricht> Unterrichte,
    IReadOnlyList<Planperson> Lehrkraefte,
    IReadOnlyList<Planklasse> Klassen,
    IReadOnlyList<DayOfWeek> Tage,
    int StundenJeTag,
    IReadOnlyList<Regelwerte> Regeln,
    int Startwert = 4711,
    double ZeitgrenzeSekunden = 20,
    /// <summary>Feste Zeiten (z. B. aus dem geltenden Plan übernommen oder von Hand gesetzt): Unterricht → (Tag, Stunde).</summary>
    IReadOnlyList<Planlage>? Fest = null,
    /// <summary>Klassen ohne Lücken im Tag als harte Bedingung (Grundschule, verlässliche Unterrichtszeit); sonst weiches Ziel.</summary>
    bool KlassenOhneLuecken = true,
    /// <summary>Räume mit Merkmalen und Nutzungszeiten (für Raumgruppen wie „Sporthalle“ und eingeschränkte Räume, z. B. städtische Hallen).</summary>
    IReadOnlyList<Planraum>? Raeume = null,
    /// <summary>Fächergruppen der Schule (z. B. „Hauptfächer“ → D, M), auf die Regeln verweisen können.</summary>
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Faechergruppen = null);

/// <summary>Lage einer Unterrichtsstunde; <see cref="Raum"/> ist der zugewiesene Raum aus einer Raumgruppe oder der feste Raum.</summary>
public sealed record Planlage(Guid UnterrichtId, DayOfWeek Tag, int Stunde, Guid? Raum = null);

/// <summary>Kennzahlen des Fairnessmodells (FA-313) je Lehrkraft.</summary>
public sealed record Lehrkraftkennzahl(Guid PersonId, string Kuerzel, int Stunden, int Springstunden, int Randstunden, int Unterrichtstage, int Wuensche, int WuenscheErfuellt);

/// <summary>Kennzahlen je Klasse: Lücken im Tag (sollen in der Grundschule nicht vorkommen), Stunden nach der 4. Stunde.</summary>
public sealed record Klassenkennzahl(Guid KlasseId, string Name, int Stunden, int Luecken, int SpaeteStunden);

public sealed record Stundenplanergebnis(
    bool Loesbar,
    IReadOnlyList<Planlage> Lagen,
    IReadOnlyList<Planverletzung> Verletzungen,
    IReadOnlyList<Lehrkraftkennzahl> Lehrkraefte,
    IReadOnlyList<Klassenkennzahl> Klassen,
    long Zielwert,
    bool Optimal,
    TimeSpan Dauer,
    string Verfahren,
    /// <summary>Bei Unlösbarkeit (FA-318): widersprüchliche Bedingungen in Klartext und Lockerungsvorschläge.</summary>
    IReadOnlyList<string> Widerspruch,
    IReadOnlyList<string> Lockerungen,
    IReadOnlyList<Raumkennzahl>? Raeume = null,
    IReadOnlyList<Regelstand>? Regeln = null);

/// <summary>
/// Stundenplaner (FA-306, FA-316 bis FA-319) mit CP-SAT: Jede Wochenstunde eines Unterrichts bekommt Tag und Stunde. Harte Grundbedingungen:
/// Wochenstunden erfüllt, keine Lehrkraft, Klasse oder kein fester Raum doppelt, höchstens eine Stunde je Unterricht und Tag (außer Doppelstunde,
/// dann nebeneinander). Regeln aus dem Bausteinkatalog wirken hart oder weich. Weiche Ziele: keine Lücken bei Klassen (Grundschule),
/// wenig Springstunden, früh beginnen. Deterministisch über Startwert und einen Rechenkern (FA-317); der Prüfer bestätigt jede harte Bedingung.
/// Bei Unlösbarkeit ermittelt der Löser über Annahmen eine widersprüchliche Teilmenge (FA-318).
/// </summary>
public static class Stundenplanloeser
{
    private const int GewichtLuecke = 200;
    private const int GewichtSpringstunde = 6;
    private const int GewichtLage = 1;
    private const int GewichtZweiteStunde = 15;
    private const int GewichtRaumwechsel = 2;

    private sealed record Annahme(BoolVar Literal, string Text, string? Lockerung);

    public static IReadOnlyList<string> Vorpruefung(Stundenplanproblem p)
    {
        var befunde = new List<string>();
        var plaetze = p.Tage.Count * p.StundenJeTag;
        foreach (var l in p.Lehrkraefte)
        {
            var stunden = p.Unterrichte.Where(u => u.Lehrkraefte.Contains(l.Id)).Sum(u => u.Wochenstunden);
            if (stunden > plaetze)
            {
                befunde.Add($"{l.Kuerzel}: {stunden} Wochenstunden, aber nur {plaetze} Zeitfenster.");
            }
        }

        foreach (var k in p.Klassen)
        {
            var stunden = p.Unterrichte.Where(u => u.Klassen.Contains(k.Id)).Sum(u => u.Wochenstunden);
            if (stunden > plaetze)
            {
                befunde.Add($"Klasse {k.Name}: {stunden} Wochenstunden, aber nur {plaetze} Zeitfenster.");
            }
        }

        foreach (var u in p.Unterrichte.Where(u => u.Wochenstunden > 2 * p.Tage.Count))
        {
            befunde.Add($"{u.Text}: {u.Wochenstunden} Stunden passen nicht auf {p.Tage.Count} Tage (höchstens zwei nebeneinander je Tag).");
        }

        // Raumgruppen: Bedarf je Merkmal gegen nutzbare Raumstunden (z. B. Sport gegen Hallenzeiten)
        foreach (var r in p.Regeln.Where(r => r.Baustein == "RaumMerkmal" && r.Haerte == Haerte.Hart))
        {
            var merkmal = r.Wert("merkmal") ?? "";
            var raeume = (p.Raeume ?? []).Where(x => x.Hat(merkmal)).ToList();
            var bedarf = p.Unterrichte.Where(u => Stundenplanregeln.Trifft(p, r, u)).Sum(u => u.Wochenstunden);
            var angebot = raeume.Sum(x => p.Tage.Sum(t => Enumerable.Range(1, p.StundenJeTag).Count(st => x.IstNutzbar(t, st))));
            if (bedarf > angebot)
            {
                befunde.Add($"{r.Wert("fach")}: {bedarf} Wochenstunden in Räumen mit Merkmal „{merkmal}“, aber nur {angebot} nutzbare Raumstunden"
                            + (raeume.Count == 0 ? " (kein Raum mit diesem Merkmal)." : $" ({string.Join("; ", raeume.Select(x => $"{x.Name}: {x.Zeiten ?? "immer"}"))})."));
            }
        }

        return befunde;
    }

    public static Stundenplanergebnis Loesen(Stundenplanproblem p)
    {
        var uhr = Stopwatch.StartNew();
        var m = new CpModel();
        var S = p.StundenJeTag;
        var x = new Dictionary<(Guid U, DayOfWeek T, int S), BoolVar>();
        foreach (var u in p.Unterrichte)
        {
            foreach (var t in p.Tage)
            {
                for (var s = 1; s <= S; s++)
                {
                    x[(u.Id, t, s)] = m.NewBoolVar($"x_{u.Id:N}_{(int)t}_{s}");
                }
            }
        }

        var annahmen = new List<Annahme>();
        BoolVar Annehmen(string text, string? lockerung)
        {
            var a = m.NewBoolVar($"a{annahmen.Count}");
            annahmen.Add(new(a, text, lockerung));
            return a;
        }

        LinearExpr Summe(IEnumerable<BoolVar> v) => LinearExpr.Sum(v.Select(b => (LinearExpr)b));
        var zielterme = new List<(LinearExpr Term, long Gewicht)>();

        // Wochenstunden je Unterricht
        foreach (var u in p.Unterrichte)
        {
            m.Add(Summe(p.Tage.SelectMany(t => Enumerable.Range(1, S).Select(s => x[(u.Id, t, s)]))) == u.Wochenstunden)
                .OnlyEnforceIf(Annehmen($"{u.Text}: {u.Wochenstunden} Wochenstunden laut Unterrichtsverteilung", "Wochenstunden verringern"));
        }

        // Doppelstunden: welche Unterrichte dürfen zwei Stunden am Tag haben (dann nebeneinander)
        var doppelRegeln = p.Regeln.Where(r => r.Baustein == "Doppelstunde").ToList();
        bool DarfDoppelt(Planunterricht u) => doppelRegeln.Any(r => Stundenplanregeln.Trifft(p, r, u));
        foreach (var u in p.Unterrichte)
        {
            foreach (var t in p.Tage)
            {
                // höchstens zwei Stunden je Tag und dann nebeneinander; ohne Doppelstunden-Regel ist die zweite Stunde ein weiches Ziel
                // (in der Grundschule hat die Klassenleitung oft mehr Deutschstunden als Wochentage)
                var tag = Enumerable.Range(1, S).Select(s => x[(u.Id, t, s)]).ToList();
                m.Add(Summe(tag) <= 2);
                if (!DarfDoppelt(u))
                {
                    var zweite = m.NewIntVar(0, 1, $"z_{u.Id:N}_{(int)t}");
                    m.Add(zweite >= Summe(tag) - 1);
                    zielterme.Add((zweite, GewichtZweiteStunde));
                }

                for (var s = 1; s <= S; s++)
                {
                    for (var s2 = s + 2; s2 <= S; s2++)
                    {
                        m.AddBoolOr([x[(u.Id, t, s)].Not(), x[(u.Id, t, s2)].Not()]);
                    }
                }
            }
        }

        // Räume: Raumgruppen (Baustein RaumMerkmal) wählen den konkreten Raum; feste Räume sind belegt; Nutzungszeiten gelten für beide
        var raeume = (p.Raeume ?? []).ToDictionary(r => r.Id);
        var raumAnnahmen = new Dictionary<Guid, BoolVar>();
        BoolVar RaumAnnahme(Planraum r) => raumAnnahmen.TryGetValue(r.Id, out var a) ? a
            : raumAnnahmen[r.Id] = Annehmen($"{r.Name} nur nutzbar: {r.Zeiten}", "weitere Nutzungszeiten beim Schulträger anfragen");
        var gruppe = new Dictionary<Guid, (Regelwerte Regel, List<Planraum> Raeume)>();
        foreach (var r in p.Regeln.Where(r => r.Baustein == "RaumMerkmal"))
        {
            var passend = raeume.Values.Where(x => x.Hat(r.Wert("merkmal") ?? "")).OrderBy(x => x.Name, StringComparer.Ordinal).ToList();
            foreach (var u in p.Unterrichte.Where(u => Stundenplanregeln.Trifft(p, r, u) && !gruppe.ContainsKey(u.Id)))
            {
                gruppe[u.Id] = (r, passend);
            }
        }

        var yr = new Dictionary<(Guid U, DayOfWeek T, int S, Guid R), BoolVar>();
        var raumBelegt = new Dictionary<(Guid R, DayOfWeek T, int S), List<BoolVar>>();
        void Belegen(Guid raum, DayOfWeek t, int s, BoolVar v)
        {
            if (!raumBelegt.TryGetValue((raum, t, s), out var l))
            {
                raumBelegt[(raum, t, s)] = l = [];
            }

            l.Add(v);
        }

        foreach (var u in p.Unterrichte)
        {
            foreach (var t in p.Tage)
            {
                for (var s = 1; s <= S; s++)
                {
                    if (gruppe.TryGetValue(u.Id, out var g))
                    {
                        foreach (var r in g.Raeume)
                        {
                            var v = m.NewBoolVar($"y_{u.Id:N}_{(int)t}_{s}_{r.Id:N}");
                            yr[(u.Id, t, s, r.Id)] = v;
                            Belegen(r.Id, t, s, v);
                            if (!r.IstNutzbar(t, s))
                            {
                                m.Add(v == 0).OnlyEnforceIf(RaumAnnahme(r));
                            }
                        }
                    }
                    else if (u.Raum is { } fest)
                    {
                        Belegen(fest, t, s, x[(u.Id, t, s)]);
                        if (raeume.TryGetValue(fest, out var r) && !r.IstNutzbar(t, s))
                        {
                            m.Add(x[(u.Id, t, s)] == 0).OnlyEnforceIf(RaumAnnahme(r));
                        }
                    }
                }
            }
        }

        foreach (var liste in raumBelegt.Values.Where(l => l.Count > 1))
        {
            m.AddAtMostOne(liste);
        }

        var raumgruppenVerletzung = new Dictionary<Guid, List<IntVar>>();
        foreach (var (uid, g) in gruppe)
        {
            var u = p.Unterrichte.First(x => x.Id == uid);
            var text = Bausteinkatalog.Klartext("RaumMerkmal", g.Regel.Parameter, g.Regel.Haerte);
            var annahme = g.Regel.Haerte == Haerte.Hart ? Annehmen(text, "als weiches Ziel behandeln") : null;
            foreach (var t in p.Tage)
            {
                var tagesraeume = new Dictionary<Guid, BoolVar>();
                for (var s = 1; s <= S; s++)
                {
                    var ys = g.Raeume.Select(r => yr[(uid, t, s, r.Id)]).ToList();
                    m.Add(Summe(ys) <= x[(uid, t, s)]);
                    if (annahme is not null)
                    {
                        m.Add(Summe(ys) >= x[(uid, t, s)]).OnlyEnforceIf(annahme);
                    }
                    else
                    {
                        var ohne = m.NewIntVar(0, 1, $"oh_{uid:N}_{(int)t}_{s}");
                        m.Add(ohne >= x[(uid, t, s)] - Summe(ys));
                        if (!raumgruppenVerletzung.TryGetValue(g.Regel.Id, out var l))
                        {
                            raumgruppenVerletzung[g.Regel.Id] = l = [];
                        }

                        l.Add(ohne);
                    }

                    // möglichst derselbe Raum am Tag (Doppelstunde nicht über zwei Hallen verteilen)
                    foreach (var r in g.Raeume)
                    {
                        if (!tagesraeume.TryGetValue(r.Id, out var w))
                        {
                            tagesraeume[r.Id] = w = m.NewBoolVar($"w_{uid:N}_{(int)t}_{r.Id:N}");
                            zielterme.Add((w, GewichtRaumwechsel));
                        }

                        m.AddImplication(yr[(uid, t, s, r.Id)], w);
                    }
                }
            }
        }

        // Konflikte: Lehrkraft, Klasse
        foreach (var t in p.Tage)
        {
            for (var s = 1; s <= S; s++)
            {
                foreach (var l in p.Lehrkraefte)
                {
                    var liste = p.Unterrichte.Where(u => u.Lehrkraefte.Contains(l.Id)).Select(u => x[(u.Id, t, s)]).ToList();
                    if (liste.Count > 1)
                    {
                        m.AddAtMostOne(liste);
                    }
                }

                foreach (var k in p.Klassen)
                {
                    // gekoppelte Unterrichte teilen sich die Klasse: je Kopplung zählt einer
                    var liste = Vertreter(p.Unterrichte.Where(u => u.Klassen.Contains(k.Id))).Select(u => x[(u.Id, t, s)]).ToList();
                    if (liste.Count > 1)
                    {
                        m.AddAtMostOne(liste);
                    }
                }
            }
        }

        // Kopplungen: gleiche Lage für alle Unterrichte eines Bands
        foreach (var band in p.Unterrichte.Where(u => u.Kopplung is not null).GroupBy(u => u.Kopplung))
        {
            var erste = band.First();
            foreach (var u in band.Skip(1))
            {
                var a = Annehmen($"Kopplung {band.Key}: {erste.Text} und {u.Text} zur selben Zeit", "Kopplung lösen");
                foreach (var t in p.Tage)
                {
                    for (var s = 1; s <= S; s++)
                    {
                        m.Add(x[(u.Id, t, s)] == x[(erste.Id, t, s)]).OnlyEnforceIf(a);
                    }
                }
            }
        }

        // feste Lagen
        foreach (var f in p.Fest ?? [])
        {
            if (x.TryGetValue((f.UnterrichtId, f.Tag, f.Stunde), out var v))
            {
                var u = p.Unterrichte.First(u => u.Id == f.UnterrichtId);
                m.Add(v == 1).OnlyEnforceIf(Annehmen($"{u.Text}: fest am {Tagname(f.Tag)} in der {f.Stunde}. Stunde", "feste Lage lösen"));
            }
        }

        var kuerzel = p.Lehrkraefte.ToDictionary(l => l.Id, l => l.Kuerzel);
        var verletzungsVars = new List<(IntVar Var, Regelwerte Regel, Guid? Person, string Text)>();
        foreach (var (regel, liste) in raumgruppenVerletzung)
        {
            var r = p.Regeln.First(x => x.Id == regel);
            var v = m.NewIntVar(0, liste.Count, $"rg_{regel:N}");
            m.Add(v == LinearExpr.Sum(liste));
            verletzungsVars.Add((v, r, null, Bausteinkatalog.Klartext(r.Baustein, r.Parameter, r.Haerte)));
        }

        // Hart: Verletzung = 0 unter einer Annahme (erklärbar bei Unlösbarkeit); weich: Verletzung kostet nach Gewicht
        void Bedingung(Regelwerte r, string text, LinearExpr verletzung, long hoechstens, string lockerung)
        {
            if (r.Haerte == Haerte.Hart)
            {
                m.Add(verletzung <= 0).OnlyEnforceIf(Annehmen(text, lockerung));
            }
            else
            {
                var v = m.NewIntVar(0, Math.Max(1, hoechstens), $"v_{r.Id:N}_{verletzungsVars.Count}");
                m.Add(v >= verletzung);
                verletzungsVars.Add((v, r, null, text));
            }
        }

        // je Klasse und Fach: Tag mit Unterricht (für „täglich“ und „nicht an Folgetagen“)
        var tagBelegt = new Dictionary<(Guid K, string F, DayOfWeek T), BoolVar>();
        BoolVar TagBelegt(Planklasse k, string fach, IReadOnlyList<Planunterricht> us, DayOfWeek t)
        {
            if (tagBelegt.TryGetValue((k.Id, fach, t), out var d))
            {
                return d;
            }

            var xs = us.SelectMany(u => Enumerable.Range(1, S).Select(s => x[(u.Id, t, s)])).ToList();
            d = m.NewBoolVar($"tb_{k.Id:N}_{fach}_{(int)t}");
            m.AddMaxEquality(d, xs);
            return tagBelegt[(k.Id, fach, t)] = d;
        }

        IEnumerable<(Planklasse K, string Fach, List<Planunterricht> U)> JeKlasseUndFach(Regelwerte r) =>
            p.Klassen.SelectMany(k => Vertreter(p.Unterrichte.Where(u => u.Klassen.Contains(k.Id) && Stundenplanregeln.Trifft(p, r, u)))
                .GroupBy(u => u.Fach).Select(g => (k, g.Key, g.ToList())));

        // Regeln aus dem Bausteinkatalog
        foreach (var r in p.Regeln)
        {
            switch (r.Baustein)
            {
                case "NichtVerfuegbar":
                case "FreierTag":
                {
                    if (r.PersonWert("person") is not { } person)
                    {
                        break;
                    }

                    var tage = Bausteinkatalog.Wochentage(r.Wert("tage"));
                    var von = r.Baustein == "FreierTag" ? 1 : Zahl(r.Wert("von"), 1);
                    var bis = r.Baustein == "FreierTag" ? S : Zahl(r.Wert("bis"), S);
                    var belegt = p.Unterrichte.Where(u => u.Lehrkraefte.Contains(person))
                        .SelectMany(u => tage.Where(p.Tage.Contains).SelectMany(t => Enumerable.Range(Math.Max(1, von), Math.Max(0, Math.Min(S, bis) - Math.Max(1, von) + 1))
                            .Select(s => x[(u.Id, t, s)]))).ToList();
                    if (belegt.Count == 0)
                    {
                        break;
                    }

                    var text = Bausteinkatalog.Klartext(r.Baustein, r.Parameter, r.Haerte, id => kuerzel.GetValueOrDefault(id, "?"));
                    if (r.Haerte == Haerte.Hart)
                    {
                        m.Add(Summe(belegt) == 0).OnlyEnforceIf(Annehmen(text, "als weichen Wunsch behandeln"));
                    }
                    else
                    {
                        var v = m.NewIntVar(0, belegt.Count, $"v_{r.Id:N}");
                        m.Add(v == Summe(belegt));
                        verletzungsVars.Add((v, r, person, text));
                    }

                    break;
                }

                case "NichtInRandstunde":
                case "NichtNachStunde":
                case "NichtInStunden":
                {
                    var verboten = Stundenplanregeln.VerboteneStunden(r, S).Where(s => s >= 1 && s <= S).ToList();
                    var belegt = p.Unterrichte.Where(u => Stundenplanregeln.Trifft(p, r, u))
                        .SelectMany(u => p.Tage.SelectMany(t => verboten.Select(s => x[(u.Id, t, s)]))).ToList();
                    if (belegt.Count == 0)
                    {
                        break;
                    }

                    var text = Bausteinkatalog.Klartext(r.Baustein, r.Parameter, r.Haerte);
                    if (r.Haerte == Haerte.Hart)
                    {
                        m.Add(Summe(belegt) == 0).OnlyEnforceIf(Annehmen(text, "als weiches Ziel behandeln"));
                    }
                    else
                    {
                        var v = m.NewIntVar(0, belegt.Count, $"v_{r.Id:N}");
                        m.Add(v == Summe(belegt));
                        verletzungsVars.Add((v, r, null, text));
                    }

                    break;
                }

                case "Doppelstunde":
                {
                    // Mindestanzahl Doppelstunden je Unterricht des Fachs (Paar = zwei nebeneinanderliegende Stunden am selben Tag); „alle“ = Wochenstunden / 2
                    foreach (var u in p.Unterrichte.Where(u => Stundenplanregeln.Trifft(p, r, u) && u.Wochenstunden >= 2))
                    {
                        var paare = new List<BoolVar>();
                        foreach (var t in p.Tage)
                        {
                            for (var s = 1; s < S; s++)
                            {
                                var paar = m.NewBoolVar($"d_{u.Id:N}_{(int)t}_{s}");
                                m.AddImplication(paar, x[(u.Id, t, s)]);
                                m.AddImplication(paar, x[(u.Id, t, s + 1)]);
                                m.AddBoolOr([x[(u.Id, t, s)].Not(), x[(u.Id, t, s + 1)].Not(), paar]);
                                paare.Add(paar);
                            }
                        }

                        var soll = Stundenplanregeln.Doppelstunden(r, u);
                        var text = r.Wert("anzahl")?.Trim() == "alle" ? $"{u.Text}: immer als Doppelstunde ({soll} je Woche)" : $"{u.Text}: {soll} Doppelstunde(n)";
                        if (r.Haerte == Haerte.Hart)
                        {
                            m.Add(Summe(paare) >= soll).OnlyEnforceIf(Annehmen(text, "Doppelstunde als weiches Ziel"));
                        }
                        else
                        {
                            var fehlt = m.NewIntVar(0, soll, $"df_{u.Id:N}");
                            m.Add(Summe(paare) + fehlt >= soll);
                            verletzungsVars.Add((fehlt, r, null, text));
                        }
                    }

                    break;
                }

                case "FachTaeglich":
                    foreach (var (k, fach, us) in JeKlasseUndFach(r))
                    {
                        var soll = Math.Min(us.Sum(u => u.Wochenstunden), p.Tage.Count);
                        var tage = p.Tage.Select(t => TagBelegt(k, fach, us, t)).ToList();
                        Bedingung(r, $"{k.Name} {fach}: an {soll} Tagen", soll - Summe(tage), soll, "als weiches Ziel behandeln");
                    }

                    break;
                case "NichtAnFolgetagen":
                    foreach (var (k, fach, us) in JeKlasseUndFach(r))
                    {
                        foreach (var (a, b) in Stundenplanregeln.Folgetage(p.Tage))
                        {
                            var beide = m.NewBoolVar($"ft_{r.Id:N}_{k.Id:N}_{fach}_{(int)a}");
                            m.Add(beide >= TagBelegt(k, fach, us, a) + TagBelegt(k, fach, us, b) - 1);
                            Bedingung(r, $"{k.Name} {fach}: nicht {Tagname(a)} und {Tagname(b)}", beide, 1, "als weiches Ziel behandeln");
                        }
                    }

                    break;
                case "FachHoechstensJeTag":
                {
                    var n = Zahl(r.Wert("anzahl"), 2);
                    foreach (var (k, fach, us) in JeKlasseUndFach(r))
                    {
                        foreach (var t in p.Tage)
                        {
                            var stunden = us.SelectMany(u => Enumerable.Range(1, S).Select(s => x[(u.Id, t, s)])).ToList();
                            if (stunden.Count > n)
                            {
                                Bedingung(r, $"{k.Name} {fach}: höchstens {n} am {Tagname(t)}", Summe(stunden) - n, stunden.Count, "als weiches Ziel behandeln");
                            }
                        }
                    }

                    break;
                }

                case "NichtHintereinander":
                {
                    var text = Bausteinkatalog.Klartext(r.Baustein, r.Parameter, r.Haerte);
                    var annahme = r.Haerte == Haerte.Hart ? Annehmen(text, "als weiches Ziel behandeln") : null;
                    var folgen = new List<BoolVar>();
                    foreach (var k in p.Klassen)
                    {
                        var us = Vertreter(p.Unterrichte.Where(u => u.Klassen.Contains(k.Id) && Stundenplanregeln.Trifft(p, r, u))).ToList();
                        foreach (var a in us)
                        {
                            foreach (var b in us.Where(b => !string.Equals(a.Fach, b.Fach, StringComparison.OrdinalIgnoreCase)))
                            {
                                foreach (var t in p.Tage)
                                {
                                    for (var s = 1; s < S; s++)
                                    {
                                        if (annahme is not null)
                                        {
                                            m.AddBoolOr([x[(a.Id, t, s)].Not(), x[(b.Id, t, s + 1)].Not()]).OnlyEnforceIf(annahme);
                                        }
                                        else
                                        {
                                            var f = m.NewBoolVar($"nh_{a.Id:N}_{b.Id:N}_{(int)t}_{s}");
                                            m.Add(f >= x[(a.Id, t, s)] + x[(b.Id, t, s + 1)] - 1);
                                            folgen.Add(f);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    if (folgen.Count > 0)
                    {
                        var v = m.NewIntVar(0, folgen.Count, $"nhv_{r.Id:N}");
                        m.Add(v == Summe(folgen));
                        verletzungsVars.Add((v, r, null, text));
                    }

                    break;
                }
            }
        }

        // Tagesform: Lücken (Klassen) und Springstunden (Lehrkräfte) – ein Block je Tag
        IntVar Bloecke(IReadOnlyList<Guid> unterrichte, DayOfWeek t, string name)
        {
            var y = new List<LinearExpr>();
            for (var s = 1; s <= S; s++)
            {
                y.Add(Summe(unterrichte.Select(u => x[(u, t, s)])));
            }

            var starts = new List<BoolVar>();
            for (var s = 0; s < S; s++)
            {
                var b = m.NewBoolVar($"b_{name}_{(int)t}_{s}");
                m.Add(b >= y[s] - (s == 0 ? LinearExpr.Constant(0) : y[s - 1]));
                starts.Add(b);
            }

            var anzahl = m.NewIntVar(0, S, $"bl_{name}_{(int)t}");
            m.Add(anzahl == Summe(starts));
            return anzahl;
        }

        var springGrenzen = p.Regeln.Where(r => r.Baustein == "HoechstensSpringstunden" && r.PersonWert("person") is not null)
            .ToDictionary(r => r.PersonWert("person")!.Value, r => r);
        foreach (var k in p.Klassen)
        {
            var us = Vertreter(p.Unterrichte.Where(u => u.Klassen.Contains(k.Id))).Select(u => u.Id).ToList();
            foreach (var t in p.Tage)
            {
                // ein Block = keine Lücke; jeder weitere Block ist eine Lücke
                var bl = Bloecke(us, t, $"k{k.Id:N}");
                if (p.KlassenOhneLuecken)
                {
                    m.Add(bl <= 1).OnlyEnforceIf(Annehmen($"Klasse {k.Name}: keine Lücken am {Tagname(t)}", "Lücken bei Klassen zulassen"));
                }
                else
                {
                    var luecke = m.NewIntVar(0, S, $"lk_{k.Id:N}_{(int)t}");
                    m.Add(luecke >= bl - 1);
                    zielterme.Add((luecke, GewichtLuecke));
                }
                for (var s = 1; s <= S; s++)
                {
                    zielterme.Add((Summe(us.Select(u => x[(u, t, s)])) * s, GewichtLage));
                }
            }
        }

        var springVars = new Dictionary<(Guid, DayOfWeek), IntVar>();
        foreach (var l in p.Lehrkraefte)
        {
            var us = p.Unterrichte.Where(u => u.Lehrkraefte.Contains(l.Id)).Select(u => u.Id).ToList();
            if (us.Count == 0)
            {
                continue;
            }

            foreach (var t in p.Tage)
            {
                // Springstunden = Spanne − Stunden; Spanne über erste und letzte belegte Stunde
                var y = Enumerable.Range(1, S).Select(s => Summe(us.Select(u => x[(u, t, s)]))).ToList();
                var belegt = Enumerable.Range(0, S).Select(i => { var b = m.NewBoolVar($"y_{l.Id:N}_{(int)t}_{i}"); m.Add(b == y[i]); return b; }).ToList();
                var irgend = m.NewBoolVar($"i_{l.Id:N}_{(int)t}");
                m.AddMaxEquality(irgend, belegt);
                var erste = m.NewIntVar(1, S, $"e_{l.Id:N}_{(int)t}");
                var letzte = m.NewIntVar(1, S, $"l_{l.Id:N}_{(int)t}");
                for (var i = 0; i < S; i++)
                {
                    m.Add(erste <= i + 1).OnlyEnforceIf(belegt[i]);
                    m.Add(letzte >= i + 1).OnlyEnforceIf(belegt[i]);
                }

                var spring = m.NewIntVar(0, S, $"sp_{l.Id:N}_{(int)t}");
                m.Add(spring >= letzte - erste + 1 - Summe(belegt) - S * (1 - (LinearExpr)irgend));
                springVars[(l.Id, t)] = spring;
                zielterme.Add((spring, GewichtSpringstunde));
                if (springGrenzen.TryGetValue(l.Id, out var r))
                {
                    var grenze = Zahl(r.Wert("anzahl"), 1);
                    var text = Bausteinkatalog.Klartext(r.Baustein, r.Parameter, r.Haerte, id => kuerzel.GetValueOrDefault(id, "?"));
                    if (r.Haerte == Haerte.Hart)
                    {
                        m.Add(spring <= grenze).OnlyEnforceIf(Annehmen($"{text} ({Tagname(t)})", "als weichen Wunsch behandeln"));
                    }
                    else
                    {
                        var ueber = m.NewIntVar(0, S, $"spu_{l.Id:N}_{(int)t}");
                        m.Add(spring - ueber <= grenze);
                        verletzungsVars.Add((ueber, r, l.Id, $"{text} ({Tagname(t)})"));
                    }
                }
            }
        }

        LinearExpr ziel = LinearExpr.Constant(0);
        foreach (var (term, g) in zielterme)
        {
            ziel += term * g;
        }

        foreach (var (v, r, _, _) in verletzungsVars)
        {
            ziel += v * ((int)r.Gewicht * 40);
        }

        m.Minimize(ziel);
        m.AddAssumptions(annahmen.Select(a => (ILiteral)a.Literal));
        // reproduzierbar (FA-317): verschränkte Suche mit festem Startwert und deterministischer Zeitgrenze; die Wanduhr ist nur Notbremse
        var loeser = new CpSolver
        {
            StringParameters = string.Create(CultureInfo.InvariantCulture,
                $"max_deterministic_time:{p.ZeitgrenzeSekunden} max_time_in_seconds:{p.ZeitgrenzeSekunden * 4} random_seed:{p.Startwert} num_workers:8 interleave_search:true"),
        };
        var status = loeser.Solve(m);
        if (status is not (CpSolverStatus.Optimal or CpSolverStatus.Feasible))
        {
            var kern = status == CpSolverStatus.Infeasible
                ? loeser.SufficientAssumptionsForInfeasibility().Select(i => annahmen.FirstOrDefault(a => a.Literal.GetIndex() == i)).Where(a => a is not null).Select(a => a!).ToList()
                : [];
            var widerspruch = kern.Count > 0 ? kern.Select(a => a.Text).Distinct().ToList()
                : [status == CpSolverStatus.Infeasible ? "Die Grundbedingungen widersprechen sich (Wochenstunden und Zeitfenster)." : "Keine Lösung in der Zeitgrenze – Zeitgrenze erhöhen oder Regeln lockern."];
            var lockerungen = kern.Where(a => a.Lockerung is not null).Select(a => $"{a.Text} → {a.Lockerung}").Distinct().ToList();
            return new(false, [], [], [], [], 0, false, uhr.Elapsed, "CP-SAT (OR-Tools)", widerspruch.Concat(Vorpruefung(p)).Distinct().ToList(), lockerungen);
        }

        var feste = p.Unterrichte.ToDictionary(u => u.Id, u => gruppe.ContainsKey(u.Id) ? null : u.Raum);
        Guid? RaumVon(Guid u, DayOfWeek t, int s) => gruppe.TryGetValue(u, out var g)
            ? g.Raeume.Where(r => loeser.BooleanValue(yr[(u, t, s, r.Id)])).Select(r => (Guid?)r.Id).FirstOrDefault()
            : feste[u];
        var lagen = x.Where(kv => loeser.BooleanValue(kv.Value)).Select(kv => new Planlage(kv.Key.U, kv.Key.T, kv.Key.S, RaumVon(kv.Key.U, kv.Key.T, kv.Key.S)))
            .OrderBy(l => l.Tag).ThenBy(l => l.Stunde).ThenBy(l => l.UnterrichtId).ToList();
        var verletzungen = verletzungsVars.Where(v => loeser.Value(v.Var) > 0)
            .Select(v => new Planverletzung(v.Regel.Id, v.Person, v.Regel.Gewicht, v.Regel.Vertraulich ? "vertrauliche Regel nicht erfüllt" : $"{v.Text} – nicht erfüllt"))
            .ToList();
        var befund = Stundenplanpruefer.Pruefen(p, lagen);
        if (befund.Count > 0)
        {
            throw new InvalidOperationException("Der Prüfer hat den Plan verworfen: " + string.Join("; ", befund));
        }

        var (lk, kl) = Kennzahlen(p, lagen);
        return new(true, lagen, verletzungen, lk, kl, (long)loeser.ObjectiveValue, status == CpSolverStatus.Optimal, uhr.Elapsed, "CP-SAT (OR-Tools)", [], [],
            Raumbericht(p, lagen), Regelbericht(p, lagen));
    }

    /// <summary>Belegung der Räume mit Merkmal oder Nutzungszeiten (Bericht); zur Laufzeit aus den Lagen berechnet.</summary>
    public static IReadOnlyList<Raumkennzahl> Raumbericht(Stundenplanproblem p, IReadOnlyList<Planlage> lagen) =>
        (p.Raeume ?? []).Select(r => new Raumkennzahl(r.Id, r.Name, lagen.Count(l => l.Raum == r.Id),
            r.Nutzbar is null ? null : p.Tage.Sum(t => Enumerable.Range(1, p.StundenJeTag).Count(s => r.IstNutzbar(t, s))))).ToList();

    /// <summary>Qualitätsbericht: jede Schulregel (Raum, pädagogisch) mit der Zahl ihrer Verletzungen im Plan – berechnet wie der Prüfer.</summary>
    public static IReadOnlyList<Regelstand> Regelbericht(Stundenplanproblem p, IReadOnlyList<Planlage> lagen) =>
        p.Regeln.Where(r => Stundenplanregeln.Schulregeln.Contains(r.Baustein))
            .Select(r => new Regelstand(r.Id, Bausteinkatalog.Klartext(r.Baustein, r.Parameter, r.Haerte), r.Haerte == Haerte.Hart, Stundenplanregeln.Verletzungen(p, lagen, r)))
            .ToList();

    /// <summary>Fairnessmodell (FA-313): feste, erklärbare Kennzahlen aus einem fertigen Plan – auch für importierte Pläne.</summary>
    public static (IReadOnlyList<Lehrkraftkennzahl> Lehrkraefte, IReadOnlyList<Klassenkennzahl> Klassen) Kennzahlen(Stundenplanproblem p, IReadOnlyList<Planlage> lagen)
    {
        var unterricht = p.Unterrichte.ToDictionary(u => u.Id);
        var S = p.StundenJeTag;
        var lehrkraefte = p.Lehrkraefte.Select(l =>
        {
            var eigene = lagen.Where(x => unterricht.TryGetValue(x.UnterrichtId, out var u) && u.Lehrkraefte.Contains(l.Id)).ToList();
            var spring = eigene.GroupBy(x => x.Tag).Sum(g => g.Max(x => x.Stunde) - g.Min(x => x.Stunde) + 1 - g.Select(x => x.Stunde).Distinct().Count());
            var wuensche = p.Regeln.Where(r => r.Haerte == Haerte.Weich && r.PersonWert("person") == l.Id && r.Baustein is "NichtVerfuegbar" or "FreierTag" or "HoechstensSpringstunden").ToList();
            var erfuellt = wuensche.Count(r => Erfuellt(r, eigene, S));
            return new Lehrkraftkennzahl(l.Id, l.Kuerzel, eigene.Count, spring, eigene.Count(x => x.Stunde == 1 || x.Stunde == S), eigene.Select(x => x.Tag).Distinct().Count(),
                wuensche.Count, erfuellt);
        }).ToList();
        var klassen = p.Klassen.Select(k =>
        {
            var eigene = lagen.Where(x => unterricht.TryGetValue(x.UnterrichtId, out var u) && u.Klassen.Contains(k.Id)).ToList();
            var luecken = eigene.GroupBy(x => x.Tag).Sum(g => g.Max(x => x.Stunde) - g.Min(x => x.Stunde) + 1 - g.Select(x => x.Stunde).Distinct().Count());
            return new Klassenkennzahl(k.Id, k.Name, eigene.Count, luecken, eigene.Count(x => x.Stunde > 4));
        }).ToList();
        return (lehrkraefte, klassen);
    }

    private static bool Erfuellt(Regelwerte r, IReadOnlyList<Planlage> eigene, int S)
    {
        var tage = Bausteinkatalog.Wochentage(r.Wert("tage"));
        return r.Baustein switch
        {
            "FreierTag" => eigene.All(x => !tage.Contains(x.Tag)),
            "NichtVerfuegbar" => eigene.All(x => !tage.Contains(x.Tag) || x.Stunde < Zahl(r.Wert("von"), 1) || x.Stunde > Zahl(r.Wert("bis"), S)),
            "HoechstensSpringstunden" => eigene.GroupBy(x => x.Tag).All(g => g.Max(x => x.Stunde) - g.Min(x => x.Stunde) + 1 - g.Count() <= Zahl(r.Wert("anzahl"), 1)),
            _ => true,
        };
    }

    /// <summary>Je Kopplung nur ein Unterricht (die anderen liegen gleichzeitig), ungekoppelte alle.</summary>
    internal static IEnumerable<Planunterricht> Vertreter(IEnumerable<Planunterricht> unterrichte) =>
        unterrichte.GroupBy(u => u.Kopplung ?? u.Id.ToString()).Select(g => g.First());

    internal static int Zahl(string? wert, int vorgabe) => int.TryParse(wert, CultureInfo.InvariantCulture, out var n) ? n : vorgabe;

    internal static bool Gleich(string? a, string b) => string.Equals(a?.Trim(), b, StringComparison.OrdinalIgnoreCase);

    internal static string Tagname(DayOfWeek t) => CultureInfo.GetCultureInfo("de-DE").DateTimeFormat.GetDayName(t);
}

/// <summary>Unabhängiger Prüfer für Stundenpläne (FA-317, FK-05 R6): Grundbedingungen und harte Regeln, ohne den Löser zu benutzen.</summary>
public static class Stundenplanpruefer
{
    public static IReadOnlyList<string> Pruefen(Stundenplanproblem p, IReadOnlyList<Planlage> lagen)
    {
        var befunde = new List<string>();
        var unterricht = p.Unterrichte.ToDictionary(u => u.Id);
        foreach (var u in p.Unterrichte)
        {
            var anzahl = lagen.Count(l => l.UnterrichtId == u.Id);
            if (anzahl != u.Wochenstunden)
            {
                befunde.Add($"{u.Text}: {anzahl} statt {u.Wochenstunden} Stunden");
            }
        }

        foreach (var slot in lagen.GroupBy(l => (l.Tag, l.Stunde)))
        {
            var us = slot.Select(l => unterricht[l.UnterrichtId]).ToList();
            foreach (var l in us.SelectMany(u => u.Lehrkraefte).GroupBy(x => x).Where(g => g.Count() > 1))
            {
                befunde.Add($"Lehrkraft doppelt am {Stundenplanloeser.Tagname(slot.Key.Tag)}, {slot.Key.Stunde}. Stunde");
            }

            foreach (var k in Stundenplanloeser.Vertreter(us).SelectMany(u => u.Klassen).GroupBy(x => x).Where(g => g.Count() > 1))
            {
                befunde.Add($"Klasse doppelt am {Stundenplanloeser.Tagname(slot.Key.Tag)}, {slot.Key.Stunde}. Stunde");
            }

            // gekoppelte Unterrichte eines Bands zählen zusammen (wie bei der Klasse)
            foreach (var r in slot.Where(l => (l.Raum ?? unterricht[l.UnterrichtId].Raum) is not null)
                         .GroupBy(l => l.Raum ?? unterricht[l.UnterrichtId].Raum)
                         .Where(g => g.Select(l => unterricht[l.UnterrichtId].Kopplung ?? l.UnterrichtId.ToString()).Distinct().Count() > 1))
            {
                befunde.Add($"Raum doppelt am {Stundenplanloeser.Tagname(slot.Key.Tag)}, {slot.Key.Stunde}. Stunde");
            }
        }

        foreach (var l in lagen.Where(l => !p.Tage.Contains(l.Tag) || l.Stunde < 1 || l.Stunde > p.StundenJeTag))
        {
            befunde.Add($"{unterricht[l.UnterrichtId].Text}: Lage außerhalb des Rasters");
        }

        // Nutzungszeiten der Räume gelten immer (z. B. Hallenbelegungsplan des Schulträgers)
        var raeume = (p.Raeume ?? []).ToDictionary(r => r.Id);
        foreach (var l in lagen)
        {
            if ((l.Raum ?? unterricht[l.UnterrichtId].Raum) is { } id && raeume.TryGetValue(id, out var r) && !r.IstNutzbar(l.Tag, l.Stunde))
            {
                befunde.Add($"{unterricht[l.UnterrichtId].Text}: {r.Name} ist am {Stundenplanloeser.Tagname(l.Tag)} in der {l.Stunde}. Stunde nicht nutzbar");
            }
        }

        // harte Schulregeln (Raum, pädagogisch) mit derselben Auslegung wie der Bericht
        foreach (var r in p.Regeln.Where(r => r.Haerte == Haerte.Hart && Stundenplanregeln.Schulregeln.Contains(r.Baustein)))
        {
            var n = Stundenplanregeln.Verletzungen(p, lagen, r);
            if (n > 0)
            {
                befunde.Add($"harte Regel verletzt ({n}×): {Bausteinkatalog.Klartext(r.Baustein, r.Parameter, r.Haerte)}");
            }
        }

        foreach (var r in p.Regeln.Where(r => r.Haerte == Haerte.Hart && r.Baustein is "NichtVerfuegbar" or "FreierTag"))
        {
            var tage = Bausteinkatalog.Wochentage(r.Wert("tage"));
            var von = r.Baustein == "FreierTag" ? 1 : Stundenplanloeser.Zahl(r.Wert("von"), 1);
            var bis = r.Baustein == "FreierTag" ? p.StundenJeTag : Stundenplanloeser.Zahl(r.Wert("bis"), p.StundenJeTag);
            if (lagen.Any(l => unterricht[l.UnterrichtId].Lehrkraefte.Contains(r.PersonWert("person") ?? Guid.Empty) && tage.Contains(l.Tag) && l.Stunde >= von && l.Stunde <= bis))
            {
                befunde.Add($"harte Regel verletzt: {r.Baustein}");
            }
        }

        return befunde;
    }
}
