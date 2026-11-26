using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Leistung;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Podium;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Podium;

public sealed record Optionentwurf(string Text, bool Richtig);

/// <summary>Frage im Entwurf; Art, Erklärung, Notizen und die Angaben der Schätzfrage sind optional (wie im Podium-Export).</summary>
public sealed record Fragenentwurf(string Text, int Sekunden, int Punktefaktor, IReadOnlyList<Optionentwurf> Optionen,
    Quizfragenart Art = Quizfragenart.Auswahl, string Erklaerung = "", string Notizen = "", double? Wert = null, double? Toleranz = null, string Einheit = "");

public sealed record Quizentwurf(Guid? Id, string Titel, string Beschreibung, Guid? FachId, bool Geteilt, IReadOnlyList<Fragenentwurf> Fragen);

public sealed record Quizzeile(Guid Id, string Titel, string? Fach, int Fragen, int Runden, bool Eigen, bool Geteilt, string Besitzer);

/// <summary>Frage, wie sie die laufende Runde braucht (Optionen in Reihenfolge – bei Reihenfolge-Fragen der richtigen –, mit Ids für die Speicherung).</summary>
public sealed record Spielfrage(Guid Id, string Text, int Sekunden, int Punktefaktor, IReadOnlyList<(Guid Id, string Text, bool Richtig)> Optionen,
    Quizfragenart Art = Quizfragenart.Auswahl, string Erklaerung = "", string Notizen = "", double? Wert = null, double? Toleranz = null, string Einheit = "")
{
    /// <summary>Spielbar wie in Podium: Auswahl mit 2+ Antworten und mindestens einer richtigen, Reihenfolge mit 2+ Elementen, Schätzfrage mit Wert.</summary>
    public bool Spielbar => Art switch
    {
        Quizfragenart.Schaetzfrage => Wert is { } w && double.IsFinite(w),
        Quizfragenart.Reihenfolge => Optionen.Count >= 2,
        _ => Optionen.Count >= 2 && Optionen.Any(o => o.Richtig),
    };

    /// <summary>Richtig beantwortet? Auswahl: genau die richtigen; Reihenfolge: alle in richtiger Folge; Schätzfrage: innerhalb der Toleranz.</summary>
    public bool Richtig(IReadOnlyList<Guid> gewaehlt, double? zahl) => Art switch
    {
        Quizfragenart.Schaetzfrage => Quizwertung.SchaetzungRichtig(zahl, Wert, Toleranz),
        Quizfragenart.Reihenfolge => Quizwertung.ReihenfolgeRichtig(gewaehlt, Optionen.Select(o => o.Id).ToList()),
        _ => Quizwertung.Richtig(gewaehlt, Optionen.Where(o => o.Richtig).Select(o => o.Id).ToList()),
    };
}

public sealed record Spielteilnehmer(Guid PersonId, string Anzeige);

/// <summary>Alles, was der Spielablauf beim Start braucht; PersonId = Lehrkraft, die gestartet hat (Fernbedienung).</summary>
public sealed record Rundenstart(Guid RundeId, Guid SchuleId, string Titel, Quizteilnahmeart Teilnahmeart, Guid? LerngruppeId, string? Lerngruppe,
    IReadOnlyList<Spielfrage> Fragen, IReadOnlyList<Spielteilnehmer> Erwartet, Guid PersonId);

/// <summary>Antwort aus der laufenden Runde (Person nur bei Teilnahme mit Konto); Optionen bei Reihenfolge-Fragen in gelegter Folge.</summary>
public sealed record Rundenantwort(Guid? PersonId, Guid FrageId, IReadOnlyList<Guid> Optionen, int Millisekunden, double? Zahl = null);

public sealed record Blitzergebnis(string Text, Blitzfrageart Art, bool Mehrfach, double? Minimum, double? Maximum, string Einheit, DateTimeOffset Zeitpunkt,
    IReadOnlyList<string> Optionen, IReadOnlyList<(IReadOnlyList<int> Wahl, double? Zahl, string? Text)> Antworten);

/// <summary>
/// Auswertung je Frage. Auswahl: Anzahl je Option; Reihenfolge: Elemente in richtiger Folge mit der Anzahl, die sie an die richtige Stelle gelegt haben;
/// Schätzfrage: richtiger Wert und Median der Schätzungen.
/// </summary>
public sealed record Fragenauswertung(string Text, IReadOnlyList<(string Option, bool Richtig, int Anzahl)> Verteilung, int Antworten, int Richtig,
    Quizfragenart Art = Quizfragenart.Auswahl, double? Wert = null, double? Toleranz = null, string Einheit = "", double? Median = null, string Erklaerung = "");

public sealed record Kindergebnis(Guid PersonId, string Name, bool Teilgenommen, int Punkte, int Richtig, int Fragen, int? Note, int Tendenz);

public sealed record Rundenauswertung(Quizrunde Runde, string Titel, string? Lerngruppe, IReadOnlyList<Fragenauswertung> Fragen, IReadOnlyList<Kindergebnis> Kinder,
    IReadOnlyList<Blitzergebnis> Blitzfragen);

public sealed record Rundenzeile(Guid Id, string Titel, string? Lerngruppe, Quizteilnahmeart Teilnahmeart, DateTimeOffset Beginn, int Teilnehmende, bool Uebernommen);

/// <summary>
/// Podium in SchulPerfekt (FA-1407, FA-1421 bis FA-1426): Quizze normalisiert verwalten, aus Podium-Export importieren, Runden für eine Lerngruppe starten,
/// Ergebnisse speichern (mit Konto je Kind, mit Spitzname nur anonym), auswerten und als Lernzielkontrolle ins Notenbuch übernehmen
/// (Vorschlag, die Lehrkraft entscheidet). Die laufende Runde selbst (PIN, SignalR, Leinwand) hält die Weboberfläche im Speicher.
/// </summary>
public sealed class QuizDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, LeistungDienst leistung, Geraete.BildschirmDienst bildschirm, Geraete.Geraetesignal signal)
{
    private static readonly int[] Zeiten = [5, 10, 15, 20, 30, 45, 60, 90, 120, 180, 240];

    private async Task LehrkraftAsync(CancellationToken abbruch)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        if (!rollen.Any(r => r.Rolle is Rolle.Lehrkraft or Rolle.Unterrichtend or Rolle.Klassenleitung or Rolle.Paedagogik or Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Quizze verwalten und starten können Lehrkräfte und pädagogische Fachkräfte.");
        }
    }

    public async Task<IReadOnlyList<Quizzeile>> QuizzeAsync(CancellationToken abbruch = default)
    {
        await LehrkraftAsync(abbruch);
        var ich = ausfuehrung.Person;
        var liste = await db.Q<Quiz>().Where(q => q.SchuleId == ausfuehrung.Schule && (q.BesitzerPersonId == ich || q.Geteilt)).OrderBy(q => q.Titel).ToListAsync(abbruch);
        var ids = liste.Select(q => q.Id).ToList();
        var fragen = await db.Q<Quizfrage>().Where(f => ids.Contains(f.QuizId)).GroupBy(f => f.QuizId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, abbruch);
        var runden = await db.Q<Quizrunde>().Where(r => r.QuizId != null && ids.Contains(r.QuizId!.Value)).GroupBy(r => r.QuizId!.Value).Select(g => new { g.Key, N = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.N, abbruch);
        var faecher = await db.Gueltig<Fachangaben>(ausfuehrung.Heute).ToDictionaryAsync(f => f.FachId, f => f.Kuerzel, abbruch);
        var besitzer = await verzeichnis.KurzAsync(liste.Select(q => q.BesitzerPersonId).Distinct(), ausfuehrung.Heute, abbruch);
        return liste.Select(q => new Quizzeile(q.Id, q.Titel, q.FachId is { } f ? faecher.GetValueOrDefault(f) : null, fragen.GetValueOrDefault(q.Id), runden.GetValueOrDefault(q.Id),
            q.BesitzerPersonId == ich, q.Geteilt, besitzer[q.BesitzerPersonId].Anzeigename)).ToList();
    }

    public async Task<Quizentwurf> EntwurfAsync(Guid id, CancellationToken abbruch = default)
    {
        await LehrkraftAsync(abbruch);
        var q = await SichtbarAsync(id, abbruch);
        var fragen = await FragenAsync(id, abbruch);
        return new Quizentwurf(q.Id, q.Titel, q.Beschreibung, q.FachId, q.Geteilt,
            fragen.Select(f => new Fragenentwurf(f.Text, f.Sekunden, f.Punktefaktor, f.Optionen.Select(o => new Optionentwurf(o.Text, o.Richtig)).ToList(),
                f.Art, f.Erklaerung, f.Notizen, f.Wert, f.Toleranz, f.Einheit)).ToList());
    }

    private async Task<Quiz> SichtbarAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Quiz>().SingleOrDefaultAsync(q => q.Id == id && q.SchuleId == ausfuehrung.Schule && (q.BesitzerPersonId == ausfuehrung.Person || q.Geteilt), abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Quiz gibt es nicht oder es ist nicht geteilt.");

    public async Task<IReadOnlyList<Spielfrage>> FragenAsync(Guid quizId, CancellationToken abbruch = default)
    {
        var fragen = await db.Q<Quizfrage>().Where(f => f.QuizId == quizId).OrderBy(f => f.Reihenfolge).ToListAsync(abbruch);
        var ids = fragen.Select(f => f.Id).ToList();
        var optionen = await db.Q<Quizantwortoption>().Where(o => ids.Contains(o.QuizfrageId)).OrderBy(o => o.Reihenfolge).ToListAsync(abbruch);
        return fragen.Select(f => new Spielfrage(f.Id, f.Text, f.Sekunden, f.Punktefaktor,
            optionen.Where(o => o.QuizfrageId == f.Id).Select(o => (o.Id, o.Text, o.Richtig)).ToList(),
            f.Art, f.Erklaerung, f.Notizen, f.Wert, f.Toleranz, f.Einheit)).ToList();
    }

    /// <summary>
    /// Prüft einen Entwurf (wie Podium): Titel, 1 bis 100 Fragen, Zeit auf erlaubte Stufen; Auswahl mit 2 bis 6 Antworten (mindestens eine richtig),
    /// Reihenfolge mit 2 bis 6 Elementen, Schätzfrage mit Wert und nicht negativer Toleranz.
    /// </summary>
    public static Quizentwurf Bereinigen(Quizentwurf e)
    {
        if (string.IsNullOrWhiteSpace(e.Titel))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Titel angeben.");
        }

        if (e.Fragen.Count is < 1 or > 100)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Ein Quiz hat 1 bis 100 Fragen.");
        }

        var fragen = new List<Fragenentwurf>();
        for (var i = 0; i < e.Fragen.Count; i++)
        {
            var f = e.Fragen[i];
            var nr = i + 1;
            if (string.IsNullOrWhiteSpace(f.Text))
            {
                throw new FachlicherFehler("ANGABE_FEHLT", $"Frage {nr}: Fragetext fehlt.");
            }

            var optionen = f.Optionen.Where(o => !string.IsNullOrWhiteSpace(o.Text))
                .Select(o => new Optionentwurf(Mehrzeilig(o.Text, 300), f.Art == Quizfragenart.Reihenfolge || o.Richtig)).ToList();
            double? wert = null, toleranz = null;
            var einheit = "";
            switch (f.Art)
            {
                case Quizfragenart.Schaetzfrage:
                    if (f.Wert is not { } w || !double.IsFinite(w))
                    {
                        throw new FachlicherFehler("ANGABE_FEHLT", $"Frage {nr}: Bei einer Schätzfrage fehlt der richtige Wert.");
                    }

                    if (f.Toleranz is < 0 || (f.Toleranz is { } t && !double.IsFinite(t)))
                    {
                        throw new FachlicherFehler("ANGABE_FALSCH", $"Frage {nr}: Die Toleranz darf nicht negativ sein.");
                    }

                    (wert, toleranz, einheit, optionen) = (w, f.Toleranz ?? 0, Kuerzen(f.Einheit ?? "", 12), []);
                    break;
                case Quizfragenart.Reihenfolge:
                    if (optionen.Count is < 2 or > 6)
                    {
                        throw new FachlicherFehler("ANGABE_FEHLT", $"Frage {nr}: 2 bis 6 Elemente zum Anordnen nötig.");
                    }

                    break;
                default:
                    if (optionen.Count is < 2 or > 6)
                    {
                        throw new FachlicherFehler("ANGABE_FEHLT", $"Frage {nr}: 2 bis 6 Antwortmöglichkeiten nötig.");
                    }

                    if (!optionen.Any(o => o.Richtig))
                    {
                        throw new FachlicherFehler("ANGABE_FEHLT", $"Frage {nr}: mindestens eine Antwort muss richtig sein.");
                    }

                    break;
            }

            fragen.Add(new Fragenentwurf(Mehrzeilig(f.Text, 1000), Zeiten.OrderBy(z => Math.Abs(z - f.Sekunden)).First(), Math.Clamp(f.Punktefaktor, 0, 2), optionen,
                f.Art, Mehrzeilig(f.Erklaerung ?? "", 2000), Mehrzeilig(f.Notizen ?? "", 2000), wert, toleranz, einheit));
        }

        return e with { Titel = Kuerzen(e.Titel, 120), Beschreibung = Kuerzen(e.Beschreibung ?? "", 500), Fragen = fragen };
    }

    private static string Kuerzen(string s, int max)
    {
        s = string.Join(' ', (s ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return s.Length > max ? s[..max] : s;
    }

    /// <summary>Wie <see cref="Kuerzen"/>, behält aber Zeilenumbrüche – Frage- und Antworttexte sind Markdown (Listen, Code, Formeln, Bilder).</summary>
    private static string Mehrzeilig(string s, int max)
    {
        s = string.Join('\n', (s ?? "").Replace("\r\n", "\n").Split('\n').Select(z => z.TrimEnd())).Trim('\n', ' ');
        return s.Length > max ? s[..max] : s;
    }

    public async Task<Guid> SpeichernAsync(Quizentwurf entwurf, string? herkunft = null, CancellationToken abbruch = default)
    {
        await LehrkraftAsync(abbruch);
        var e = Bereinigen(entwurf);
        Quiz q;
        Vorgang v;
        if (e.Id is { } id)
        {
            q = await db.Q<Quiz>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Quiz gibt es nicht.");
            if (q.BesitzerPersonId != ausfuehrung.Person)
            {
                throw new FachlicherFehler("KEIN_RECHT", "Nur die Besitzerin oder der Besitzer ändert ein Quiz – bitte eine Kopie anlegen.");
            }

            if (await db.Q<Quizrunde>().AnyAsync(r => r.QuizId == id, abbruch))
            {
                throw new FachlicherFehler("QUIZ_GESPIELT", "Mit diesem Quiz wurde schon gespielt; damit die Auswertungen stimmen, bitte eine Kopie bearbeiten.");
            }

            v = vorgaenge.Neu("Quiz geändert");
            var alteFragen = await db.Q<Quizfrage>().Where(f => f.QuizId == id).ToListAsync(abbruch);
            var alteIds = alteFragen.Select(f => f.Id).ToList();
            db.RemoveRange(await db.Q<Quizantwortoption>().Where(o => alteIds.Contains(o.QuizfrageId)).ToListAsync(abbruch));
            db.RemoveRange(alteFragen);
            q.Titel = e.Titel;
            q.Beschreibung = e.Beschreibung;
            q.FachId = e.FachId;
            q.Geteilt = e.Geteilt;
        }
        else
        {
            v = vorgaenge.Neu(herkunft is null ? "Quiz angelegt" : "Quiz importiert");
            q = new Quiz
            {
                SchuleId = ausfuehrung.Schule, BesitzerPersonId = ausfuehrung.Person, Titel = e.Titel, Beschreibung = e.Beschreibung, FachId = e.FachId, Geteilt = e.Geteilt,
                Herkunft = herkunft, VorgangId = v.Id,
            };
            db.Add(q);
        }

        for (var i = 0; i < e.Fragen.Count; i++)
        {
            var ef = e.Fragen[i];
            var f = new Quizfrage
            {
                QuizId = q.Id, Reihenfolge = i, Text = ef.Text, Sekunden = ef.Sekunden, Punktefaktor = ef.Punktefaktor, Art = ef.Art, Erklaerung = ef.Erklaerung,
                Notizen = ef.Notizen, Wert = ef.Wert, Toleranz = ef.Toleranz, Einheit = ef.Einheit,
            };
            db.Add(f);
            for (var k = 0; k < e.Fragen[i].Optionen.Count; k++)
            {
                db.Add(new Quizantwortoption { QuizfrageId = f.Id, Reihenfolge = k, Text = e.Fragen[i].Optionen[k].Text, Richtig = e.Fragen[i].Optionen[k].Richtig });
            }
        }

        vorgaenge.Bezug(v, "Quiz", q.Id);
        await db.SaveChangesAsync(abbruch);
        return q.Id;
    }

    public async Task<Guid> KopierenAsync(Guid id, CancellationToken abbruch = default)
    {
        var e = await EntwurfAsync(id, abbruch);
        return await SpeichernAsync(e with { Id = null, Titel = $"{e.Titel} (Kopie)", Geteilt = false }, null, abbruch);
    }

    public async Task LoeschenAsync(Guid id, CancellationToken abbruch = default)
    {
        await LehrkraftAsync(abbruch);
        var q = await db.Q<Quiz>().SingleOrDefaultAsync(x => x.Id == id && x.BesitzerPersonId == ausfuehrung.Person, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Nur eigene Quizze lassen sich löschen.");
        if (await db.Q<Quizrunde>().AnyAsync(r => r.QuizId == id, abbruch))
        {
            throw new FachlicherFehler("QUIZ_GESPIELT", "Mit diesem Quiz wurde schon gespielt; es bleibt für die Auswertungen erhalten. Stattdessen „nicht geteilt“ setzen.");
        }

        var fragen = await db.Q<Quizfrage>().Where(f => f.QuizId == id).ToListAsync(abbruch);
        var fids = fragen.Select(f => f.Id).ToList();
        db.RemoveRange(await db.Q<Quizantwortoption>().Where(o => fids.Contains(o.QuizfrageId)).ToListAsync(abbruch));
        db.RemoveRange(fragen);
        db.Remove(q);
        vorgaenge.Bezug(vorgaenge.Neu("Quiz gelöscht", Umkehrbarkeit.NurKorrigierbar), "Quiz", id);
        await db.SaveChangesAsync(abbruch);
    }

    // ---------- Austausch mit Podium (JSON-Export „podium-*.json“) ----------

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private sealed record PodiumOption(string Text, bool IsCorrect);

    /// <summary>Frage im Podium-Format; Kind: "choice" | "estimate" | "order", fehlt bei älteren Exporten (= choice).</summary>
    private sealed record PodiumFrage(string Text, int TimeLimitSeconds, int PointsMultiplier, List<PodiumOption>? Options,
        string? Kind = null, string? Explanation = null, string? Notes = null, double? CorrectValue = null, double? Tolerance = null, string? Unit = null);

    private sealed record PodiumQuiz(int Id, string Title, string? Description, List<PodiumFrage> Questions);

    private static Quizfragenart Art(string? kind) => kind switch { "estimate" => Quizfragenart.Schaetzfrage, "order" => Quizfragenart.Reihenfolge, _ => Quizfragenart.Auswahl };

    private static string Kind(Quizfragenart art) => art switch { Quizfragenart.Schaetzfrage => "estimate", Quizfragenart.Reihenfolge => "order", _ => "choice" };

    /// <summary>Liest einen Podium-Export (JSON) als Entwurf; Fehler werden verständlich gemeldet.</summary>
    public static Quizentwurf AusPodium(string json)
    {
        PodiumQuiz? p;
        try
        {
            p = JsonSerializer.Deserialize<PodiumQuiz>(json, Json);
        }
        catch (JsonException)
        {
            throw new FachlicherFehler("IMPORT_UNLESBAR", "Die Datei ist kein Podium-Export (JSON).");
        }

        if (p?.Questions is null || p.Questions.Count == 0)
        {
            throw new FachlicherFehler("IMPORT_UNLESBAR", "Im Podium-Export stehen keine Fragen.");
        }

        return new Quizentwurf(null, p.Title, p.Description ?? "", null, false,
            p.Questions.Select(q => new Fragenentwurf(q.Text, q.TimeLimitSeconds, q.PointsMultiplier,
                (q.Options ?? []).Select(o => new Optionentwurf(o.Text, o.IsCorrect)).ToList(),
                Art(q.Kind), q.Explanation ?? "", q.Notes ?? "", q.CorrectValue, q.Tolerance, q.Unit ?? "")).ToList());
    }

    public async Task<Guid> ImportierenAsync(string json, CancellationToken abbruch = default) =>
        await SpeichernAsync(AusPodium(json), "Podium-Export", abbruch);

    public async Task<(string Dateiname, string Json)> ExportierenAsync(Guid id, CancellationToken abbruch = default)
    {
        var e = await EntwurfAsync(id, abbruch);
        var p = new PodiumQuiz(0, e.Titel, e.Beschreibung, e.Fragen.Select(f => new PodiumFrage(f.Text, f.Sekunden, f.Punktefaktor,
            f.Optionen.Select(o => new PodiumOption(o.Text, o.Richtig)).ToList(), Kind(f.Art), f.Erklaerung, f.Notizen, f.Wert, f.Toleranz, f.Einheit)).ToList());
        var name = string.Concat(e.Titel.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
        return ($"podium-{name}.json", JsonSerializer.Serialize(p, Json));
    }

    // ---------- Runden ----------

    /// <summary>Lerngruppen, in denen die Person heute unterrichtet (Unterrichtsverteilung, Klassenleitung, Vertretung) – für den Start aus der Stunde.</summary>
    public async Task<IReadOnlyList<(Guid Id, string Name)>> LerngruppenAsync(CancellationToken abbruch = default)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var ids = rollen.Where(r => r.Rolle is Rolle.Unterrichtend or Rolle.Klassenleitung or Rolle.VertretungInStunde).SelectMany(r => r.Bereich).Distinct().ToList();
        return (await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => ids.Contains(a.LerngruppeId)).Select(a => new { a.LerngruppeId, a.Name }).ToListAsync(abbruch))
            .OrderBy(a => a.Name, StringComparer.Ordinal).Select(a => (a.LerngruppeId, a.Name)).ToList();
    }

    /// <summary>
    /// Startet eine Runde (FA-1422): mit Konto nur für eine Lerngruppe, in der die Person unterrichtet; ohne Quiz eine Live-Fragerunde (Blitzfragen).
    /// Erwartet werden alle Mitglieder der Lerngruppe; angezeigt werden sie mit Vorname und Initial. <paramref name="nur"/>: nur diese Fragen
    /// (Nummern ab 0 in Quiz-Reihenfolge, z. B. „heute nur Kapitel 3“); leer = alle.
    /// </summary>
    public async Task<Rundenstart> StartenAsync(Guid? quizId, Guid? lerngruppeId, Quizteilnahmeart art, IReadOnlyCollection<int>? nur = null,
        CancellationToken abbruch = default)
    {
        await LehrkraftAsync(abbruch);
        var titel = "Live-Fragerunde";
        IReadOnlyList<Spielfrage> fragen = [];
        if (quizId is { } qid)
        {
            var q = await SichtbarAsync(qid, abbruch);
            titel = q.Titel;
            fragen = (await FragenAsync(qid, abbruch)).Where((f, i) => nur is not { Count: > 0 } || nur.Contains(i)).Where(f => f.Spielbar).ToList();
            if (fragen.Count == 0)
            {
                throw new FachlicherFehler("QUIZ_LEER", nur is { Count: > 0 }
                    ? "Bitte mindestens eine spielbare Frage auswählen."
                    : "Das Quiz enthält keine spielbaren Fragen.");
            }
        }

        string? gruppenname = null;
        IReadOnlyList<Spielteilnehmer> erwartet = [];
        if (lerngruppeId is { } lg)
        {
            if (!(await LerngruppenAsync(abbruch)).Any(g => g.Id == lg))
            {
                throw new FachlicherFehler("KEIN_RECHT", "Eine Runde lässt sich nur für eine Lerngruppe starten, in der Sie unterrichten.");
            }

            gruppenname = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => a.LerngruppeId == lg).Select(a => a.Name).FirstOrDefaultAsync(abbruch);
            var kinder = await plan.MitgliederAsync(lg, ausfuehrung.Heute, abbruch);
            var namen = await verzeichnis.KurzAsync(kinder, ausfuehrung.Heute, abbruch);
            erwartet = kinder.Select(k => new Spielteilnehmer(k, Anzeige(namen[k]))).OrderBy(t => t.Anzeige, StringComparer.Ordinal).ToList();
        }
        else if (art == Quizteilnahmeart.MitKonto)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Für die Teilnahme mit Konto bitte eine Lerngruppe wählen.");
        }

        var v = vorgaenge.Neu(quizId is null ? "Live-Fragerunde gestartet" : "Quizrunde gestartet");
        var runde = new Quizrunde
        {
            SchuleId = ausfuehrung.Schule, QuizId = quizId, LerngruppeId = lerngruppeId, PersonId = ausfuehrung.Person, Teilnahmeart = art, Beginn = ausfuehrung.Jetzt,
            VorgangId = v.Id,
        };
        db.Add(runde);
        vorgaenge.Bezug(v, "Quizrunde", runde.Id);
        await db.SaveChangesAsync(abbruch);
        return new Rundenstart(runde.Id, ausfuehrung.Schule, titel, art, lerngruppeId, gruppenname, fragen, erwartet, ausfuehrung.Person);
    }

    /// <summary>Anzeige auf der Leinwand: Vorname und Initial des Nachnamens (Datensparsamkeit vor der Klasse).</summary>
    public static string Anzeige(Personenkurz p) => $"{p.Vorname} {(p.Nachname.Length > 0 ? p.Nachname[..1] + "." : "")}".Trim();

    /// <summary>
    /// Speichert das Ergebnis einer Runde (FA-1423). Wird vom Spielablauf nach dem Ende aufgerufen (Ausführung im Namen der Runde): Antworten mit
    /// Konto mit Person, sonst ohne; Blitzfragen immer anonym. Doppelte Aufrufe ändern nichts.
    /// </summary>
    public async Task AbschliessenAsync(Guid rundeId, IReadOnlyList<Rundenantwort> antworten, IReadOnlyList<Blitzergebnis> blitz, CancellationToken abbruch = default)
    {
        var runde = await db.Q<Quizrunde>().SingleAsync(r => r.Id == rundeId, abbruch);
        if (runde.Ende is not null)
        {
            return;
        }

        runde.Ende = ausfuehrung.Jetzt;
        foreach (var a in antworten)
        {
            var qa = new Quizantwort
            {
                QuizrundeId = runde.Id, QuizfrageId = a.FrageId, Millisekunden = Math.Max(0, a.Millisekunden),
                PersonId = runde.Teilnahmeart == Quizteilnahmeart.MitKonto ? a.PersonId : null,
                Zahl = a.Zahl is { } z && double.IsFinite(z) ? z : null,
            };
            db.Add(qa);
            var position = 0;
            foreach (var o in a.Optionen.Distinct())
            {
                db.Add(new Quizantwortwahl { QuizantwortId = qa.Id, QuizantwortoptionId = o, Position = position++ });
            }
        }

        foreach (var b in blitz)
        {
            var f = new Blitzfrage
            {
                QuizrundeId = runde.Id, Text = b.Text, Art = b.Art, Mehrfach = b.Mehrfach, Minimum = b.Minimum, Maximum = b.Maximum, Einheit = b.Einheit, Zeitpunkt = b.Zeitpunkt,
            };
            db.Add(f);
            var optionen = b.Optionen.Select((t, i) => new Blitzfrageoption { BlitzfrageId = f.Id, Reihenfolge = i, Text = t }).ToList();
            db.AddRange(optionen);
            foreach (var a in b.Antworten)
            {
                var ba = new Blitzantwort { BlitzfrageId = f.Id, Zahl = a.Zahl, Text = a.Text };
                db.Add(ba);
                db.AddRange(a.Wahl.Where(i => i >= 0 && i < optionen.Count).Distinct().Select(i => new Blitzantwortwahl { BlitzantwortId = ba.Id, BlitzfrageoptionId = optionen[i].Id }));
            }
        }

        var v = vorgaenge.Neu("Quizrunde beendet, Ergebnis gespeichert", Umkehrbarkeit.NurKorrigierbar, null, runde.SchuleId);
        vorgaenge.Bezug(v, "Quizrunde", runde.Id);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Rundenzeile>> RundenAsync(CancellationToken abbruch = default)
    {
        await LehrkraftAsync(abbruch);
        var runden = await db.Q<Quizrunde>().Where(r => r.SchuleId == ausfuehrung.Schule && r.PersonId == ausfuehrung.Person).OrderByDescending(r => r.Beginn).Take(50)
            .ToListAsync(abbruch);
        var ids = runden.Select(r => r.Id).ToList();
        var teilnehmende = await db.Q<Quizantwort>().Where(a => ids.Contains(a.QuizrundeId)).GroupBy(a => a.QuizrundeId)
            .Select(g => new { g.Key, N = g.Select(a => a.PersonId).Distinct().Count() }).ToDictionaryAsync(x => x.Key, x => x.N, abbruch);
        var titel = await db.Q<Quiz>().Where(q => runden.Select(r => r.QuizId).Contains(q.Id)).ToDictionaryAsync(q => q.Id, q => q.Titel, abbruch);
        var gruppen = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        return runden.Select(r => new Rundenzeile(r.Id, r.QuizId is { } q ? titel.GetValueOrDefault(q, "Quiz") : "Live-Fragerunde",
            r.LerngruppeId is { } g ? gruppen.GetValueOrDefault(g) : null, r.Teilnahmeart, r.Beginn,
            r.Teilnahmeart == Quizteilnahmeart.MitKonto ? teilnehmende.GetValueOrDefault(r.Id) : 0, r.LeistungsnachweisId is not null)).ToList();
    }

    /// <summary>Auswertung (FA-1424): je Frage anonym; mit Konto zusätzlich je Kind mit Notenvorschlag – nur für die Lehrkraft der Runde bzw. mit Leserecht.</summary>
    public async Task<Rundenauswertung> AuswertungAsync(Guid rundeId, CancellationToken abbruch = default)
    {
        var runde = await db.Q<Quizrunde>().SingleOrDefaultAsync(r => r.Id == rundeId && r.SchuleId == ausfuehrung.Schule, abbruch)
                    ?? throw new FachlicherFehler("UNBEKANNT", "Diese Runde gibt es nicht.");
        if (runde.PersonId != ausfuehrung.Person)
        {
            if (runde.LerngruppeId is not { } lg)
            {
                throw new FachlicherFehler("KEIN_RECHT", "Die Auswertung sieht die Lehrkraft der Runde.");
            }

            await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, new Gegenstandsbereich(ausfuehrung.Schule, [lg]), abbruch);
        }

        var fragen = runde.QuizId is { } qid ? await FragenAsync(qid, abbruch) : [];
        var antworten = await db.Q<Quizantwort>().Where(a => a.QuizrundeId == runde.Id).ToListAsync(abbruch);
        var aids = antworten.Select(a => a.Id).ToList();
        // Wahl je Antwort in gelegter Reihenfolge (Position) – für Reihenfolge-Fragen entscheidend
        var wahl = (await db.Q<Quizantwortwahl>().Where(w => aids.Contains(w.QuizantwortId)).ToListAsync(abbruch))
            .OrderBy(w => w.Position).ToLookup(w => w.QuizantwortId, w => w.QuizantwortoptionId);
        bool IstRichtig(Quizantwort a, Spielfrage f) => f.Richtig(wahl[a.Id].ToList(), a.Zahl);

        var auswertung = fragen.Select(f =>
        {
            var zu = antworten.Where(a => a.QuizfrageId == f.Id).ToList();
            var verteilung = f.Art switch
            {
                // Reihenfolge: je Element, wie viele es an die richtige Stelle gelegt haben
                Quizfragenart.Reihenfolge => f.Optionen.Select((o, i) => (o.Text, true, zu.Count(a => wahl[a.Id].ElementAtOrDefault(i) == o.Id))).ToList(),
                Quizfragenart.Schaetzfrage => [],
                _ => f.Optionen.Select(o => (o.Text, o.Richtig, zu.Count(a => wahl[a.Id].Contains(o.Id)))).ToList(),
            };
            var zahlen = zu.Where(a => a.Zahl is not null).Select(a => a.Zahl!.Value).Order().ToList();
            double? median = zahlen.Count == 0 ? null : zahlen.Count % 2 == 1 ? zahlen[zahlen.Count / 2] : (zahlen[zahlen.Count / 2 - 1] + zahlen[zahlen.Count / 2]) / 2;
            return new Fragenauswertung(f.Text, verteilung, zu.Count, zu.Count(a => IstRichtig(a, f)), f.Art, f.Wert, f.Toleranz, f.Einheit, median, f.Erklaerung);
        }).ToList();

        var kinder = new List<Kindergebnis>();
        if (runde.Teilnahmeart == Quizteilnahmeart.MitKonto && runde.LerngruppeId is { } gruppe)
        {
            var tag = DateOnly.FromDateTime(Schulzeit.Lokal(runde.Beginn));
            var mitglieder = await plan.MitgliederAsync(gruppe, tag, abbruch);
            var namen = await verzeichnis.KurzAsync(mitglieder, tag, abbruch);
            var proPerson = antworten.Where(a => a.PersonId is not null).GroupBy(a => a.PersonId!.Value).ToDictionary(g => g.Key,
                g => (IReadOnlyDictionary<int, (bool, int)>)g.Where(a => fragen.Any(f => f.Id == a.QuizfrageId))
                    .ToDictionary(a => fragen.ToList().FindIndex(f => f.Id == a.QuizfrageId), a => (IstRichtig(a, fragen.First(f => f.Id == a.QuizfrageId)), a.Millisekunden)));
            var gesamt = Quizwertung.Gesamt(fragen.Select(f => (f.Sekunden, f.Punktefaktor)).ToList(), proPerson);
            foreach (var k in mitglieder)
            {
                var dabei = gesamt.TryGetValue(k, out var g);
                var (note, tendenz) = Quizwertung.Notenvorschlag(g.Richtig, fragen.Count);
                kinder.Add(new Kindergebnis(k, namen[k].Anzeigename, dabei, g.Punkte, g.Richtig, fragen.Count, dabei ? note : null, dabei ? tendenz : 0));
            }

            kinder = kinder.OrderBy(k => k.Name, StringComparer.Ordinal).ToList();
        }

        var blitz = new List<Blitzergebnis>();
        foreach (var b in await db.Q<Blitzfrage>().Where(b => b.QuizrundeId == runde.Id).OrderBy(b => b.Zeitpunkt).ToListAsync(abbruch))
        {
            var optionen = await db.Q<Blitzfrageoption>().Where(o => o.BlitzfrageId == b.Id).OrderBy(o => o.Reihenfolge).ToListAsync(abbruch);
            var ant = await db.Q<Blitzantwort>().Where(a => a.BlitzfrageId == b.Id).ToListAsync(abbruch);
            var bids = ant.Select(a => a.Id).ToList();
            var bw = (await db.Q<Blitzantwortwahl>().Where(w => bids.Contains(w.BlitzantwortId)).ToListAsync(abbruch)).ToLookup(w => w.BlitzantwortId, w => w.BlitzfrageoptionId);
            blitz.Add(new Blitzergebnis(b.Text, b.Art, b.Mehrfach, b.Minimum, b.Maximum, b.Einheit, b.Zeitpunkt, optionen.Select(o => o.Text).ToList(),
                ant.Select(a => ((IReadOnlyList<int>)bw[a.Id].Select(o => optionen.FindIndex(x => x.Id == o)).ToList(), a.Zahl, a.Text)).ToList()));
        }

        var titel = runde.QuizId is { } id ? await db.Q<Quiz>().Where(q => q.Id == id).Select(q => q.Titel).FirstAsync(abbruch) : "Live-Fragerunde";
        var gruppenname = runde.LerngruppeId is { } l ? await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => a.LerngruppeId == l).Select(a => a.Name).FirstOrDefaultAsync(abbruch) : null;
        return new Rundenauswertung(runde, titel, gruppenname, auswertung, kinder, blitz);
    }

    /// <summary>
    /// Übernimmt eine Runde mit Konto als Lernzielkontrolle (FA-1425): legt den Leistungsnachweis an und trägt die von der Lehrkraft bestätigten Noten
    /// ein; wer nicht teilgenommen hat, bekommt keine Note (nicht teilgenommen). Rechte und Regeln prüft der Leistungsdienst.
    /// </summary>
    public async Task<Guid> UebernehmenAsync(Guid rundeId, Guid fachId, string titel, IReadOnlyList<Notenangabe> noten, CancellationToken abbruch = default)
    {
        var a = await AuswertungAsync(rundeId, abbruch);
        if (a.Runde.Teilnahmeart != Quizteilnahmeart.MitKonto || a.Runde.LerngruppeId is not { } lg)
        {
            throw new FachlicherFehler("NUR_MIT_KONTO", "Nur Runden mit Konto lassen sich ins Notenbuch übernehmen; Spitznamen-Runden bleiben anonym.");
        }

        if (a.Runde.Ende is null)
        {
            throw new FachlicherFehler("RUNDE_LAEUFT", "Die Runde läuft noch.");
        }

        if (a.Runde.LeistungsnachweisId is not null)
        {
            throw new FachlicherFehler("SCHON_UEBERNOMMEN", "Diese Runde steht schon im Notenbuch; Änderungen bitte dort.");
        }

        if (noten.FirstOrDefault(n => n.Note is not null && !a.Kinder.Any(k => k.PersonId == n.PersonId && k.Teilgenommen)) is { } falsch)
        {
            throw new FachlicherFehler("NICHT_TEILGENOMMEN", "Eine Note ist nur für Kinder möglich, die an der Runde teilgenommen haben.");
        }

        var tag = DateOnly.FromDateTime(Schulzeit.Lokal(a.Runde.Beginn));
        var nachweis = await leistung.AnlegenAsync(lg, fachId, tag, Leistungsnachweisart.Lernzielkontrolle, titel, 1, abbruch);
        await leistung.BewertenAsync(nachweis.Id, noten.Where(n => n.Note is not null).ToList(), null, abbruch);
        var runde = await db.Q<Quizrunde>().SingleAsync(r => r.Id == rundeId, abbruch);
        runde.LeistungsnachweisId = nachweis.Id;
        await db.SaveChangesAsync(abbruch);
        return nachweis.Id;
    }

    /// <summary>
    /// Schul-Tablets der Lerngruppe öffnen die Runde selbst (FA-1426): Befehl „Adresse öffnen“ an alle eingerichteten Schulgeräte der Kinder, nicht an
    /// Privatgeräte. Liefert die Zahl der Geräte; Kinder ohne Gerät treten über die Schüler-App oder einen Schulrechner bei.
    /// </summary>
    public async Task<int> TabletsOeffnenAsync(Guid rundeId, string adresse, CancellationToken abbruch = default)
    {
        var runde = await db.Q<Quizrunde>().SingleOrDefaultAsync(r => r.Id == rundeId && r.PersonId == ausfuehrung.Person, abbruch)
                    ?? throw new FachlicherFehler("UNBEKANNT", "Diese Runde gibt es nicht.");
        if (runde.Teilnahmeart != Quizteilnahmeart.MitKonto || runde.LerngruppeId is not { } lg)
        {
            return 0;
        }

        var geraete = (await bildschirm.GeraeteAsync(lg, abbruch)).Where(g => g.Eingerichtet && g.Eigentumsmodell != Domain.Geraete.Eigentumsmodell.Privatgeraet)
            .Select(g => g.GeraetId).Distinct().ToList();
        if (geraete.Count == 0)
        {
            return 0;
        }

        var v = vorgaenge.Neu("Podium-Runde auf Tablets geöffnet");
        vorgaenge.Bezug(v, "Quizrunde", runde.Id);
        foreach (var g in geraete)
        {
            db.Add(new Domain.Geraete.Geraetebefehl { GeraetId = g, Art = Domain.Geraete.Geraetebefehlsart.AdresseOeffnen, Parameter = adresse, VorgangId = v.Id, Erteilt = v.Zeitpunkt });
        }

        await db.SaveChangesAsync(abbruch);
        signal.Wecken(geraete);
        return geraete.Count;
    }

    // ---------- Bilder in Fragen ----------

    private const int HoechstBild = 5 * 1024 * 1024;

    /// <summary>Bildtyp an den ersten Bytes erkennen (kein SVG – das könnte Skripte enthalten).</summary>
    public static (string Endung, string Typ)? Bildtyp(ReadOnlySpan<byte> b) =>
        b.Length >= 8 && b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) ? ("png", "image/png") :
        b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF ? ("jpg", "image/jpeg") :
        b.Length >= 6 && (b[..6].SequenceEqual("GIF87a"u8) || b[..6].SequenceEqual("GIF89a"u8)) ? ("gif", "image/gif") :
        b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8) ? ("webp", "image/webp") : null;

    /// <summary>
    /// Legt ein Bild für eine Quizfrage ab (PNG, JPEG, GIF, WebP bis 5 MB) und liefert den Markdown-Verweis. Inhalt einmal je Schule
    /// (<see cref="Domain.Dateien.Dateiinhalt"/>), abrufbar über einen zufälligen Schlüssel – auch für Geräte in Spitznamen-Runden.
    /// </summary>
    public async Task<string> BildAblegenAsync(byte[] daten, string? name = null, CancellationToken abbruch = default)
    {
        await LehrkraftAsync(abbruch);
        if (daten.Length is 0 or > HoechstBild)
        {
            throw new FachlicherFehler("ZU_GROSS", "Bilder sind höchstens 5 MB groß.");
        }

        if (Bildtyp(daten) is not { } typ)
        {
            throw new FachlicherFehler("FORMAT", "Bitte ein Bild als PNG, JPEG, GIF oder WebP.");
        }

        var pruefsumme = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(daten));
        var inhalt = await db.Q<Domain.Dateien.Dateiinhalt>().FirstOrDefaultAsync(i => i.SchuleId == ausfuehrung.Schule && i.Pruefsumme == pruefsumme, abbruch);
        if (inhalt is null)
        {
            inhalt = new Domain.Dateien.Dateiinhalt { SchuleId = ausfuehrung.Schule, Pruefsumme = pruefsumme, Groesse = daten.Length, Daten = daten };
            db.Add(inhalt);
        }

        var v = vorgaenge.Neu("Bild für ein Quiz abgelegt");
        var bild = new Quizbild
        {
            SchuleId = ausfuehrung.Schule, BesitzerPersonId = ausfuehrung.Person, DateiinhaltId = inhalt.Id, Inhaltstyp = typ.Typ, VorgangId = v.Id,
            Schluessel = $"{Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16))}.{typ.Endung}",
        };
        db.Add(bild);
        vorgaenge.Bezug(v, nameof(Quizbild), bild.Id);
        await db.SaveChangesAsync(abbruch);
        var alt = string.IsNullOrWhiteSpace(name) ? "" : Path.GetFileNameWithoutExtension(name).Replace("[", "").Replace("]", "");
        return $"![{alt}](api/media/{bild.Schluessel})";
    }

    /// <summary>Bild über den Schlüssel abrufen (ohne Anmeldung: Geräte der Teilnehmenden; der Schlüssel ist nicht erratbar).</summary>
    public async Task<(byte[] Daten, string Typ)?> BildAsync(string schluessel, CancellationToken abbruch = default)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(schluessel, "^[a-f0-9]{32}\\.(png|jpg|gif|webp)$"))
        {
            return null;
        }

        var b = await db.Q<Quizbild>().Where(x => x.Schluessel == schluessel)
            .Join(db.Q<Domain.Dateien.Dateiinhalt>(), x => x.DateiinhaltId, i => i.Id, (x, i) => new { i.Daten, x.Inhaltstyp }).FirstOrDefaultAsync(abbruch);
        return b is null ? null : (b.Daten, b.Inhaltstyp);
    }

    /// <summary>Darf diese Person einer Runde mit Konto beitreten? (Mitglied der Lerngruppe am Tag der Runde.)</summary>
    public async Task<bool> DarfBeitretenAsync(Guid lerngruppeId, Guid personId, CancellationToken abbruch = default) =>
        (await plan.MitgliederAsync(lerngruppeId, ausfuehrung.Heute, abbruch)).Contains(personId);
}
