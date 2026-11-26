using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Planung;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Planung;
using Haerte = SchulPerfekt.Domain.Planung.Haerte;

namespace SchulPerfekt.Application.Stundenplan;

/// <summary>Eine Planvariante (FA-319): Entwurf mit Kennzahlen des Fairnessmodells, Verletzungen weicher Ziele und Unterschieden zum geltenden Plan.</summary>
public sealed record Planvariante(Guid LaufId, Guid? PlanstandId, int Startwert, bool Loesbar, long Zielwert, bool Optimal, TimeSpan Dauer,
    IReadOnlyList<Lehrkraftkennzahl> Lehrkraefte, IReadOnlyList<Klassenkennzahl> Klassen, IReadOnlyList<string> Verletzungen, int Unterschiede,
    IReadOnlyList<string> Widerspruch, IReadOnlyList<string> Lockerungen, IReadOnlyList<Raumkennzahl> Raeume, IReadOnlyList<Regelstand> Regeln);

/// <summary>Rahmen des Planers zur Anzeige (FA-325, FA-326): Räume mit Merkmal oder Nutzungszeiten und die Fächergruppen der Schule.</summary>
public sealed record Planrahmen(IReadOnlyList<Planraum> Raeume, IReadOnlyDictionary<string, IReadOnlyList<string>> Faechergruppen);

/// <summary>
/// Eigener Stundenplaner (UC-311 bis UC-313, FA-306, FA-316 bis FA-319): baut aus Unterrichtsverteilung, Zeitraster und den angenommenen Regeln
/// (Wünsche, die die KI aus Freitext formuliert und Menschen geprüft haben, sowie Schulregeln) ein Modell, lässt CP-SAT Varianten rechnen und legt
/// jede lösbare Variante als Planstand-Entwurf ab. Freigegeben wird wie beim Import über <see cref="StundenplanDienst.FreigebenAsync"/> – der
/// Planer entscheidet nichts selbst. Kennzahlen werden zur Laufzeit aus den Planeinträgen berechnet, nicht gespeichert.
/// </summary>
public sealed class StundenplanerDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    private sealed record Modell(Stundenplanproblem Problem, Guid SchuljahrId, IReadOnlyDictionary<Guid, Guid?> Raeume, IReadOnlyList<Guid> Regelversionen);

    /// <summary>Planungsmodell zum Stichtag (FA-311); ohne Unterrichtsverteilung oder Raster eine erklärende Meldung.</summary>
    private async Task<Modell> ModellAsync(DateOnly ab, IReadOnlyList<Regelwerte>? zusatz, CancellationToken abbruch)
    {
        var schule = ausfuehrung.Schule;
        var sj = await plan.SchuljahrAsync(schule, ab, abbruch) ?? throw new FachlicherFehler("KEIN_SCHULJAHR", $"Für den {ab:dd.MM.yyyy} ist kein Schuljahr angelegt.");
        var stunden = (await plan.ZeitfensterAsync(schule, ab, abbruch)).Keys.DefaultIfEmpty(0).Max();
        if (stunden == 0)
        {
            throw new FachlicherFehler("KEIN_RASTER", "Für diesen Tag ist kein Zeitraster mit Unterrichtsstunden hinterlegt.");
        }

        var gruppen = await (from g in db.Q<Lerngruppe>().Where(g => g.SchuljahrId == sj.Id)
                             join a in db.Gueltig<Lerngruppenangaben>(ab) on g.Id equals a.LerngruppeId
                             select new { g.Id, g.Art, a.Name, a.Jahrgang, a.KlassenraumId }).ToListAsync(abbruch);
        var klassen = gruppen.Where(g => g.Art == Lerngruppenart.Klasse).ToDictionary(g => g.Id);
        var ableitungen = (await db.Gueltig<Lerngruppenableitung>(ab).ToListAsync(abbruch)).ToLookup(a => a.LerngruppeId, a => a.QuellKlasseId);
        var unterrichte = await db.Q<Domain.Stundenplan.Unterricht>().Where(u => u.SchuljahrId == sj.Id).ToListAsync(abbruch);
        var uids = unterrichte.Select(u => u.Id).ToList();
        var umfang = await db.Gueltig<Unterrichtsumfang>(ab).Where(x => uids.Contains(x.UnterrichtId)).ToDictionaryAsync(x => x.UnterrichtId, x => x.Wochenstunden, abbruch);
        var lg = (await db.Gueltig<UnterrichtLerngruppe>(ab).Where(x => uids.Contains(x.UnterrichtId)).ToListAsync(abbruch)).ToLookup(x => x.UnterrichtId, x => x.LerngruppeId);
        var lk = (await db.Gueltig<UnterrichtLehrkraft>(ab).Where(x => uids.Contains(x.UnterrichtId)).ToListAsync(abbruch)).ToLookup(x => x.UnterrichtId, x => x.PersonId);
        var faecher = await db.Gueltig<Fachangaben>(ab).ToDictionaryAsync(f => f.FachId, f => f.Kuerzel, abbruch);
        var raumarten = await db.Gueltig<Raumangaben>(ab).ToDictionaryAsync(r => r.RaumId, r => r.Art, abbruch);
        var tage = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        var rahmen = await RahmenAsync(ab, tage, abbruch);

        // Räume aus dem geltenden Plan: Fachräume und Hallen sind feste, geteilte Räume; sonst der Klassenraum
        var geltend = await plan.PlanstandAsync(schule, ab, abbruch);
        var bisher = geltend is null ? [] : await db.Q<Planeintrag>().Where(e => e.PlanstandId == geltend.Id).ToListAsync(abbruch);
        var raeume = new Dictionary<Guid, Guid?>();
        var liste = new List<Planunterricht>();
        foreach (var u in unterrichte.Where(u => umfang.ContainsKey(u.Id) && lg[u.Id].Any() && lk[u.Id].Any()))
        {
            var betroffen = lg[u.Id].SelectMany(g => klassen.ContainsKey(g) ? [g] : ableitungen[g].DefaultIfEmpty(g)).Distinct().ToList();
            var raum = bisher.Where(e => e.UnterrichtId == u.Id && e.RaumId is not null).GroupBy(e => e.RaumId).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
            var fest = raum is { } r && raumarten.GetValueOrDefault(r) is not Raumart.Klassenraum ? raum : null;
            raeume[u.Id] = raum ?? (betroffen.Count == 1 && klassen.TryGetValue(betroffen[0], out var k) ? k.KlassenraumId : null);
            var jahrgang = betroffen.Select(b => klassen.GetValueOrDefault(b)?.Jahrgang).FirstOrDefault(j => j is not null);
            var name = string.Join("/", betroffen.Select(b => klassen.GetValueOrDefault(b)?.Name ?? gruppen.FirstOrDefault(g => g.Id == b)?.Name ?? "?"));
            liste.Add(new Planunterricht(u.Id, $"{name} {faecher.GetValueOrDefault(u.FachId, "?")}", (int)Math.Round(umfang[u.Id]), lk[u.Id].Distinct().ToList(), betroffen,
                faecher.GetValueOrDefault(u.FachId, "?"), jahrgang, fest, u.Kopplung));
        }

        if (liste.Count == 0)
        {
            throw new FachlicherFehler("KEINE_VERTEILUNG", "Für dieses Schuljahr gibt es keine Unterrichtsverteilung mit Wochenstunden (Seite „Stundenplan“, Soll/Ist).");
        }

        var kuerzel = await verzeichnis.KuerzelAsync(schule, ab, abbruch);
        var personen = liste.SelectMany(u => u.Lehrkraefte).Distinct().Select(p => new Planperson(p, kuerzel.GetValueOrDefault(p, "?"))).ToList();
        var planklassen = liste.SelectMany(u => u.Klassen).Distinct()
            .Select(k => new Planklasse(k, klassen.GetValueOrDefault(k)?.Name ?? gruppen.FirstOrDefault(g => g.Id == k)?.Name ?? "?")).ToList();
        var (regeln, versionen) = await RegelnAsync(ab, abbruch);
        return new Modell(new Stundenplanproblem(liste, personen, planklassen, tage, stunden, [.. regeln, .. zusatz ?? []], Raeume: rahmen.Raeume,
            Faechergruppen: rahmen.Faechergruppen), sj.Id, raeume, versionen);
    }

    /// <summary>
    /// Räume mit Merkmal oder Nutzungszeiten (FA-325) und Fächergruppen (FA-326) zum Stichtag. Nutzungszeiten werden auf das Zeitraster abgebildet:
    /// Eine Stunde ist nutzbar, wenn sie ganz in einem Zeitfenster des Raums liegt („Di ab 10:00“ → ab der Stunde, die um 10:00 oder später beginnt).
    /// </summary>
    private async Task<Planrahmen> RahmenAsync(DateOnly ab, IReadOnlyList<DayOfWeek> tage, CancellationToken abbruch)
    {
        var schule = ausfuehrung.Schule;
        var fenster = await plan.ZeitfensterAsync(schule, ab, abbruch);
        var raumliste = await (from r in db.Q<Raum>().Where(r => r.SchuleId == schule)
                               join a in db.Gueltig<Raumangaben>(ab) on r.Id equals a.RaumId
                               select new { a.RaumId, a.Name }).ToListAsync(abbruch);
        var ids = raumliste.Select(r => r.RaumId).ToList();
        var merkmale = (await db.Gueltig<Raummerkmal>(ab).Where(m => ids.Contains(m.RaumId)).ToListAsync(abbruch)).ToLookup(m => m.RaumId, m => m.Merkmal);
        var zeiten = (await db.Gueltig<Raumverfuegbarkeit>(ab).Where(z => ids.Contains(z.RaumId)).ToListAsync(abbruch)).ToLookup(z => z.RaumId);
        var planraeume = raumliste.Where(r => merkmale[r.RaumId].Any() || zeiten[r.RaumId].Any()).OrderBy(r => r.Name, StringComparer.Ordinal).Select(r =>
        {
            var z = zeiten[r.RaumId].ToList();
            IReadOnlySet<(DayOfWeek, int)>? nutzbar = z.Count == 0 ? null
                : tage.SelectMany(t => fenster.Where(f => z.Any(w => w.Wochentag == t && w.Beginn <= f.Value.Beginn && f.Value.Ende <= w.Ende)).Select(f => (t, f.Key))).ToHashSet();
            return new Planraum(r.RaumId, r.Name, merkmale[r.RaumId].Order(StringComparer.Ordinal).ToList(), nutzbar, z.Count == 0 ? null : Zeitentext(z, fenster));
        }).ToList();

        var gruppen = await (from g in db.Q<Faechergruppe>().Where(g => g.SchuleId == schule)
                             join n in db.Gueltig<Faechergruppenangaben>(ab) on g.Id equals n.FaechergruppeId
                             join gf in db.Gueltig<Faechergruppenfach>(ab) on g.Id equals gf.FaechergruppeId
                             join f in db.Gueltig<Fachangaben>(ab) on gf.FachId equals f.FachId
                             select new { n.Name, f.Kuerzel }).ToListAsync(abbruch);
        return new Planrahmen(planraeume, gruppen.GroupBy(g => g.Name).ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.Kuerzel).Order(StringComparer.Ordinal).ToList()));
    }

    /// <summary>Nutzungszeiten in Klartext, z. B. „Mo; Di ab 10:00; Fr (Hallenbelegungsplan der Stadt)“.</summary>
    internal static string Zeitentext(IReadOnlyList<Raumverfuegbarkeit> zeiten, IReadOnlyDictionary<int, (TimeOnly Beginn, TimeOnly Ende)> fenster)
    {
        var tagBeginn = fenster.Count == 0 ? new TimeOnly(8, 0) : fenster.Values.Min(f => f.Beginn);
        var tagEnde = fenster.Count == 0 ? new TimeOnly(13, 0) : fenster.Values.Max(f => f.Ende);
        string Kurz(DayOfWeek t) => Bausteinkatalog.TageText([t]);
        var teile = zeiten.OrderBy(z => ((int)z.Wochentag + 6) % 7).ThenBy(z => z.Beginn).Select(z => (z.Beginn <= tagBeginn, z.Ende >= tagEnde) switch
        {
            (true, true) => Kurz(z.Wochentag),
            (false, true) => $"{Kurz(z.Wochentag)} ab {z.Beginn:H:mm}",
            (true, false) => $"{Kurz(z.Wochentag)} bis {z.Ende:H:mm}",
            _ => $"{Kurz(z.Wochentag)} {z.Beginn:H:mm}–{z.Ende:H:mm}",
        });
        var quellen = zeiten.Select(z => z.Quelle).Where(q => !string.IsNullOrWhiteSpace(q)).Distinct().ToList();
        return string.Join("; ", teile) + (quellen.Count > 0 ? $" ({string.Join(", ", quellen)})" : "");
    }

    /// <summary>Rahmen zur Anzeige im Planer (Räume, Hallenzeiten, Fächergruppen).</summary>
    public async Task<Planrahmen> RahmenAsync(DateOnly ab, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stundenplan, Schulbereich, abbruch);
        return await RahmenAsync(ab, [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday], abbruch);
    }

    /// <summary>Fächergruppe anlegen oder ihre Fächer ab einem Tag ändern (FA-326), z. B. „Hauptfächer“ = D, M.</summary>
    public async Task<Guid> FaechergruppeSetzenAsync(string name, IReadOnlyList<string> kuerzel, DateOnly ab, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stundenplan, Schulbereich, abbruch);
        name = name.Trim();
        var faecher = await (from f in db.Q<Fach>().Where(f => f.SchuleId == ausfuehrung.Schule)
                             join a in db.Gueltig<Fachangaben>(ab) on f.Id equals a.FachId
                             select new { a.FachId, a.Kuerzel }).ToListAsync(abbruch);
        var unbekannt = kuerzel.Where(k => !faecher.Any(f => f.Kuerzel == k)).ToList();
        if (name.Length == 0 || kuerzel.Count == 0 || unbekannt.Count > 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", unbekannt.Count > 0 ? $"Unbekannte Fächer: {string.Join(", ", unbekannt)}." : "Bitte Namen und Fächer angeben.");
        }

        var v = vorgaenge.Neu("Fächergruppe gesetzt");
        var id = await (from g in db.Q<Faechergruppe>().Where(g => g.SchuleId == ausfuehrung.Schule)
                        join n in db.Gueltig<Faechergruppenangaben>(ab) on g.Id equals n.FaechergruppeId
                        where n.Name == name
                        select (Guid?)g.Id).FirstOrDefaultAsync(abbruch);
        if (id is null)
        {
            var g = new Faechergruppe { SchuleId = ausfuehrung.Schule };
            db.Add(g);
            db.Add(Zeitachse.Erfassen(new Faechergruppenangaben { FaechergruppeId = g.Id, Name = name }, ab, null, v));
            id = g.Id;
        }

        var soll = faecher.Where(f => kuerzel.Contains(f.Kuerzel)).Select(f => f.FachId).ToHashSet();
        var bisher = await db.Q<Faechergruppenfach>().Where(x => x.FaechergruppeId == id).ToListAsync(abbruch);
        foreach (var fach in bisher.Where(x => x.IstAktuell && x.GiltAm(ab)).Select(x => x.FachId).Except(soll).ToList())
        {
            db.Anwenden(Zeitachse.Setzen(bisher.Where(x => x.FachId == fach), null, ab, null, v, Erfassungsart.AenderungAbDatum));
        }

        foreach (var fach in soll.Where(f => !bisher.Any(x => x.FachId == f && x.IstAktuell && x.GiltAm(ab))))
        {
            db.Add(Zeitachse.Erfassen(new Faechergruppenfach { FaechergruppeId = id.Value, FachId = fach }, ab, null, v));
        }

        vorgaenge.Bezug(v, nameof(Faechergruppe), id.Value);
        await db.SaveChangesAsync(abbruch);
        return id.Value;
    }

    /// <summary>Angenommene bzw. abgeschwächte Regeln, deren Baustein für den Stundenplan gilt (FA-315: ohne Freigabe kein Lauf).</summary>
    private async Task<(List<Regelwerte>, List<Guid>)> RegelnAsync(DateOnly tag, CancellationToken abbruch)
    {
        var stundenplan = Bausteinkatalog.Alle.Where(b => b.Stundenplan).Select(b => b.Name).ToList();
        var versionen = await (from r in db.Q<Regel>().Where(r => r.SchuleId == ausfuehrung.Schule)
                               join v in db.Gueltig<Regelversion>(tag) on r.Id equals v.RegelId
                               where (v.Status == Regelstatus.Angenommen || v.Status == Regelstatus.Abgeschwaecht) && stundenplan.Contains(v.Baustein)
                               select v).ToListAsync(abbruch);
        var vids = versionen.Select(v => v.Id).ToList();
        var parameter = await db.Q<Regelparameter>().Where(p => vids.Contains(p.RegelversionId)).ToListAsync(abbruch);
        return (versionen.Select(v => new Regelwerte(v.RegelId, v.Baustein, v.Haerte == Haerte.Hart ? Planung.Haerte.Hart : Planung.Haerte.Weich, (Gewicht)(int)v.Gewicht,
            parameter.Where(p => p.RegelversionId == v.Id).ToDictionary(p => p.Name, p => p.Wert), v.QuelleText, v.Vertraulich)).ToList(), vids);
    }

    /// <summary>
    /// Varianten rechnen (UC-312): je Variante ein Startwert; lösbare Varianten werden Planstand-Entwürfe (Herkunft „Planer“), unlösbare erklären den
    /// Widerspruch mit Lockerungsvorschlägen. Jeder Lauf ist reproduzierbar gespeichert (Startwert, Regelversionen, Wissenszeit, FA-317).
    /// </summary>
    public async Task<IReadOnlyList<Planvariante>> PlanenAsync(DateOnly gueltigAb, int varianten = 1, double zeitgrenzeSekunden = 20, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stundenplan, Schulbereich, abbruch);
        var modell = await ModellAsync(gueltigAb, null, abbruch);
        var geltend = await plan.PlanstandAsync(ausfuehrung.Schule, gueltigAb, abbruch);
        var ergebnis = new List<Planvariante>();
        for (var i = 0; i < Math.Clamp(varianten, 1, 3); i++)
        {
            var startwert = 4711 + i * 97;
            var p = modell.Problem with { Startwert = startwert, ZeitgrenzeSekunden = zeitgrenzeSekunden };
            var e = await Task.Run(() => Stundenplanloeser.Loesen(p), abbruch);
            var v = vorgaenge.Neu(e.Loesbar ? $"Stundenplan-Variante {i + 1} berechnet (Entwurf)" : "Stundenplan nicht lösbar", Umkehrbarkeit.Umkehrbar);
            Planstand? stand = null;
            if (e.Loesbar)
            {
                var nummer = await db.Q<Planstand>().Where(x => x.SchuljahrId == modell.SchuljahrId).MaxAsync(x => (int?)x.Nummer, abbruch) ?? 0;
                stand = new Planstand
                {
                    SchuleId = ausfuehrung.Schule, SchuljahrId = modell.SchuljahrId, Nummer = nummer + 1, GueltigAb = gueltigAb, Status = Planstatus.Entwurf,
                    Herkunft = Planherkunft.Planer, VorgaengerId = geltend?.Id, ErstelltDurchId = v.Id,
                };
                db.Add(stand);
                foreach (var l in e.Lagen)
                {
                    db.Add(new Planeintrag
                    {
                        PlanstandId = stand.Id, UnterrichtId = l.UnterrichtId, Wochentag = l.Tag, Stunde = l.Stunde, RaumId = l.Raum ?? modell.Raeume.GetValueOrDefault(l.UnterrichtId),
                        Wochenregel = Wochenregel.JedeWoche,
                    });
                }

                vorgaenge.Bezug(v, nameof(Planstand), stand.Id);
            }

            var lauf = new Planungslauf
            {
                SchuleId = ausfuehrung.Schule, Aufgabe = Planungsaufgabe.Stundenplan, Datum = gueltigAb, Wissenszeit = v.Zeitpunkt, Verfahren = e.Verfahren,
                Startwert = startwert, Dauer = e.Dauer, Zielwert = e.Zielwert, Status = e.Loesbar ? Laufstatus.Gelaufen : Laufstatus.Unloesbar, VorgangId = v.Id,
                PlanstandId = stand?.Id,
            };
            db.Add(lauf);
            foreach (var r in modell.Regelversionen)
            {
                db.Add(new Laufregel { LaufId = lauf.Id, RegelversionId = r });
            }

            foreach (var w in e.Verletzungen)
            {
                db.Add(new Verletzung { LaufId = lauf.Id, PersonId = w.PersonId, Gewicht = (Gewichtsstufe)(int)w.Gewicht, Text = w.Text });
            }

            await db.SaveChangesAsync(abbruch);
            var unterschiede = stand is null ? 0 : (await plan.VergleichenAsync(geltend?.Id, stand.Id, abbruch)).Count;
            ergebnis.Add(new Planvariante(lauf.Id, stand?.Id, startwert, e.Loesbar, e.Zielwert, e.Optimal, e.Dauer, e.Lehrkraefte, e.Klassen,
                e.Verletzungen.Select(x => x.Text).ToList(), unterschiede, e.Widerspruch, e.Lockerungen, e.Raeume ?? [], e.Regeln ?? []));
            if (!e.Loesbar)
            {
                break; // weitere Startwerte ändern an einem Widerspruch nichts
            }
        }

        return ergebnis;
    }

    /// <summary>Kennzahlen eines beliebigen Planstands (auch importiert) nach dem Fairnessmodell (FA-313), zur Laufzeit berechnet.</summary>
    public async Task<(IReadOnlyList<Lehrkraftkennzahl> Lehrkraefte, IReadOnlyList<Klassenkennzahl> Klassen, IReadOnlyList<string> Befunde)> KennzahlenAsync(Guid planstandId,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stundenplan, Schulbereich, abbruch);
        var stand = await db.Q<Planstand>().SingleOrDefaultAsync(p => p.Id == planstandId && p.SchuleId == ausfuehrung.Schule, abbruch)
                    ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Planstand gibt es nicht.");
        var modell = await ModellAsync(stand.GueltigAb, null, abbruch);
        var lagen = await db.Q<Planeintrag>().Where(e => e.PlanstandId == stand.Id).Select(e => new Planlage(e.UnterrichtId, e.Wochentag, e.Stunde, e.RaumId)).ToListAsync(abbruch);
        var bekannt = modell.Problem.Unterrichte.Select(u => u.Id).ToHashSet();
        var (l, k) = Stundenplanloeser.Kennzahlen(modell.Problem, lagen.Where(x => bekannt.Contains(x.UnterrichtId)).ToList());
        return (l, k, Stundenplanpruefer.Pruefen(modell.Problem, lagen.Where(x => bekannt.Contains(x.UnterrichtId)).ToList()));
    }

    /// <summary>Lauf und Entwürfe der Planer-Varianten zum Stichtag, neueste zuerst.</summary>
    public async Task<IReadOnlyList<(Planungslauf Lauf, IReadOnlyList<string> Verletzungen)>> LaeufeAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stundenplan, Schulbereich, abbruch);
        var laeufe = await db.Q<Planungslauf>().Where(l => l.SchuleId == ausfuehrung.Schule && l.Aufgabe == Planungsaufgabe.Stundenplan)
            .OrderByDescending(l => l.Wissenszeit).Take(10).ToListAsync(abbruch);
        var ids = laeufe.Select(l => l.Id).ToList();
        var verletzungen = (await db.Q<Verletzung>().Where(v => ids.Contains(v.LaufId)).ToListAsync(abbruch)).ToLookup(v => v.LaufId, v => v.Text);
        return laeufe.Select(l => (l, (IReadOnlyList<string>)verletzungen[l.Id].ToList())).ToList();
    }
}
