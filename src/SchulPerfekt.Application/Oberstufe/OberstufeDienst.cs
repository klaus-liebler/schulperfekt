using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Oberstufe;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Fachregeln;
using SchulPerfekt.Planung;

namespace SchulPerfekt.Application.Oberstufe;

public sealed record Angebotsvorgabe(string Kuerzel, bool LkMoeglich);

public sealed record Verfahrenszeile(Guid Id, string Titel, string Stufe, string Stufengruppe, DateOnly WahlBis, bool Offen, bool Uebernommen, bool Leitung);

public sealed record Kurswahlzeile(Guid FachId, string Kuerzel, string Name, string Aufgabenfeld, bool LkMoeglich, Kursart? Gewaehlt, bool Schriftlich);

public sealed record Kurswahlansicht(Guid VerfahrenId, string Titel, string Stufe, DateOnly WahlBis, bool Offen, string Name, IReadOnlyList<Kurswahlzeile> Faecher,
    IReadOnlyList<Belegbefund> Befunde, int Wochenstunden, string Quelle);

public sealed record Wahlstand(Guid PersonId, string Name, int Faecher, int Lk, int Wochenstunden, int OffeneRegeln, IReadOnlyList<string> Offene);

public sealed record Kursvorschau(IReadOnlyList<(string Name, string Fach, string Kursart, string Schiene, int Mitglieder)> Kurse, IReadOnlyList<string> Kollisionen,
    IReadOnlyList<string> Befunde);

public sealed record Klausurtermin(Guid KursId, string Kurs, DateOnly Datum, int Teilnehmer);

/// <summary>
/// Gymnasiale Oberstufe (FA-308, FA-602): Kurswahlverfahren je Jahrgangsstufe, Wahl durch die Schülerinnen und Schüler mit Belegprüfung aus dem
/// Landesprofil (Regeln mit Quelle, ⚑ prüfen), Übersicht für Stufenleitung und Beratung, Kursbildung über Schienen (CP-SAT) mit Übernahme als
/// Kurs-Lerngruppen samt Unterricht (Kopplung = Schiene), Klausurplan-Vorschlag mit Übernahme als Leistungsnachweise „Klausur“. Die
/// Jahrgangsstufe ist eine Lerngruppe (Art Klasse, z. B. „Q1“); ihre Klassenleitung ist die Stufenleitung.
/// </summary>
public sealed class OberstufeDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, Schulregeln regeln)
{
    private Gegenstandsbereich Stufe(Guid gruppe, Guid? person = null) => new(ausfuehrung.Schule, [gruppe], person);

    private async Task<Oberstufenvorgabe> VorgabeAsync(CancellationToken abbruch) =>
        (await regeln.ProfilAsync(ausfuehrung.Schule, abbruch)).Oberstufe
        ?? throw new FachlicherFehler("KEINE_OBERSTUFE", "Das Landesprofil dieser Schule enthält keine Regeln für die gymnasiale Oberstufe.");

    private async Task<Dictionary<Guid, (string Kuerzel, string Name)>> FaecherAsync(CancellationToken abbruch) =>
        await (from f in db.Q<Fach>().Where(f => f.SchuleId == ausfuehrung.Schule)
               join a in db.Gueltig<Fachangaben>(ausfuehrung.Heute) on f.Id equals a.FachId
               select new { f.Id, a.Kuerzel, a.Name }).ToDictionaryAsync(x => x.Id, x => (x.Kuerzel, x.Name), abbruch);

    // ---------- Verfahren ----------

    public async Task<Guid> VerfahrenAnlegenAsync(Guid stufengruppe, Guid schuljahrId, string stufe, string titel, DateOnly wahlBis, int schienenLk, int schienenGk,
        IReadOnlyList<Angebotsvorgabe> angebote, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Kurswahl, Stufe(stufengruppe), abbruch);
        var vorgabe = await VorgabeAsync(abbruch);
        if (!vorgabe.Stufen.Any(s => s.Kuerzel == stufe))
        {
            throw new FachlicherFehler("STUFE_UNBEKANNT", $"Die Stufe „{stufe}“ gibt es laut Landesprofil nicht ({string.Join(", ", vorgabe.Stufen.Select(s => s.Kuerzel))}).");
        }

        if (string.IsNullOrWhiteSpace(titel) || angebote.Count == 0 || schienenLk < 1 || schienenGk < 1)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Titel, Fächerangebot und Zahl der Schienen angeben.");
        }

        var faecher = await FaecherAsync(abbruch);
        var v = vorgaenge.Neu("Kurswahlverfahren angelegt");
        var verfahren = new Kurswahlverfahren
        {
            SchuleId = ausfuehrung.Schule, SchuljahrId = schuljahrId, StufengruppeId = stufengruppe, Stufe = stufe, Titel = titel.Trim(), WahlBis = wahlBis,
            SchienenLk = schienenLk, SchienenGk = schienenGk, VorgangId = v.Id,
        };
        db.Add(verfahren);
        foreach (var a in angebote)
        {
            var fach = faecher.FirstOrDefault(f => f.Value.Kuerzel == a.Kuerzel);
            if (fach.Key == Guid.Empty)
            {
                throw new FachlicherFehler("FACH_UNBEKANNT", $"Das Fach „{a.Kuerzel}“ gibt es an dieser Schule nicht.");
            }

            var lk = a.LkMoeglich && vorgabe.Faecher.Any(f => f.Fach == a.Kuerzel && f.Leistungskurs);
            db.Add(new Kurswahlangebot { KurswahlverfahrenId = verfahren.Id, FachId = fach.Key, LkMoeglich = lk });
        }

        vorgaenge.Bezug(v, nameof(Kurswahlverfahren), verfahren.Id);
        await db.SaveChangesAsync(abbruch);
        return verfahren.Id;
    }

    /// <summary>Verfahren, die die Person sieht: als Schülerin oder Schüler die eigene Stufe, als Stufenleitung, Beratung, Koordination, Schulleitung die geleiteten.</summary>
    public async Task<IReadOnlyList<Verfahrenszeile>> VerfahrenAsync(CancellationToken abbruch = default)
    {
        var meine = await plan.LerngruppenVonAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch);
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var alle = rollen.Any(r => r.Rolle is Rolle.Schulleitung or Rolle.Koordination or Rolle.Stundenplanung);
        var geleitet = rollen.Where(r => r.Rolle is Rolle.Klassenleitung or Rolle.Beratung).SelectMany(r => r.Bereich).ToHashSet();
        var liste = await db.Q<Kurswahlverfahren>().Where(v => v.SchuleId == ausfuehrung.Schule).OrderByDescending(v => v.WahlBis).ToListAsync(abbruch);
        var namen = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        return liste.Where(v => alle || geleitet.Contains(v.StufengruppeId) || meine.Contains(v.StufengruppeId))
            .Select(v => new Verfahrenszeile(v.Id, v.Titel, v.Stufe, namen.GetValueOrDefault(v.StufengruppeId, "?"), v.WahlBis, ausfuehrung.Heute <= v.WahlBis,
                v.UebernommenUm is not null, alle || geleitet.Contains(v.StufengruppeId))).ToList();
    }

    private async Task<Kurswahlverfahren> VerfahrenAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Kurswahlverfahren>().SingleOrDefaultAsync(v => v.Id == id && v.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Kurswahlverfahren gibt es nicht.");

    // ---------- Wahl ----------

    /// <summary>Wahlbogen mit Belegprüfung (FA-308); ohne Person die eigene Wahl.</summary>
    public async Task<Kurswahlansicht> AnsichtAsync(Guid verfahrenId, Guid? personId = null, CancellationToken abbruch = default)
    {
        var v = await VerfahrenAsync(verfahrenId, abbruch);
        var person = personId ?? ausfuehrung.Person;
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Kurswahl, Stufe(v.StufengruppeId, person), abbruch);
        var vorgabe = await VorgabeAsync(abbruch);
        var faecher = await FaecherAsync(abbruch);
        var angebote = await db.Q<Kurswahlangebot>().Where(a => a.KurswahlverfahrenId == v.Id).ToListAsync(abbruch);
        var wahl = await db.Gueltig<Kurswahl>(ausfuehrung.Heute).Where(w => w.KurswahlverfahrenId == v.Id && w.PersonId == person).ToListAsync(abbruch);
        var zeilen = angebote.Select(a =>
            {
                var w = wahl.FirstOrDefault(x => x.FachId == a.FachId);
                var (kuerzel, name) = faecher[a.FachId];
                return new Kurswahlzeile(a.FachId, kuerzel, name, vorgabe.Faecher.FirstOrDefault(f => f.Fach == kuerzel)?.Aufgabenfeld ?? "", a.LkMoeglich, w?.Kursart,
                    w?.Schriftlich ?? false);
            })
            .OrderBy(z => z.Aufgabenfeld switch { "I" => 1, "II" => 2, "III" => 3, "Rel" => 4, _ => 5 }).ThenBy(z => z.Kuerzel, StringComparer.Ordinal).ToList();
        var fachwahl = Fachwahlen(zeilen);
        var befunde = Belegpruefung.Pruefen(v.Stufe, fachwahl, vorgabe.Belegregeln, vorgabe.Wochenstunden);
        var name2 = (await verzeichnis.KurzAsync(person, ausfuehrung.Heute, abbruch)).Anzeigename;
        return new Kurswahlansicht(v.Id, v.Titel, v.Stufe, v.WahlBis, ausfuehrung.Heute <= v.WahlBis, name2, zeilen, befunde, fachwahl.Sum(vorgabe.Wochenstunden), vorgabe.Quelle);
    }

    private static List<Fachwahl> Fachwahlen(IEnumerable<Kurswahlzeile> zeilen) =>
        zeilen.Where(z => z.Gewaehlt is not null).Select(z => new Fachwahl(z.Kuerzel, z.Gewaehlt == Kursart.LK ? Kursniveau.LK : Kursniveau.GK, z.Schriftlich)).ToList();

    /// <summary>
    /// Eigene Wahl speichern (bis zum Wahlschluss). Belegfehler hindern das Speichern nicht – sie werden angezeigt und von Stufenleitung und
    /// Beratung gesehen (gesperrte Aktionen erklären, nicht verhindern, NFA-21); LK nur für Fächer, die es als LK gibt.
    /// </summary>
    public async Task<IReadOnlyList<Belegbefund>> WaehlenAsync(Guid verfahrenId, IReadOnlyList<(Guid FachId, Kursart Kursart, bool Schriftlich)> wahl, Guid? personId = null,
        CancellationToken abbruch = default)
    {
        var v = await VerfahrenAsync(verfahrenId, abbruch);
        var person = personId ?? ausfuehrung.Person;
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Kurswahl, Stufe(v.StufengruppeId, person), abbruch);
        if (!(await plan.MitgliederAsync(v.StufengruppeId, ausfuehrung.Heute, abbruch)).Contains(person))
        {
            throw new FachlicherFehler("NICHT_IN_STUFE", "Gewählt wird nur in der eigenen Jahrgangsstufe.");
        }

        if (ausfuehrung.Heute > v.WahlBis && personId is null)
        {
            throw new FachlicherFehler("WAHL_GESCHLOSSEN", $"Die Wahl war bis {v.WahlBis:dd.MM.yyyy} möglich – Änderungen bitte über die Stufenleitung.");
        }

        if (v.UebernommenUm is not null)
        {
            throw new FachlicherFehler("SCHON_GEBILDET", "Die Kurse sind schon gebildet; Wechsel laufen über die Stufenleitung.");
        }

        var angebote = await db.Q<Kurswahlangebot>().Where(a => a.KurswahlverfahrenId == v.Id).ToDictionaryAsync(a => a.FachId, abbruch);
        if (wahl.FirstOrDefault(w => !angebote.ContainsKey(w.FachId) || (w.Kursart == Kursart.LK && !angebote[w.FachId].LkMoeglich)) is { FachId: var f } && f != Guid.Empty)
        {
            throw new FachlicherFehler("NICHT_ANGEBOTEN", "Ein gewähltes Fach wird so nicht angeboten (Leistungskurs nur, wo angeboten).");
        }

        var bisher = await db.Q<Kurswahl>().Where(w => w.KurswahlverfahrenId == v.Id && w.PersonId == person).ToListAsync(abbruch);
        var vorgang = vorgaenge.Neu("Kurswahl gespeichert");
        vorgaenge.Bezug(vorgang, nameof(Kurswahlverfahren), v.Id);
        foreach (var fach in angebote.Keys)
        {
            var alt = bisher.Where(b => b.FachId == fach).ToList();
            var aktuell = alt.FirstOrDefault(b => b.IstAktuell && b.GiltAm(ausfuehrung.Heute));
            var neu = wahl.FirstOrDefault(w => w.FachId == fach);
            var soll = neu.FachId == Guid.Empty ? null
                : new Kurswahl { KurswahlverfahrenId = v.Id, PersonId = person, FachId = fach, Kursart = neu.Kursart, Schriftlich = neu.Kursart == Kursart.LK || neu.Schriftlich };
            if (aktuell is null && soll is null || aktuell is not null && soll is not null && aktuell.Kursart == soll.Kursart && aktuell.Schriftlich == soll.Schriftlich)
            {
                continue;
            }

            db.Anwenden(Zeitachse.Setzen(alt, soll, ausfuehrung.Heute, null, vorgang, aktuell is null ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        }

        await db.SaveChangesAsync(abbruch);
        return (await AnsichtAsync(verfahrenId, person, abbruch)).Befunde;
    }

    /// <summary>Stand der Wahl in der Stufe für Stufenleitung und Beratung: wer hat gewählt, wer hat offene Belegregeln.</summary>
    public async Task<IReadOnlyList<Wahlstand>> StandAsync(Guid verfahrenId, CancellationToken abbruch = default)
    {
        var v = await VerfahrenAsync(verfahrenId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kurswahl, Stufe(v.StufengruppeId), abbruch);
        var vorgabe = await VorgabeAsync(abbruch);
        var faecher = await FaecherAsync(abbruch);
        var mitglieder = await plan.MitgliederAsync(v.StufengruppeId, ausfuehrung.Heute, abbruch);
        var namen = await verzeichnis.KurzAsync(mitglieder, ausfuehrung.Heute, abbruch);
        var wahlen = (await db.Gueltig<Kurswahl>(ausfuehrung.Heute).Where(w => w.KurswahlverfahrenId == v.Id).ToListAsync(abbruch)).ToLookup(w => w.PersonId);
        return mitglieder.Select(m =>
        {
            var fw = wahlen[m].Select(w => new Fachwahl(faecher[w.FachId].Kuerzel, w.Kursart == Kursart.LK ? Kursniveau.LK : Kursniveau.GK, w.Schriftlich)).ToList();
            var offen = fw.Count == 0 ? ["noch nicht gewählt"] : Belegpruefung.Pruefen(v.Stufe, fw, vorgabe.Belegregeln, vorgabe.Wochenstunden).Where(b => !b.Erfuellt).Select(b => b.Text).ToList();
            return new Wahlstand(m, $"{namen[m].Nachname}, {namen[m].Vorname}", fw.Count, fw.Count(w => w.Niveau == Kursniveau.LK), fw.Sum(vorgabe.Wochenstunden), offen.Count, offen);
        }).OrderBy(s => s.Name, StringComparer.CurrentCulture).ToList();
    }

    // ---------- Kursbildung ----------

    private async Task<(Kursbildungsproblem Problem, Dictionary<string, Guid> Fachids)> ProblemAsync(Kurswahlverfahren v, CancellationToken abbruch)
    {
        var faecher = await FaecherAsync(abbruch);
        var angebote = (await db.Q<Kurswahlangebot>().Where(a => a.KurswahlverfahrenId == v.Id).ToListAsync(abbruch)).OrderBy(a => faecher[a.FachId].Kuerzel, StringComparer.Ordinal).ToList();
        var wahlen = await db.Gueltig<Kurswahl>(ausfuehrung.Heute).Where(w => w.KurswahlverfahrenId == v.Id).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(wahlen.Select(w => w.PersonId).Distinct(), ausfuehrung.Heute, abbruch);
        var schueler = wahlen.GroupBy(w => w.PersonId).OrderBy(g => namen[g.Key].Nachname + namen[g.Key].Vorname, StringComparer.Ordinal).ThenBy(g => namen[g.Key].Geburtsdatum)
            .Select(g => new Kursschueler(g.Key, namen[g.Key].Anzeigename, g.Select(w => new Kursbelegung(faecher[w.FachId].Kuerzel, w.Kursart.ToString())).OrderBy(b => b.Niveau).ThenBy(b => b.Fach, StringComparer.Ordinal).ToList())).ToList();
        var vorgaben = angebote.SelectMany(a => a.LkMoeglich
            ? new[] { new Kursvorgabe(faecher[a.FachId].Kuerzel, "GK", a.GkHoechstgroesse), new Kursvorgabe(faecher[a.FachId].Kuerzel, "LK", a.LkHoechstgroesse) }
            : [new Kursvorgabe(faecher[a.FachId].Kuerzel, "GK", a.GkHoechstgroesse)]).ToList();
        var schienen = Enumerable.Range(1, v.SchienenLk).Select(i => new Schiene($"LK-Schiene {i}", "LK"))
            .Concat(Enumerable.Range(1, v.SchienenGk).Select(i => new Schiene($"GK-Schiene {i}", "GK"))).ToList();
        return (new Kursbildungsproblem(v.Stufe, schueler, vorgaben, schienen, ZeitgrenzeSekunden: 30), faecher.ToDictionary(f => f.Value.Kuerzel, f => f.Key));
    }

    /// <summary>
    /// Mehrere Startwerte nacheinander (reproduzierbar, je Startwert deterministisch): Der erste vollständige Plan gewinnt; sonst der mit den wenigsten
    /// Kollisionen. Ein einzelner Startwert findet in der Zeitgrenze nicht immer eine kollisionsfreie Lösung, die es gibt.
    /// </summary>
    private static Kursbildungsergebnis Loesen(Kursbildungsproblem p)
    {
        Kursbildungsergebnis? bestes = null;
        foreach (var startwert in Enumerable.Range(0, 5).Select(i => p.Startwert + i * 97))
        {
            var e = Kursbildner.Loesen(p with { Startwert = startwert });
            if (e.Vollstaendig)
            {
                return e;
            }

            bestes = bestes is null || e.Kollisionen.Count < bestes.Kollisionen.Count ? e : bestes;
        }

        return bestes!;
    }

    /// <summary>Kursbildung rechnen (FA-308): Vorschau mit Kursen, Schienen, Größen und Kollisionen (ohne Speichern).</summary>
    public async Task<Kursvorschau> KursbildungAsync(Guid verfahrenId, CancellationToken abbruch = default)
    {
        var v = await VerfahrenAsync(verfahrenId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kurswahl, Stufe(v.StufengruppeId), abbruch);
        var (p, _) = await ProblemAsync(v, abbruch);
        var e = Loesen(p);
        return new Kursvorschau(e.Kurse.Select(k => (k.Name, k.Fach, k.Niveau, k.Schiene, k.Mitglieder.Count)).ToList(),
            e.Kollisionen.Select(k => $"{k.Anzeige}: {k.Fach} ({k.Niveau})").ToList(), e.Befunde);
    }

    /// <summary>
    /// Kurse übernehmen: je Kurs eine Lerngruppe (Art Kurs, Name wie „Q1 M-LK1“) im Zielschuljahr mit den Mitgliedern und ein Unterricht mit den
    /// Wochenstunden laut Landesprofil, Kopplung = Schiene (die Schiene liegt im Stundenplan gleichzeitig). Lehrkräfte verteilt die
    /// Unterrichtsverteilung; hier wird je Fach eine Lehrkraft mit Lehrbefähigung vorgeschlagen. Kollisionen verhindern die Übernahme.
    /// </summary>
    public async Task<int> UebernehmenAsync(Guid verfahrenId, CancellationToken abbruch = default)
    {
        var v = await VerfahrenAsync(verfahrenId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kurswahl, Stufe(v.StufengruppeId), abbruch);
        if (v.UebernommenUm is not null)
        {
            throw new FachlicherFehler("SCHON_GEBILDET", "Die Kurse dieses Verfahrens sind schon übernommen.");
        }

        var (p, fachids) = await ProblemAsync(v, abbruch);
        var e = Loesen(p);
        if (!e.Vollstaendig)
        {
            throw new FachlicherFehler("KOLLISIONEN", $"{e.Kollisionen.Count} Belegung(en) ohne überschneidungsfreien Kurs – erst Schienen ergänzen oder Wahlen klären.");
        }

        var vorgabe = await VorgabeAsync(abbruch);
        var jahrgang = vorgabe.Stufen.First(s => s.Kuerzel == v.Stufe).Jahrgang;
        var schuljahr = await db.Q<Schuljahr>().SingleAsync(s => s.Id == v.SchuljahrId, abbruch);
        var ab = schuljahr.Beginn > ausfuehrung.Heute ? schuljahr.Beginn : ausfuehrung.Heute;
        var lehrkraefte = await db.Gueltig<Lehrbefaehigung>(ab).ToListAsync(abbruch);
        var zaehler = new Dictionary<Guid, int>();
        var vorgang = vorgaenge.Neu("Kurse der Oberstufe gebildet");
        vorgaenge.Bezug(vorgang, nameof(Kurswahlverfahren), v.Id);
        foreach (var k in e.Kurse)
        {
            var lg = new Lerngruppe { SchuleId = ausfuehrung.Schule, SchuljahrId = v.SchuljahrId, Art = Lerngruppenart.Kurs };
            db.Add(lg);
            db.Add(Zeitachse.Erfassen(new Lerngruppenangaben { LerngruppeId = lg.Id, Name = k.Name, Jahrgang = jahrgang }, ab, null, vorgang));
            foreach (var m in k.Mitglieder)
            {
                db.Add(Zeitachse.Erfassen(new Lerngruppenmitgliedschaft { LerngruppeId = lg.Id, PersonId = m, Anlass = Mitgliedschaftsanlass.Zuordnung }, ab, null, vorgang));
            }

            var u = new Unterricht { SchuleId = ausfuehrung.Schule, SchuljahrId = v.SchuljahrId, FachId = fachids[k.Fach], Kopplung = $"{v.Stufe} {k.Schiene}" };
            db.Add(u);
            db.Add(Zeitachse.Erfassen(new Unterrichtsumfang { UnterrichtId = u.Id, Wochenstunden = k.Niveau == "LK" ? vorgabe.LeistungskursStunden : vorgabe.GrundkursStunden },
                ab, null, vorgang));
            db.Add(Zeitachse.Erfassen(new UnterrichtLerngruppe { UnterrichtId = u.Id, LerngruppeId = lg.Id }, ab, null, vorgang));
            var lehrkraft = lehrkraefte.Where(l => l.FachId == fachids[k.Fach]).OrderBy(l => zaehler.GetValueOrDefault(l.PersonId)).ThenBy(l => l.PersonId)
                .Select(l => (Guid?)l.PersonId).FirstOrDefault();
            if (lehrkraft is { } lk)
            {
                zaehler[lk] = zaehler.GetValueOrDefault(lk) + 1;
                db.Add(Zeitachse.Erfassen(new UnterrichtLehrkraft { UnterrichtId = u.Id, PersonId = lk }, ab, null, vorgang));
            }
        }

        v.UebernommenUm = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
        return e.Kurse.Count;
    }

    // ---------- Klausurplan (FA-602) ----------

    private async Task<(List<(Lerngruppe Kurs, string Name, Guid FachId, List<Guid> Teilnehmer)> Kurse, Kurswahlverfahren V)> KlausurkurseAsync(Guid verfahrenId,
        CancellationToken abbruch)
    {
        var v = await VerfahrenAsync(verfahrenId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kurswahl, Stufe(v.StufengruppeId), abbruch);
        if (v.UebernommenUm is null)
        {
            throw new FachlicherFehler("NICHT_GEBILDET", "Erst die Kurse bilden und übernehmen.");
        }

        var tag = ausfuehrung.Heute;
        var praefix = v.Stufe + " ";
        var kurse = await (from l in db.Q<Lerngruppe>().Where(l => l.SchuleId == ausfuehrung.Schule && l.SchuljahrId == v.SchuljahrId && l.Art == Lerngruppenart.Kurs)
                           join a in db.Gueltig<Lerngruppenangaben>(tag) on l.Id equals a.LerngruppeId
                           join ul in db.Gueltig<UnterrichtLerngruppe>(tag) on l.Id equals ul.LerngruppeId
                           join u in db.Q<Unterricht>() on ul.UnterrichtId equals u.Id
                           where a.Name.StartsWith(praefix)
                           select new { l, a.Name, u.FachId }).ToListAsync(abbruch);
        var schriftlich = (await db.Gueltig<Kurswahl>(tag).Where(w => w.KurswahlverfahrenId == v.Id && w.Schriftlich).Select(w => new { w.PersonId, w.FachId }).ToListAsync(abbruch))
            .Select(w => (w.PersonId, w.FachId)).ToHashSet();
        var liste = new List<(Lerngruppe, string, Guid, List<Guid>)>();
        foreach (var k in kurse)
        {
            var mitglieder = await plan.MitgliederAsync(k.l.Id, tag, abbruch);
            var teilnehmer = mitglieder.Where(m => schriftlich.Contains((m, k.FachId))).ToList();
            if (teilnehmer.Count > 0)
            {
                liste.Add((k.l, k.Name, k.FachId, teilnehmer));
            }
        }

        return (liste, v);
    }

    /// <summary>Klausurplan-Vorschlag für einen Zeitraum: je Kurs mit schriftlichen Teilnehmenden eine Klausur, Regeln aus dem Landesprofil, Ferien gesperrt.</summary>
    public async Task<(IReadOnlyList<Klausurtermin> Termine, IReadOnlyList<string> Befunde)> KlausurplanAsync(Guid verfahrenId, DateOnly von, DateOnly bis,
        CancellationToken abbruch = default)
    {
        var (kurse, _) = await KlausurkurseAsync(verfahrenId, abbruch);
        var vorgabe = await VorgabeAsync(abbruch);
        var sperr = new HashSet<DateOnly>();
        for (var t = von; t <= bis; t = t.AddDays(1))
        {
            if (t.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !(await plan.KalendertagAsync(ausfuehrung.Schule, t, null, abbruch)).Unterricht)
            {
                sperr.Add(t);
            }
        }

        var auftraege = kurse.Select(k => new Klausurauftrag(k.Kurs.Id, k.Name, k.Teilnehmer, von, bis)).ToList();
        var e = Klausurplaner.Loesen(new Klausurplanproblem(auftraege, sperr, vorgabe.KlausurenProTag, vorgabe.KlausurenProWoche));
        return (kurse.Where(k => e.Termine.ContainsKey(k.Kurs.Id)).Select(k => new Klausurtermin(k.Kurs.Id, k.Name, e.Termine[k.Kurs.Id], k.Teilnehmer.Count))
            .OrderBy(t => t.Datum).ThenBy(t => t.Kurs, StringComparer.Ordinal).ToList(), e.Befunde);
    }

    /// <summary>Vorschlag übernehmen: je Kurs ein Leistungsnachweis „Klausur“ (Gewicht 2) am geplanten Tag; schon vorhandene Klausuren am selben Tag bleiben.</summary>
    public async Task<int> KlausurplanUebernehmenAsync(Guid verfahrenId, DateOnly von, DateOnly bis, string titel, CancellationToken abbruch = default)
    {
        var (termine, befunde) = await KlausurplanAsync(verfahrenId, von, bis, abbruch);
        if (befunde.Count > 0)
        {
            throw new FachlicherFehler("KEIN_PLAN", befunde[0]);
        }

        var (kurse, _) = await KlausurkurseAsync(verfahrenId, abbruch);
        var vorgang = vorgaenge.Neu("Klausurplan übernommen");
        var anzahl = 0;
        foreach (var t in termine)
        {
            var fach = kurse.First(k => k.Kurs.Id == t.KursId).FachId;
            if (await db.Q<Leistungsnachweis>().AnyAsync(l => l.LerngruppeId == t.KursId && l.Datum == t.Datum && l.Art == Leistungsnachweisart.Klausur, abbruch))
            {
                continue;
            }

            var l = new Leistungsnachweis
            {
                SchuleId = ausfuehrung.Schule, LerngruppeId = t.KursId, FachId = fach, Datum = t.Datum, Art = Leistungsnachweisart.Klausur, Titel = titel, Gewicht = 2,
                VorgangId = vorgang.Id,
            };
            db.Add(l);
            vorgaenge.Bezug(vorgang, nameof(Leistungsnachweis), l.Id);
            anzahl++;
        }

        await db.SaveChangesAsync(abbruch);
        return anzahl;
    }
}
