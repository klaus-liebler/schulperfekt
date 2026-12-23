using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Ganztag;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Statistik;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Statistik;

/// <summary>Semantischer Katalog (FK-13, FA-1708): Kennzahlen, Dimensionen und Ereignisse – ohne Tabellen, Spalten oder Werte der Schule.</summary>
public static class Statistikkatalog
{
    public static readonly IReadOnlyList<Dimensionsbeschreibung> Dimensionen =
    [
        new("jahrgang", "Jahrgang"), new("klasse", "Klasse"), new("geschlecht", "Geschlecht", ["weiblich", "männlich", "divers", "ohne Angabe"]),
        new("monat", "Monat (JJJJ-MM)"), new("wochentag", "Wochentag", ["Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag"]), new("fach", "Fach"),
        new("art", "Art"), new("ganztag", "Ganztag", ["ja", "nein"]),
    ];

    public static readonly IReadOnlyList<Kennzahlbeschreibung> Kennzahlen =
    [
        new("schueler", "Schülerinnen und Schüler (Stichtag: Ende des Zeitraums)", "Personen", nameof(Datenkategorie.Stammdaten), "Schulorganisation", false, true, "Anzahl",
            ["jahrgang", "klasse", "geschlecht", "ganztag"], Stichtag: true),
        new("fehltage", "gemeldete Fehltage (Krankmeldung, Beurlaubung)", "Tage", nameof(Datenkategorie.Anwesenheit), "Schulpflicht und Fehlzeiten", false, true, "Anzahl",
            ["jahrgang", "klasse", "monat", "wochentag"]),
        new("krankheitstage", "Krankheitstage laut Meldung", "Tage", nameof(Datenkategorie.Fehlzeitgruende), "Gesundheitsschutz", true, true, "Anzahl",
            ["jahrgang", "monat", "wochentag"]),
        new("ausfall", "ausgefallene Unterrichtsstunden", "Stunden", nameof(Datenkategorie.Stundenplan), "Unterrichtsversorgung", false, false, "Summe",
            ["jahrgang", "klasse", "fach", "monat", "wochentag"]),
        new("vertretung", "vertretene Unterrichtsstunden", "Stunden", nameof(Datenkategorie.Vertretung), "Unterrichtsversorgung", false, false, "Summe",
            ["jahrgang", "klasse", "fach", "monat", "wochentag", "art"]),
        new("ganztag", "Ganztagsbuchungen (Stichtag)", "Buchungen", nameof(Datenkategorie.Ganztag), "Ganztagsplanung", false, true, "Anzahl",
            ["jahrgang", "klasse", "wochentag"], Stichtag: true),
        new("unfaelle", "Unfälle (Verbandbuch)", "Unfälle", nameof(Datenkategorie.Unfall), "Unfallverhütung", true, true, "Anzahl", ["monat", "wochentag", "jahrgang"]),
        new("notenschnitt", "Notendurchschnitt der Leistungsnachweise", "Note", nameof(Datenkategorie.Leistung), "Qualitätsentwicklung", false, true, "Mittel",
            ["jahrgang", "klasse", "fach", "art", "monat"]),
    ];

    /// <summary>Ereigniskatalog für Live-Trigger (FA-1711): Art und Bedeutung, ohne Inhalte.</summary>
    public static readonly IReadOnlyList<(string Art, string Bedeutung)> Ereignisse =
    [
        (Ereignisarten.SchuelerabwesenheitGemeldet, "Eine Krankmeldung oder Abwesenheit eines Kindes ist eingegangen."),
        (Ereignisarten.BeschaeftigtenabwesenheitGemeldet, "Eine Lehrkraft bzw. Beschäftigte ist abwesend gemeldet."),
        (Ereignisarten.VertretungsplanFreigegeben, "Ein Vertretungsplan wurde freigegeben."),
        (Ereignisarten.AnwesenheitErfasst, "Anwesenheit einer Stunde wurde erfasst."),
        ("Unfall.Gemeldet", "Ein Unfall wurde ins Verbandbuch eingetragen."),
        (Ereignisarten.EntschuldigungEingereicht, "Eine Entschuldigung wurde eingereicht."),
    ];
}

public sealed record Statistikantwort(bool Gueltig, IReadOnlyList<string> Fehler, Statistikergebnis? Ergebnis, Kennzahlbeschreibung? Kennzahl, int Mindestzellgroesse,
    Guid? LaufId)
{
    /// <summary>Was ein KI-Agent erfahren darf (R7): nur Metadaten, nie Werte der Schule.</summary>
    public object Metadaten => new
    {
        gueltig = Gueltig, fehler = Fehler, zeilen = Ergebnis?.Zellen.Count ?? 0, unterdrueckteZellen = Ergebnis?.Unterdrueckt ?? 0,
        summeUnterdrueckt = Ergebnis?.GesamtUnterdrueckt ?? false, mindestzellgroesse = Mindestzellgroesse,
    };
}

public sealed record Smartstatistikzeile(Guid Id, string Titel, string Kennzahl, string Darstellung, bool Eigen, bool Geteilt, bool Kachel, int Abos);

/// <summary>
/// SmartStatistics (FK-13): prüft Beschreibungen deterministisch (Katalog, Rechte der Person, Mindestzellgröße k = 5 bzw. 10 bei besonderen Daten
/// laut Landesprofil, Differenzschutz), rechnet im Server und gibt das Ergebnis nur an die Oberfläche der Person. Probeläufe rechnen gegen die
/// Übungsschule (erfundene Daten, gleiches Schema). Jeder Lauf wird protokolliert, Ablehnungen mit Grund.
/// </summary>
public sealed class SmartStatistikDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, Schulregeln regeln, IServiceProvider dienste)
{
    public const string Mindestzellgroesse = "Statistik.Mindestzellgroesse";
    public const string MindestzellgroesseBesondere = "Statistik.MindestzellgroesseBesondere";
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    public async Task<int> SchwelleAsync(Kennzahlbeschreibung k, CancellationToken abbruch = default) =>
        (await regeln.WertAsync(ausfuehrung.Schule, k.Besonders ? MindestzellgroesseBesondere : Mindestzellgroesse, ausfuehrung.Heute, abbruch)).AlsZahl;

    /// <summary>
    /// Schulweite Auswertungen brauchen ein schulweites Leserecht (R3): eine Rolle mit Bereich „Schule“, die die Kategorie lesen darf. Rechte nur für
    /// einzelne Lerngruppen (Klassenleitung) genügen nicht – Auswertungen je eigener Klasse folgen ⚑.
    /// </summary>
    private async Task<bool> DarfLesenAsync(string kategorie, CancellationToken abbruch)
    {
        if (!Enum.TryParse<Datenkategorie>(kategorie, out var k))
        {
            return false;
        }

        if (ausfuehrung.PersonId is null)
        {
            return ausfuehrung.Kanal == Kanal.Automatik;
        }

        return (await rechte.EigeneRollenAsync(abbruch)).Any(r => r.Bereichsart == Domain.Identitaet.Bereichsart.Schule && Berechtigungen.Erlaubt(r.Rolle, k, Taetigkeit.Lesen));
    }

    /// <summary>Katalog, gefiltert auf das, was die Person überhaupt auswerten darf (an die KI geht nur dieser Ausschnitt).</summary>
    public async Task<IReadOnlyList<Kennzahlbeschreibung>> KatalogAsync(CancellationToken abbruch = default)
    {
        var liste = new List<Kennzahlbeschreibung>();
        foreach (var k in Statistikkatalog.Kennzahlen)
        {
            if (await DarfLesenAsync(k.Datenkategorie, abbruch))
            {
                liste.Add(k);
            }
        }

        return liste;
    }

    /// <summary>Nur prüfen (für Agenten und Oberfläche), ohne zu rechnen.</summary>
    public async Task<IReadOnlyList<string>> PruefenAsync(Statistikbeschreibung b, CancellationToken abbruch = default)
    {
        var erlaubt = new Dictionary<string, bool>();
        foreach (var k in Statistikkatalog.Kennzahlen)
        {
            erlaubt[k.Datenkategorie] = await DarfLesenAsync(k.Datenkategorie, abbruch);
        }

        return Statistikpruefer.Pruefen(b, Statistikkatalog.Kennzahlen, Statistikkatalog.Dimensionen, kat => erlaubt.GetValueOrDefault(kat));
    }

    /// <summary>
    /// Ausführen (FA-1710): prüfen, Fakten im Server erheben, aggregieren und unterdrücken, Differenzschutz, Lauf protokollieren. Das Ergebnis gehört in
    /// die Oberfläche der Person; Agenten erhalten <see cref="Statistikantwort.Metadaten"/>.
    /// </summary>
    public async Task<Statistikantwort> AusfuehrenAsync(Statistikbeschreibung b, Guid? statistikId = null, Guid? agentensitzung = null, CancellationToken abbruch = default)
    {
        var fehler = (await PruefenAsync(b, abbruch)).ToList();
        var k = Statistikkatalog.Kennzahlen.FirstOrDefault(x => x.Schluessel == b.Kennzahl);
        var schwelle = k is null ? 5 : await SchwelleAsync(k, abbruch);
        Statistikergebnis? ergebnis = null;
        if (fehler.Count == 0)
        {
            var fakten = await FaktenAsync(k!, b, abbruch);
            ergebnis = Statistikpruefer.Auswerten(fakten, b, k!, schwelle);
            if (k!.Personenbezug && await DifferenzAsync(k.Schluessel, ergebnis.Grundgesamtheit, schwelle, abbruch))
            {
                fehler.Add($"Abgelehnt: Zusammen mit einer früheren Abfrage ließe sich auf weniger als {schwelle} Personen schließen (Differenzschutz). Bitte eine gröbere Auswahl wählen.");
                ergebnis = null;
            }
        }

        var lauf = await ProtokollAsync(b.Kennzahl, false, fehler, ergebnis, statistikId, agentensitzung, abbruch);
        return new Statistikantwort(fehler.Count == 0, fehler, ergebnis, k, schwelle, lauf);
    }

    /// <summary>
    /// Probelauf (FA-2209): dieselbe Beschreibung gegen die Übungsschule mit erfundenen Daten und gleichem Schema. Werte dürfen hier an die KI, damit
    /// sie prüfen kann, ob ihre Beschreibung die Frage trifft. Ein Probelauf gegen echte Daten ist ausgeschlossen (anderer Mandant).
    /// </summary>
    public async Task<Statistikantwort> ProbelaufAsync(Statistikbeschreibung b, CancellationToken abbruch = default)
    {
        var fehler = Statistikpruefer.Pruefen(b, Statistikkatalog.Kennzahlen, Statistikkatalog.Dimensionen, _ => true).ToList();
        var uebung = await db.Q<Schule>().Where(s => s.Kontext == Ausfuehrungskontext.Uebung).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(abbruch)
                     ?? throw new FachlicherFehler("KEINE_UEBUNGSSCHULE", "Für den Probelauf fehlt die Übungsschule.");
        var k = Statistikkatalog.Kennzahlen.FirstOrDefault(x => x.Schluessel == b.Kennzahl);
        Statistikergebnis? ergebnis = null;
        if (fehler.Count == 0)
        {
            await using var scope = dienste.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(uebung, "SmartStatistics: Probelauf", Ausfuehrungskontext.Uebung);
            var probe = scope.ServiceProvider.GetRequiredService<SmartStatistikDienst>();
            ergebnis = Statistikpruefer.Auswerten(await probe.FaktenAsync(k!, b, abbruch), b, k!, 5);
        }

        await ProtokollAsync(b.Kennzahl, true, fehler, ergebnis, null, null, abbruch);
        return new Statistikantwort(fehler.Count == 0, fehler, ergebnis, k, 5, null);
    }

    private async Task<bool> DifferenzAsync(string kennzahl, IReadOnlySet<string> neu, int schwelle, CancellationToken abbruch)
    {
        if (ausfuehrung.PersonId is null)
        {
            return false; // Live-Trigger: rechnet für Freigegebenes, nicht für eine fragende Person
        }

        var seit = ausfuehrung.Jetzt.AddDays(-90);
        var fruehere = await db.Q<Statistiklauf>().Where(l => l.SchuleId == ausfuehrung.Schule && l.PersonId == ausfuehrung.Person && l.Kennzahl == kennzahl && !l.Probelauf
                                                              && !l.Abgelehnt && l.Zeitpunkt >= seit).Select(l => l.Id).ToListAsync(abbruch);
        if (fruehere.Count == 0)
        {
            return false;
        }

        var personen = (await db.Q<Statistiklaufperson>().Where(p => fruehere.Contains(p.StatistiklaufId)).ToListAsync(abbruch)).ToLookup(p => p.StatistiklaufId, p => p.Pseudonym);
        return fruehere.Any(l => Statistikpruefer.Differenzgefahr(neu, personen[l].ToHashSet(), schwelle));
    }

    private async Task<Guid> ProtokollAsync(string kennzahl, bool probe, IReadOnlyList<string> fehler, Statistikergebnis? e, Guid? statistikId, Guid? agentensitzung,
        CancellationToken abbruch)
    {
        var v = vorgaenge.Neu(probe ? "SmartStatistics: Probelauf" : fehler.Count == 0 ? "SmartStatistics: Statistik ausgeführt" : "SmartStatistics: Statistik abgelehnt",
            Umkehrbarkeit.NurKorrigierbar, fehler.FirstOrDefault());
        var lauf = new Statistiklauf
        {
            SchuleId = ausfuehrung.Schule, PersonId = ausfuehrung.PersonId, StatistikId = statistikId, Kennzahl = kennzahl, Probelauf = probe,
            Abgelehnt = fehler.Count > 0, Grund = fehler.Count > 0 ? string.Join(" ", fehler) : null, Zeilen = e?.Zellen.Count ?? 0, Unterdrueckt = e?.Unterdrueckt ?? 0,
            AgentensitzungId = agentensitzung, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id,
        };
        db.Add(lauf);
        if (!probe && e is not null)
        {
            db.AddRange(e.Grundgesamtheit.Select(p => new Statistiklaufperson { StatistiklaufId = lauf.Id, Pseudonym = p }));
        }

        vorgaenge.Bezug(v, nameof(Statistiklauf), lauf.Id);
        await db.SaveChangesAsync(abbruch);
        return lauf.Id;
    }

    // ---------- Fakten je Kennzahl (nur im Server) ----------

    private string Pseudonym(Guid person) => CorePerfect.Personen.Pseudonym.Kurz(person, ausfuehrung.Schule);

    private async Task<Dictionary<Guid, (string? Klasse, string? Jahrgang)>> KlassenAsync(IReadOnlyCollection<Guid> personen, DateOnly tag, CancellationToken abbruch)
    {
        var klassen = await verzeichnis.KlassenAsync(personen, tag, abbruch);
        var ids = klassen.Values.Select(k => k.Id).Distinct().ToList();
        var jahrgaenge = await db.Gueltig<Lerngruppenangaben>(tag).Where(a => ids.Contains(a.LerngruppeId)).ToDictionaryAsync(a => a.LerngruppeId, a => a.Jahrgang, abbruch);
        return personen.ToDictionary(p => p, p => klassen.TryGetValue(p, out var k) ? (k.Name, jahrgaenge.GetValueOrDefault(k.Id)?.ToString(De)) : ((string?)null, (string?)null));
    }

    private static string Wochentag(DateOnly t) => De.DateTimeFormat.GetDayName(t.DayOfWeek) is var n ? char.ToUpperInvariant(n[0]) + n[1..] : "";

    private static Dictionary<string, string> M(params (string K, string? W)[] werte) =>
        werte.Where(w => w.W is not null).ToDictionary(w => w.K, w => w.W!);

    internal async Task<List<Fakt>> FaktenAsync(Kennzahlbeschreibung k, Statistikbeschreibung b, CancellationToken abbruch)
    {
        var schule = ausfuehrung.Schule;
        var stichtag = b.Bis > ausfuehrung.Heute ? ausfuehrung.Heute : b.Bis;
        switch (k.Schluessel)
        {
            case "schueler":
            case "ganztag":
            {
                var schueler = await db.Gueltig<Zugehoerigkeit>(stichtag).Where(z => z.SchuleId == schule && z.Art == Zugehoerigkeitsart.Schueler).Select(z => z.PersonId).Distinct()
                    .ToListAsync(abbruch);
                var klassen = await KlassenAsync(schueler, stichtag, abbruch);
                var buchungen = await db.Gueltig<Ganztagsbuchung>(stichtag).Where(g => schueler.Contains(g.PersonId)).Select(g => new { g.PersonId, g.Wochentag }).ToListAsync(abbruch);
                if (k.Schluessel == "ganztag")
                {
                    return buchungen.Select(g => new Fakt(Pseudonym(g.PersonId), M(("jahrgang", klassen[g.PersonId].Jahrgang), ("klasse", klassen[g.PersonId].Klasse),
                        ("wochentag", g.Wochentag is >= 1 and <= 5 ? Statistikkatalog.Dimensionen[4].Werte![g.Wochentag - 1] : null)), 1)).ToList();
                }

                var geschlecht = await db.Gueltig<Personenkern>(stichtag).Where(p => schueler.Contains(p.PersonId)).ToDictionaryAsync(p => p.PersonId, p => p.Geschlecht, abbruch);
                var mitGanztag = buchungen.Select(g => g.PersonId).ToHashSet();
                return schueler.Select(s => new Fakt(Pseudonym(s), M(("jahrgang", klassen[s].Jahrgang), ("klasse", klassen[s].Klasse),
                    ("geschlecht", geschlecht.TryGetValue(s, out var g) ? g switch { Geschlecht.Weiblich => "weiblich", Geschlecht.Maennlich => "männlich", Geschlecht.Divers => "divers", _ => "ohne Angabe" } : null),
                    ("ganztag", mitGanztag.Contains(s) ? "ja" : "nein")), 1)).ToList();
            }

            case "fehltage":
            case "krankheitstage":
            {
                var bisExkl = b.Bis.AddDays(1);
                var zeitraeume = await (from m in db.Q<Schuelerabwesenheit>().Where(m => m.SchuleId == schule)
                                        join z in db.Ueberschneidend<Schuelerabwesenheitszeitraum>(b.Von, bisExkl) on m.Id equals z.SchuelerabwesenheitId
                                        select new { m.KindId, z.GueltigVon, z.GueltigBis, z.Art }).ToListAsync(abbruch);
                if (k.Schluessel == "krankheitstage")
                {
                    zeitraeume = zeitraeume.Where(z => z.Art == Schuelerabwesenheitsart.Krank).ToList();
                }

                var klassen = await KlassenAsync(zeitraeume.Select(z => z.KindId).Distinct().ToList(), stichtag, abbruch);
                var fakten = new List<Fakt>();
                foreach (var z in zeitraeume)
                {
                    var von = z.GueltigVon < b.Von ? b.Von : z.GueltigVon;
                    var bis = z.GueltigBis is { } e && e <= bisExkl ? e : bisExkl;
                    for (var t = von; t < bis; t = t.AddDays(1))
                    {
                        if (t.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                        {
                            fakten.Add(new Fakt(Pseudonym(z.KindId), M(("jahrgang", klassen[z.KindId].Jahrgang), ("klasse", klassen[z.KindId].Klasse),
                                ("monat", t.ToString("yyyy-MM", De)), ("wochentag", Wochentag(t))), 1));
                        }
                    }
                }

                return fakten;
            }

            case "ausfall":
            case "vertretung":
            {
                var fakten = new List<Fakt>();
                var bis = b.Bis > ausfuehrung.Heute ? ausfuehrung.Heute : b.Bis;
                for (var t = b.Von; t <= bis; t = t.AddDays(1))
                {
                    if (t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                    {
                        continue;
                    }

                    foreach (var s in await plan.TagesplanAsync(schule, t, abbruch))
                    {
                        var zaehlt = k.Schluessel == "ausfall" ? s.Entfaellt : s.Massnahme is not null && !s.Entfaellt;
                        if (zaehlt)
                        {
                            fakten.Add(new Fakt(null, M(("jahrgang", s.Jahrgang?.ToString(De)), ("klasse", s.Lerngruppentext), ("fach", s.Fach), ("monat", t.ToString("yyyy-MM", De)),
                                ("wochentag", Wochentag(t)), ("art", s.Massnahme?.ToString())), 1));
                        }
                    }
                }

                return fakten;
            }

            case "unfaelle":
            {
                var von = Schulzeit.AlsUtc(b.Von, TimeOnly.MinValue);
                var bis = Schulzeit.AlsUtc(b.Bis.AddDays(1), TimeOnly.MinValue);
                var eintraege = await db.Q<Verbandbucheintrag>().Where(e => e.SchuleId == schule && e.Zeitpunkt >= von && e.Zeitpunkt < bis)
                    .Select(e => new { e.PersonId, e.Zeitpunkt }).ToListAsync(abbruch);
                var klassen = await KlassenAsync(eintraege.Select(e => e.PersonId).Distinct().ToList(), stichtag, abbruch);
                return eintraege.Select(e =>
                {
                    var t = DateOnly.FromDateTime(Schulzeit.Lokal(e.Zeitpunkt));
                    return new Fakt(Pseudonym(e.PersonId), M(("monat", t.ToString("yyyy-MM", De)), ("wochentag", Wochentag(t)), ("jahrgang", klassen[e.PersonId].Jahrgang)), 1);
                }).ToList();
            }

            case "notenschnitt":
            {
                var noten = await (from n in db.Q<Leistungsnachweis>().Where(n => n.SchuleId == schule && n.Datum >= b.Von && n.Datum <= b.Bis)
                                   join bw in db.Q<Bewertung>().Where(x => x.ErsetztDurchId == null && x.Note != null) on n.Id equals bw.LeistungsnachweisId
                                   join f in db.Gueltig<Fachangaben>(stichtag) on n.FachId equals f.FachId
                                   select new { bw.PersonId, bw.Note, bw.Tendenz, f.Kuerzel, n.Art, n.Datum }).ToListAsync(abbruch);
                var klassen = await KlassenAsync(noten.Select(x => x.PersonId).Distinct().ToList(), stichtag, abbruch);
                return noten.Select(x => new Fakt(Pseudonym(x.PersonId), M(("jahrgang", klassen[x.PersonId].Jahrgang), ("klasse", klassen[x.PersonId].Klasse), ("fach", x.Kuerzel),
                    ("art", x.Art.ToString()), ("monat", x.Datum.ToString("yyyy-MM", De))), x.Note!.Value - 0.3m * x.Tendenz)).ToList();
            }

            default:
                return [];
        }
    }

    // ---------- Gespeicherte Statistiken ----------

    public async Task<Guid> SpeichernAsync(string titel, Statistikbeschreibung b, bool geteilt, bool kachel, CancellationToken abbruch = default)
    {
        if (string.IsNullOrWhiteSpace(titel))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Titel angeben.");
        }

        var fehler = await PruefenAsync(b, abbruch);
        if (fehler.Count > 0)
        {
            throw new FachlicherFehler("BESCHREIBUNG_UNGUELTIG", fehler[0]);
        }

        var v = vorgaenge.Neu("Statistik gespeichert");
        var s = new Domain.Statistik.Statistik
        {
            SchuleId = ausfuehrung.Schule, BesitzerPersonId = ausfuehrung.Person, Titel = titel.Trim(), Kennzahl = b.Kennzahl, Von = b.Von, Bis = b.Bis,
            Darstellung = b.Darstellung, Geteilt = geteilt, Kachel = kachel, VorgangId = v.Id,
        };
        db.Add(s);
        db.AddRange(b.Dimensionen.Select((d, i) => new Statistikdimension { StatistikId = s.Id, Reihenfolge = i, Dimension = d }));
        db.AddRange(b.Filter.SelectMany(f => f.Value.Select(w => new Statistikfilter { StatistikId = s.Id, Dimension = f.Key, Wert = w })));
        vorgaenge.Bezug(v, nameof(Domain.Statistik.Statistik), s.Id);
        await db.SaveChangesAsync(abbruch);
        return s.Id;
    }

    public async Task<IReadOnlyList<Smartstatistikzeile>> StatistikenAsync(CancellationToken abbruch = default)
    {
        var ich = ausfuehrung.Person;
        var liste = await db.Q<Domain.Statistik.Statistik>().Where(s => s.SchuleId == ausfuehrung.Schule && (s.BesitzerPersonId == ich || s.Geteilt)).OrderBy(s => s.Titel)
            .ToListAsync(abbruch);
        var ids = liste.Select(s => s.Id).ToList();
        var abos = await db.Q<Statistikabo>().Where(a => ids.Contains(a.StatistikId) && a.AbgeschaltetUm == null).GroupBy(a => a.StatistikId).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N, abbruch);
        return liste.Select(s => new Smartstatistikzeile(s.Id, s.Titel, Statistikkatalog.Kennzahlen.FirstOrDefault(k => k.Schluessel == s.Kennzahl)?.Name ?? s.Kennzahl, s.Darstellung,
            s.BesitzerPersonId == ich, s.Geteilt, s.Kachel, abos.GetValueOrDefault(s.Id))).ToList();
    }

    public async Task<(Domain.Statistik.Statistik Statistik, Statistikbeschreibung Beschreibung)> BeschreibungAsync(Guid id, CancellationToken abbruch = default)
    {
        var ich = ausfuehrung.PersonId;
        var s = await db.Q<Domain.Statistik.Statistik>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule && (ich == null || x.BesitzerPersonId == ich || x.Geteilt), abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Statistik gibt es nicht oder sie ist nicht geteilt.");
        var dims = await db.Q<Statistikdimension>().Where(d => d.StatistikId == id).OrderBy(d => d.Reihenfolge).Select(d => d.Dimension).ToListAsync(abbruch);
        var filter = (await db.Q<Statistikfilter>().Where(f => f.StatistikId == id).ToListAsync(abbruch)).GroupBy(f => f.Dimension)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(f => f.Wert).ToList());
        return (s, new Statistikbeschreibung(s.Kennzahl, dims, filter, s.Von, s.Bis, s.Darstellung));
    }

    /// <summary>Gespeicherte Statistik ausführen: jedes Mal neu geprüft (Rechte und Regeln können sich geändert haben, FA-1710).</summary>
    public async Task<Statistikantwort> AusfuehrenAsync(Guid id, CancellationToken abbruch = default)
    {
        var (s, b) = await BeschreibungAsync(id, abbruch);
        return await AusfuehrenAsync(b, s.Id, null, abbruch);
    }

    /// <summary>Ergebnis als CSV (Export, protokolliert über den Lauf); unterdrückte Zellen als „&lt; k“.</summary>
    public static string Csv(Statistikantwort a)
    {
        if (a.Ergebnis is not { } e || a.Kennzahl is not { } k)
        {
            return "";
        }

        var zeilen = new List<string> { string.Join(';', e.Dimensionen.Append(k.Name)) };
        zeilen.AddRange(e.Zellen.Select(z => string.Join(';', z.Schluessel.Append(z.Unterdrueckt ? $"< {a.Mindestzellgroesse}" : z.Wert?.ToString(De) ?? ""))));
        zeilen.Add(string.Join(';', e.Dimensionen.Select((_, i) => i == 0 ? "Summe" : "").Append(e.GesamtUnterdrueckt ? $"< {a.Mindestzellgroesse}" : e.Gesamt?.ToString(De) ?? "")));
        return string.Join('\n', zeilen) + '\n';
    }
}
