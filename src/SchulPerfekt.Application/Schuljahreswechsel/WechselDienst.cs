using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Aufnahme;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Schuljahreswechsel;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Planung;

namespace SchulPerfekt.Application.Schuljahreswechsel;

/// <summary>Kind im Wechsel mit Herkunft und Ziel (für Schritte 1–4 und den Änderungsbericht).</summary>
public sealed record Wechselkind(Guid PersonId, string Name, string? AlteKlasse, int? AlterJahrgang, string Herkunft, Versetzungsergebnis? Ergebnis, string? Zielklasse, string? Abgangsgrund);

public sealed record Klassenstand(string Name, int Jahrgang, int Kapazitaet, int Kinder, int Maedchen, string? Klassenleitung, string? Raum);

public sealed record Wechselstand(
    Wechselvorhaben Vorhaben,
    Wechselstatus Status,
    IReadOnlyList<Wechselkind> Kinder,
    IReadOnlyList<Klassenstand> Klassen,
    IReadOnlyList<Befund> Befunde,
    Wechsellauf? LetzterLauf,
    bool LaufAktuell,
    IReadOnlyList<Guid> Freigaben,
    string Eingabestand);

/// <summary>Bericht eines Laufs (FA-222): Änderungen je Person, Klassen, Postausgang, Befunde, Vergleich zum vorigen Lauf.</summary>
public sealed record Wechselbericht(int Laufnummer, IReadOnlyList<string> Aenderungen, IReadOnlyList<Klassenstand> Klassen, IReadOnlyList<string> Postausgang, int PostausgangAnzahl,
    IReadOnlyList<Befund> Befunde, IReadOnlyList<string> Vergleich, TimeSpan Dauer, string Erfuellungsbericht);

/// <summary>
/// Schuljahreswechsel als Assistent mit Trockenlauf (FK-03). Fachlich nur bitemporale Änderungen ab Stichtag (F3); der Trockenlauf führt dieselbe
/// Übernahme in einer Datenbanktransaktion im Kontext „Trockenlauf“ aus, sammelt Bericht und Postausgang und rollt zurück – der Echtbetrieb
/// merkt nichts (R1). Scharf schalten nach Vier-Augen-Freigabe mit zweitem Faktor; Rückgängig vor dem Stichtag als Gegenvorgang.
/// </summary>
public sealed class WechselDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis, Schulregeln regeln,
    Familienmodell familie, IServiceScopeFactory bereiche, Dokumentdienst dokumente, IVorgangsruecknahme ruecknahme, Postausgang postausgang)
{
    private async Task PflegenDarfAsync(CancellationToken abbruch) =>
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Schuljahreswechsel, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);

    /// <summary>Vorhaben vom laufenden ins nächste Schuljahr (legt das neue Schuljahr bei Bedarf an).</summary>
    public async Task<Wechselvorhaben> VorhabenAsync(CancellationToken abbruch = default)
    {
        var schule = ausfuehrung.Schule;
        var aktuell = await db.Q<Schuljahr>().Where(s => s.SchuleId == schule && s.Beginn <= ausfuehrung.Heute && s.Ende >= ausfuehrung.Heute).SingleAsync(abbruch);
        var vorhanden = await db.Q<Wechselvorhaben>().SingleOrDefaultAsync(w => w.SchuleId == schule && w.VonSchuljahrId == aktuell.Id, abbruch);
        if (vorhanden is not null)
        {
            return vorhanden;
        }

        var naechstes = await db.Q<Schuljahr>().SingleOrDefaultAsync(s => s.SchuleId == schule && s.Beginn == aktuell.Ende.AddDays(1), abbruch);
        if (naechstes is null)
        {
            naechstes = new Schuljahr { SchuleId = schule, Name = $"{aktuell.Beginn.Year + 1}/{(aktuell.Ende.Year + 1) % 100:00}", Beginn = aktuell.Ende.AddDays(1), Ende = aktuell.Ende.AddYears(1) };
            db.Add(naechstes);
            // Gesetzliche Feiertage stehen fest und gelten sofort; die Ferien kommen mit dem Import der amtlichen Kalenderdatei (UC-301)
            var v = vorgaenge.Neu("Schuljahr angelegt: Feiertage berechnet", Umkehrbarkeit.NurKorrigierbar);
            var stand = new Kalenderstand { SchuljahrId = naechstes.Id, Nummer = 1, Status = Planstatus.Freigegeben, ErstelltDurchId = v.Id, FreigegebenDurchId = v.Id };
            db.Add(stand);
            foreach (var e in Schulkalender.Feiertagseintraege(naechstes, (await regeln.ProfilAsync(schule, abbruch)).Bundesland))
            {
                e.KalenderstandId = stand.Id;
                db.Add(e);
            }
        }

        var w = new Wechselvorhaben { SchuleId = schule, VonSchuljahrId = aktuell.Id, NachSchuljahrId = naechstes.Id, Stichtag = naechstes.Beginn };
        db.Add(w);
        await db.SaveChangesAsync(abbruch);
        return w;
    }

    private async Task<List<(Guid Person, Guid Klasse, string Name, int Jahrgang)>> AktuelleSchuelerAsync(Wechselvorhaben w, DateOnly tag, CancellationToken abbruch) =>
        (await (from m in db.Gueltig<Lerngruppenmitgliedschaft>(tag)
                join g in db.Q<Lerngruppe>().Where(g => g.SchuljahrId == w.VonSchuljahrId && g.Art == Lerngruppenart.Klasse) on m.LerngruppeId equals g.Id
                join a in db.Gueltig<Lerngruppenangaben>(tag) on g.Id equals a.LerngruppeId
                join z in db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == w.SchuleId && z.Art == Zugehoerigkeitsart.Schueler) on m.PersonId equals z.PersonId
                select new { m.PersonId, g.Id, a.Name, a.Jahrgang }).ToListAsync(abbruch))
        .Select(x => (x.PersonId, x.Id, x.Name, x.Jahrgang ?? 0)).ToList();

    private static T? Aktuell<T>(IEnumerable<T> liste) where T : BitemporaleVersion => liste.FirstOrDefault(x => x.IstAktuell);

    /// <summary>Vorschläge für Schritte 1–5 aus den Daten: Abschlussjahrgang geht ab, andere werden versetzt, Klassen wandern mit, neue Klassen 1 (Schulregel Höchstgröße).</summary>
    public async Task<NaechsteSchritte> VorschlaegeAnlegenAsync(CancellationToken abbruch = default)
    {
        await PflegenDarfAsync(abbruch);
        var w = await VorhabenAsync(abbruch);
        var tag = w.Stichtag.AddDays(-1);
        var schueler = await AktuelleSchuelerAsync(w, ausfuehrung.Heute < tag ? ausfuehrung.Heute : tag, abbruch);
        var v = vorgaenge.Neu("Schuljahreswechsel: Vorschläge übernommen", Umkehrbarkeit.Umkehrbar);
        var hoechst = (await regeln.WertAsync(w.SchuleId, Regelschluessel.Klassenhoechstgroesse, ausfuehrung.Heute, abbruch)).AlsZahl;
        var abgaenge = await db.Q<WechselAbgang>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).Select(x => x.PersonId).ToListAsync(abbruch);
        var versetzungen = await db.Q<Versetzungsentscheidung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).Select(x => x.PersonId).ToListAsync(abbruch);
        foreach (var s in schueler)
        {
            if (s.Jahrgang >= 4 && !abgaenge.Contains(s.Person))
            {
                db.Add(Zeitachse.Erfassen(new WechselAbgang { VorhabenId = w.Id, PersonId = s.Person, Abgangsgrund = "WECHSEL_SEK1" }, ausfuehrung.Heute, null, v));
            }
            else if (s.Jahrgang < 4 && !versetzungen.Contains(s.Person))
            {
                db.Add(Zeitachse.Erfassen(new Versetzungsentscheidung { VorhabenId = w.Id, PersonId = s.Person, Ergebnis = Versetzungsergebnis.Versetzt, ZielJahrgang = s.Jahrgang + 1 },
                    ausfuehrung.Heute, null, v));
            }
        }

        // Klassen wandern mit (2a → 3a), Klassenleitung und Raum bleiben; neue erste Klassen bekommen die Leitungen des Abschlussjahrgangs.
        var vorgaben = await db.Q<Klassenvorgabe>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).Select(x => x.Name).ToListAsync(abbruch);
        var klassen = await (from g in db.Q<Lerngruppe>().Where(g => g.SchuljahrId == w.VonSchuljahrId && g.Art == Lerngruppenart.Klasse)
                             join a in db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute) on g.Id equals a.LerngruppeId
                             select new { g.Id, a.Name, a.Jahrgang, a.KlassenraumId }).ToListAsync(abbruch);
        var klassenIds = klassen.Select(k => k.Id).ToList();
        var leitungen = (await db.Gueltig<Klassenleitung>(ausfuehrung.Heute).Where(k => klassenIds.Contains(k.KlasseId)).ToListAsync(abbruch)).ToLookup(k => k.KlasseId);
        foreach (var k in klassen.Where(k => k.Jahrgang <= 4))
        {
            // 1.–3. Jahrgang wandern weiter, die Leitungen des 4. Jahrgangs übernehmen die neuen ersten Klassen (ein Team bleibt ein Team)
            var name = k.Jahrgang < 4 ? $"{k.Jahrgang + 1}{k.Name[^1]}" : $"1{k.Name[^1]}";
            if (vorgaben.Contains(name))
            {
                continue;
            }

            db.Add(Zeitachse.Erfassen(new Klassenvorgabe { VorhabenId = w.Id, Name = name, Jahrgang = k.Jahrgang < 4 ? (k.Jahrgang ?? 0) + 1 : 1, Kapazitaet = hoechst,
                RaumId = k.KlassenraumId, VorgaengerKlasseId = k.Jahrgang < 4 ? k.Id : null }, ausfuehrung.Heute, null, v));
            foreach (var l in leitungen[k.Id])
            {
                db.Add(Zeitachse.Erfassen(new Klassenvorgabeleitung { VorhabenId = w.Id, Klassenname = name, PersonId = l.PersonId, Funktion = l.Funktion }, ausfuehrung.Heute, null, v));
            }
        }

        // Schritt 1: aufgenommene Kinder aus dem Aufnahmeverfahren (FA-3409) ohne Neuerfassung
        var neu = await db.Q<WechselNeuaufnahme>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).Select(x => x.PersonId).ToListAsync(abbruch);
        var aufgenommen = await AufgenommeneAsync(w, abbruch);
        foreach (var kind in aufgenommen.Where(k => !neu.Contains(k)))
        {
            db.Add(Zeitachse.Erfassen(new WechselNeuaufnahme { VorhabenId = w.Id, PersonId = kind, Jahrgang = 1, Quelle = "Aufnahmeverfahren" }, ausfuehrung.Heute, null, v));
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Vorschläge für Abgänge, Versetzungen und Klassen übernommen.", new Folgeschritt("Klassenbildung starten", "schuljahreswechsel?schritt=4", true));
    }

    private async Task<List<Guid>> AufgenommeneAsync(Wechselvorhaben w, CancellationToken abbruch)
    {
        var verfahren = await db.Q<Aufnahmeverfahren>().Where(a => a.SchuleId == w.SchuleId && a.Stichtag == w.Stichtag).Select(a => a.Id).ToListAsync(abbruch);
        var anmeldungen = await db.Q<Anmeldung>().Where(a => verfahren.Contains(a.VerfahrenId)).ToListAsync(abbruch);
        var ids = anmeldungen.Select(a => a.Id).ToList();
        var status = await db.Q<Anmeldestatuswechsel>().Where(s => ids.Contains(s.AnmeldungId)).Join(db.Q<Vorgang>(), s => s.VorgangId, v => v.Id, (s, v) => new { s.AnmeldungId, s.Status, v.Zeitpunkt })
            .ToListAsync(abbruch);
        return anmeldungen.Where(a => status.Where(s => s.AnmeldungId == a.Id).OrderBy(s => s.Zeitpunkt).LastOrDefault()?.Status is Anmeldestatus.Aufgenommen or Anmeldestatus.Nachgerueckt)
            .Select(a => a.KindId).ToList();
    }

    public async Task<NaechsteSchritte> VersetzungSetzenAsync(Guid personId, Versetzungsergebnis ergebnis, CancellationToken abbruch = default)
    {
        await PflegenDarfAsync(abbruch);
        var w = await VorhabenAsync(abbruch);
        var alt = await db.Q<Versetzungsentscheidung>().Where(x => x.VorhabenId == w.Id && x.PersonId == personId).ToListAsync(abbruch);
        var jahrgang = alt.FirstOrDefault(x => x.IstAktuell)?.ZielJahrgang - (Aktuell(alt)?.Ergebnis == Versetzungsergebnis.Wiederholung ? 0 : 1) ?? 1;
        var ziel = ergebnis switch { Versetzungsergebnis.Wiederholung => jahrgang, Versetzungsergebnis.Ueberspringen => jahrgang + 2, _ => jahrgang + 1 };
        var v = vorgaenge.Neu("Versetzungsentscheidung erfasst");
        db.Anwenden(Zeitachse.Setzen(alt, new Versetzungsentscheidung { VorhabenId = w.Id, PersonId = personId, Ergebnis = ergebnis, ZielJahrgang = ziel }, ausfuehrung.Heute, null, v,
            Erfassungsart.AenderungAbDatum));
        var zuteilung = await db.Q<Klassenzuteilung>().Where(x => x.VorhabenId == w.Id && x.PersonId == personId).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen<Klassenzuteilung>(zuteilung, null, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Gespeichert: {ergebnis}. Die Klasse wird in Schritt 4 neu zugeteilt.", new Folgeschritt("Klassenbildung", "schuljahreswechsel?schritt=4", true));
    }

    /// <summary>
    /// Klassenbildung (Schritt 4): Versetzte folgen ihrer Klasse; Neuaufnahmen und Wiederholer eines Jahrgangs verteilt der Optimierer
    /// (Freundeswünsche, Trennungen, Ausgewogenheit, Wiederholer verteilt; reproduzierbar über den Startwert).
    /// </summary>
    public async Task<(NaechsteSchritte Folge, Klassenbildungsergebnis? Bericht)> KlassenbildungAsync(int startwert = 4711, CancellationToken abbruch = default)
    {
        await PflegenDarfAsync(abbruch);
        var w = await VorhabenAsync(abbruch);
        var tag = ausfuehrung.Heute;
        var v = vorgaenge.Neu("Klassenbildung", Umkehrbarkeit.Umkehrbar, $"Startwert {startwert}");
        var vorgaben = await db.Q<Klassenvorgabe>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var versetzungen = await db.Q<Versetzungsentscheidung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var bisherige = await db.Q<Klassenzuteilung>().Where(x => x.VorhabenId == w.Id).ToListAsync(abbruch);
        var schueler = await AktuelleSchuelerAsync(w, tag, abbruch);
        Klassenbildungsergebnis? bericht = null;
        // Versetzte folgen der Klasse
        foreach (var s in versetzungen.Where(x => x.Ergebnis == Versetzungsergebnis.Versetzt))
        {
            var alt = schueler.FirstOrDefault(x => x.Person == s.PersonId);
            var ziel = vorgaben.FirstOrDefault(k => k.VorgaengerKlasseId == alt.Klasse);
            if (ziel is not null && Aktuell(bisherige.Where(b => b.PersonId == s.PersonId)) is null)
            {
                db.Add(Zeitachse.Erfassen(new Klassenzuteilung { VorhabenId = w.Id, PersonId = s.PersonId, Klassenname = ziel.Name }, tag, null, v));
            }
        }

        // Neuaufnahmen und Wiederholer je Jahrgang mit dem Optimierer
        var neu = await db.Q<WechselNeuaufnahme>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var offen = neu.Select(n => (n.PersonId, n.Jahrgang, Wiederholer: false))
            .Concat(versetzungen.Where(x => x.Ergebnis != Versetzungsergebnis.Versetzt).Select(x => (x.PersonId, x.ZielJahrgang, Wiederholer: x.Ergebnis == Versetzungsergebnis.Wiederholung)))
            .Where(o => Aktuell(bisherige.Where(b => b.PersonId == o.PersonId)) is null).ToList();
        foreach (var jg in offen.GroupBy(o => o.Item2))
        {
            var klassen = vorgaben.Where(k => k.Jahrgang == jg.Key).OrderBy(k => k.Name, StringComparer.Ordinal).ToList();
            if (klassen.Count == 0)
            {
                continue;
            }

            var schonBelegt = bisherige.Where(b => b.IstAktuell && klassen.Any(k => k.Name == b.Klassenname)).GroupBy(b => b.Klassenname).ToDictionary(g => g.Key, g => g.Count());
            var ids = jg.Select(x => x.PersonId).ToList();
            var kerne = await db.Gueltig<Personenkern>(tag).Where(k => ids.Contains(k.PersonId)).ToDictionaryAsync(k => k.PersonId, abbruch);
            var namen = await verzeichnis.KurzAsync(ids, tag, abbruch);
            var foerderArt = await db.Q<Merkmalart>().Where(m => m.Schluessel == "foerderbedarf").Select(m => m.Id).FirstOrDefaultAsync(abbruch);
            var foerder = await db.Gueltig<Merkmal>(tag).Where(m => m.MerkmalartId == foerderArt && m.Wert == "ja" && ids.Contains(m.PersonId)).Select(m => m.PersonId).ToListAsync(abbruch);
            var wuensche = await db.Gueltig<Freundeswunsch>(tag).Where(f => ids.Contains(f.KindId) && f.GewuenschtesKindId != null).ToListAsync(abbruch);
            var trennungen = await db.Gueltig<Trennungswunsch>(tag).Where(t => ids.Contains(t.KindAId) || ids.Contains(t.KindBId)).ToListAsync(abbruch);
            var kinder = jg.Select(x => new Klassenkind(x.PersonId, namen[x.PersonId].Anzeigename, kerne.GetValueOrDefault(x.PersonId)?.Geschlecht == Geschlecht.Weiblich, x.Wiederholer,
                foerder.Contains(x.PersonId), null, [])).ToList();
            var problem = new Klassenbildungsproblem(kinder, klassen.Select(k => new Zielklasse(k.Name, Math.Max(0, k.Kapazitaet - schonBelegt.GetValueOrDefault(k.Name)))).ToList(),
                wuensche.Select(x => new Wunsch(x.KindId, x.GewuenschtesKindId!.Value, x.Rang)).ToList(), trennungen.Select(t => (t.KindAId, t.KindBId)).ToList(),
                w.MindestensEinWunschHart, w.HoechstensWiederholerJeKlasse, startwert, 20);
            bericht = Klassenbildner.Loesen(problem);
            foreach (var (kind, klasse) in bericht.Zuordnung)
            {
                db.Add(Zeitachse.Erfassen(new Klassenzuteilung { VorhabenId = w.Id, PersonId = kind, Klassenname = klasse }, tag, null, v));
            }
        }

        await db.SaveChangesAsync(abbruch);
        var text = bericht is null ? "Alle Kinder sind zugeteilt." : $"Klassenbildung: {bericht.KinderMitErfuelltemWunsch} von {bericht.KinderMitWunsch} Kindern mit mindestens einem erfüllten Wunsch.";
        return (NaechsteSchritte.Mit(text, new Folgeschritt("Trockenlauf starten", "schuljahreswechsel?schritt=7", true)), bericht);
    }

    /// <summary>
    /// Klassenvorgabe ändern. <paramref name="klassenleitungen"/> ersetzt die Klassenleitung (eine Person oder ein Team, alle mit Funktion „Leitung“);
    /// <c>null</c> lässt sie unverändert. Stellvertretungen bleiben erhalten.
    /// </summary>
    public async Task KlassenvorgabeAsync(string name, int? kapazitaet, IReadOnlyCollection<Guid>? klassenleitungen, Guid? raum, CancellationToken abbruch = default)
    {
        await PflegenDarfAsync(abbruch);
        var w = await VorhabenAsync(abbruch);
        var alt = await db.Q<Klassenvorgabe>().Where(x => x.VorhabenId == w.Id && x.Name == name).ToListAsync(abbruch);
        var a = Aktuell(alt) ?? throw new FachlicherFehler("KLASSE_UNBEKANNT", $"Klasse {name} gibt es im Vorhaben nicht.");
        var v = vorgaenge.Neu("Klassenvorgabe geändert");
        if (kapazitaet is not null || raum is not null)
        {
            db.Anwenden(Zeitachse.Setzen(alt, new Klassenvorgabe { VorhabenId = w.Id, Name = name, Jahrgang = a.Jahrgang, Kapazitaet = kapazitaet ?? a.Kapazitaet,
                RaumId = raum ?? a.RaumId, VorgaengerKlasseId = a.VorgaengerKlasseId }, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
        }

        if (klassenleitungen is not null)
        {
            var bisher = await db.Q<Klassenvorgabeleitung>().Where(x => x.VorhabenId == w.Id && x.Klassenname == name).ToListAsync(abbruch);
            var gueltig = bisher.AlsStichtag(ausfuehrung.Heute).ToList();
            foreach (var l in gueltig.Where(l => l.Funktion == Klassenleitungsfunktion.Leitung && !klassenleitungen.Contains(l.PersonId)))
            {
                db.Anwenden(Zeitachse.Setzen(bisher.Where(x => x.PersonId == l.PersonId), null, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
            }

            foreach (var p in klassenleitungen.Where(p => !gueltig.Any(l => l.PersonId == p && l.Funktion == Klassenleitungsfunktion.Leitung)))
            {
                db.Anwenden(Zeitachse.Setzen(bisher.Where(x => x.PersonId == p),
                    new Klassenvorgabeleitung { VorhabenId = w.Id, Klassenname = name, PersonId = p, Funktion = Klassenleitungsfunktion.Leitung }, ausfuehrung.Heute, null, v,
                    Erfassungsart.AenderungAbDatum));
            }
        }

        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Gültige Klassenleitungen (auch Teams und Stellvertretungen) der geplanten Klassen, je Klassenname.</summary>
    private async Task<ILookup<string, Klassenvorgabeleitung>> VorgabeleitungenAsync(Guid vorhabenId, CancellationToken abbruch) =>
        (await db.Gueltig<Klassenvorgabeleitung>(ausfuehrung.Heute).Where(x => x.VorhabenId == vorhabenId).OrderBy(x => x.Funktion).ThenBy(x => x.PersonId)
            .ToListAsync(abbruch)).ToLookup(x => x.Klassenname);

    /// <summary>Kürzel der Klassenleitung, bei einem Team alle („BRE / LOR“); null, wenn niemand leitet.</summary>
    private static string? Leitungstext(IEnumerable<Klassenvorgabeleitung> leitungen, IReadOnlyDictionary<Guid, string> kuerzel)
    {
        var team = leitungen.Where(l => l.Funktion == Klassenleitungsfunktion.Leitung).Select(l => kuerzel.GetValueOrDefault(l.PersonId) ?? "?").ToList();
        return team.Count == 0 ? null : string.Join(" / ", team);
    }

    /// <summary>Prüfwert des Eingabestands: jede Änderung an Schritten oder Echtdaten macht den letzten Lauf veraltet (R2, R3).</summary>
    public async Task<string> EingabestandAsync(Wechselvorhaben w, CancellationToken abbruch = default)
    {
        var sb = new StringBuilder();
        foreach (var x in await db.Q<WechselNeuaufnahme>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).OrderBy(x => x.PersonId).ToListAsync(abbruch))
        {
            sb.Append(x.PersonId).Append(x.Jahrgang);
        }

        foreach (var x in await db.Q<WechselAbgang>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).OrderBy(x => x.PersonId).ToListAsync(abbruch))
        {
            sb.Append(x.PersonId).Append(x.Abgangsgrund);
        }

        foreach (var x in await db.Q<Versetzungsentscheidung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).OrderBy(x => x.PersonId).ToListAsync(abbruch))
        {
            sb.Append(x.PersonId).Append(x.Ergebnis);
        }

        foreach (var x in await db.Q<Klassenvorgabe>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).OrderBy(x => x.Name).ToListAsync(abbruch))
        {
            sb.Append(x.Name).Append(x.Kapazitaet).Append(x.RaumId);
        }

        foreach (var g in (await VorgabeleitungenAsync(w.Id, abbruch)).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            foreach (var l in g)
            {
                sb.Append(g.Key).Append(l.PersonId).Append(l.Funktion);
            }
        }

        foreach (var x in await db.Q<Klassenzuteilung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).OrderBy(x => x.PersonId).ToListAsync(abbruch))
        {
            sb.Append(x.PersonId).Append(x.Klassenname);
        }

        var schueler = await db.Gueltig<Zugehoerigkeit>(ausfuehrung.Heute).CountAsync(z => z.SchuleId == w.SchuleId && z.Art == Zugehoerigkeitsart.Schueler, abbruch);
        sb.Append(schueler);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())))[..16];
    }

    /// <summary>Plausibilitätsprüfungen (Befunde) auf dem Eingabestand.</summary>
    public async Task<List<Befund>> BefundeAsync(Wechselvorhaben w, CancellationToken abbruch = default)
    {
        var befunde = new List<Befund>();
        var schueler = await AktuelleSchuelerAsync(w, ausfuehrung.Heute, abbruch);
        var abgaenge = await db.Q<WechselAbgang>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var versetzungen = await db.Q<Versetzungsentscheidung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var zuteilungen = await db.Q<Klassenzuteilung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var vorgaben = await db.Q<Klassenvorgabe>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var neu = await db.Q<WechselNeuaufnahme>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var hoechst = (await regeln.WertAsync(w.SchuleId, Regelschluessel.Klassenhoechstgroesse, ausfuehrung.Heute, abbruch));
        var namen = await verzeichnis.KurzAsync(schueler.Select(s => s.Person).Concat(neu.Select(n => n.PersonId)), ausfuehrung.Heute, abbruch);
        foreach (var s in schueler.Where(s => abgaenge.All(a => a.PersonId != s.Person) && versetzungen.All(x => x.PersonId != s.Person)))
        {
            befunde.Add(new Befund { Stufe = Befundstufe.Blockierend, Code = "VERSETZUNG_FEHLT", Text = $"Versetzungsentscheidung fehlt: {namen[s.Person].Anzeigename} ({s.Name})", Schritt = 3 });
        }

        foreach (var a in abgaenge.Where(a => string.IsNullOrWhiteSpace(a.Abgangsgrund)))
        {
            befunde.Add(new Befund { Stufe = Befundstufe.Blockierend, Code = "ABGANGSGRUND_FEHLT", Text = "Abgangsgrund fehlt", Schritt = 2 });
        }

        foreach (var p in versetzungen.Select(v => v.PersonId).Concat(neu.Select(n => n.PersonId)).Where(p => zuteilungen.All(z => z.PersonId != p)))
        {
            befunde.Add(new Befund { Stufe = Befundstufe.Blockierend, Code = "OHNE_KLASSE", Text = $"Kind ohne Klasse: {namen.GetValueOrDefault(p)?.Anzeigename}", Schritt = 4 });
        }

        var vorgabeleitungen = await VorgabeleitungenAsync(w.Id, abbruch);
        foreach (var k in vorgaben)
        {
            var n = zuteilungen.Count(z => z.Klassenname == k.Name);
            if (!vorgabeleitungen[k.Name].Any(l => l.Funktion == Klassenleitungsfunktion.Leitung))
            {
                befunde.Add(new Befund { Stufe = Befundstufe.Blockierend, Code = "OHNE_KLASSENLEITUNG", Text = $"Klasse {k.Name} ohne Klassenleitung", Schritt = 5 });
            }

            if (n > hoechst.AlsZahl)
            {
                befunde.Add(new Befund { Stufe = Befundstufe.Warnung, Code = $"UEBER_HOECHSTGROESSE_{k.Name}", Text = $"Klasse {k.Name} über Höchstgröße ({n} > {hoechst.Wert}, {hoechst.Begruendung})", Schritt = 4 });
            }

            if (n == 0)
            {
                befunde.Add(new Befund { Stufe = Befundstufe.Hinweis, Code = $"LEER_{k.Name}", Text = $"Klasse {k.Name} bleibt leer", Schritt = 4 });
            }
        }

        var quittiert = await db.Q<Befundquittung>().Where(q => q.VorhabenId == w.Id).Select(q => q.Code).ToListAsync(abbruch);
        return befunde.Where(b => b.Stufe != Befundstufe.Warnung || !quittiert.Contains(b.Code)).ToList();
    }

    /// <summary>Nur Warnungen können quittiert werden („bewusst so“), blockierende Befunde nicht (UC-214).</summary>
    public async Task QuittierenAsync(string code, string grund, CancellationToken abbruch = default)
    {
        await PflegenDarfAsync(abbruch);
        var w = await VorhabenAsync(abbruch);
        var befund = (await BefundeAsync(w, abbruch)).FirstOrDefault(b => b.Code == code);
        if (befund?.Stufe == Befundstufe.Blockierend)
        {
            throw new FachlicherFehler("BLOCKIEREND", "Blockierende Befunde müssen behoben werden; quittieren lassen sich nur Warnungen.");
        }

        var v = vorgaenge.Neu("Warnung quittiert", Umkehrbarkeit.Umkehrbar, grund);
        db.Add(new Befundquittung { VorhabenId = w.Id, Code = code, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<Wechselstand> StandAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Schuljahreswechsel, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var w = await VorhabenAsync(abbruch);
        var status = await db.Q<Wechselstatuswechsel>().Where(s => s.VorhabenId == w.Id).Join(db.Q<Vorgang>(), s => s.VorgangId, v => v.Id, (s, v) => new { s.Status, v.Zeitpunkt })
            .OrderBy(s => s.Zeitpunkt).Select(s => (Wechselstatus?)s.Status).LastOrDefaultAsync(abbruch) ?? Wechselstatus.InBearbeitung;
        var schueler = await AktuelleSchuelerAsync(w, ausfuehrung.Heute, abbruch);
        var abgaenge = await db.Q<WechselAbgang>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var versetzungen = await db.Q<Versetzungsentscheidung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var zuteilungen = await db.Q<Klassenzuteilung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var neu = await db.Q<WechselNeuaufnahme>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(schueler.Select(s => s.Person).Concat(neu.Select(n => n.PersonId)), ausfuehrung.Heute, abbruch);
        var kinder = schueler.Select(s => new Wechselkind(s.Person, namen[s.Person].Sortiername(), s.Name, s.Jahrgang, "Schüler/in",
                versetzungen.FirstOrDefault(x => x.PersonId == s.Person)?.Ergebnis, zuteilungen.FirstOrDefault(z => z.PersonId == s.Person)?.Klassenname,
                abgaenge.FirstOrDefault(a => a.PersonId == s.Person)?.Abgangsgrund))
            .Concat(neu.Select(n => new Wechselkind(n.PersonId, namen[n.PersonId].Sortiername(), null, null, n.Quelle, null, zuteilungen.FirstOrDefault(z => z.PersonId == n.PersonId)?.Klassenname, null)))
            .OrderBy(k => k.AlteKlasse ?? "~", StringComparer.Ordinal).ThenBy(k => k.Name, StringComparer.Ordinal).ToList();
        var klassen = await KlassenstandAsync(w, zuteilungen, abbruch);
        var lauf = await db.Q<Wechsellauf>().Where(l => l.VorhabenId == w.Id).OrderByDescending(l => l.Nummer).FirstOrDefaultAsync(abbruch);
        var eingabe = await EingabestandAsync(w, abbruch);
        var freigaben = lauf is null ? [] : await db.Q<WechselFreigabe>().Where(f => f.LaufId == lauf.Id).Select(f => f.PersonId).ToListAsync(abbruch);
        return new(w, status, kinder, klassen, await BefundeAsync(w, abbruch), lauf, lauf?.Eingabestand == eingabe, freigaben, eingabe);
    }

    private async Task<List<Klassenstand>> KlassenstandAsync(Wechselvorhaben w, List<Klassenzuteilung> zuteilungen, CancellationToken abbruch)
    {
        var vorgaben = await db.Q<Klassenvorgabe>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).OrderBy(x => x.Name).ToListAsync(abbruch);
        var kuerzel = await verzeichnis.KuerzelAsync(w.SchuleId, ausfuehrung.Heute, abbruch);
        var leitungen = await VorgabeleitungenAsync(w.Id, abbruch);
        var ids = zuteilungen.Select(z => z.PersonId).ToList();
        var weiblich = await db.Gueltig<Personenkern>(ausfuehrung.Heute).Where(k => ids.Contains(k.PersonId) && k.Geschlecht == Geschlecht.Weiblich).Select(k => k.PersonId).ToListAsync(abbruch);
        var raumIds = vorgaben.Where(v => v.RaumId != null).Select(v => v.RaumId!.Value).ToList();
        var raeume = await db.Gueltig<Raumangaben>(ausfuehrung.Heute).Where(r => raumIds.Contains(r.RaumId)).ToDictionaryAsync(r => r.RaumId, r => r.Name, abbruch);
        return vorgaben.Select(k => new Klassenstand(k.Name, k.Jahrgang, k.Kapazitaet, zuteilungen.Count(z => z.Klassenname == k.Name),
            zuteilungen.Count(z => z.Klassenname == k.Name && weiblich.Contains(z.PersonId)), Leitungstext(leitungen[k.Name], kuerzel),
            k.RaumId is { } r ? raeume.GetValueOrDefault(r) : null)).ToList();
    }

    /// <summary>
    /// Die Übernahme (Schritt 9 bzw. im Trockenlauf): ein Vorgang „Schuljahreswechsel“, alle Änderungen mit Gültigkeit ab Stichtag (F3), Elterninformation
    /// gestaffelt zum Stichtag über den Postausgang (FA-225). Liefert die Änderungen je Person für den Bericht.
    /// </summary>
    private async Task<(Vorgang Vorgang, List<string> Aenderungen)> UebernehmenAsync(Wechselvorhaben w, CancellationToken abbruch)
    {
        var name = (await db.Q<Schuljahr>().SingleAsync(s => s.Id == w.NachSchuljahrId, abbruch)).Name;
        var v = vorgaenge.Neu($"Schuljahreswechsel {name}", Umkehrbarkeit.Umkehrbar, schuleId: w.SchuleId);
        var stichtag = w.Stichtag;
        var aenderungen = new List<string>();
        var vorgaben = await db.Q<Klassenvorgabe>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var zuteilungen = await db.Q<Klassenzuteilung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var abgaenge = await db.Q<WechselAbgang>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var neu = await db.Q<WechselNeuaufnahme>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var schueler = await AktuelleSchuelerAsync(w, stichtag.AddDays(-1), abbruch);
        var namen = await verzeichnis.KurzAsync(schueler.Select(s => s.Person).Concat(neu.Select(n => n.PersonId)), ausfuehrung.Heute, abbruch);
        var standort = await db.Q<Domain.Mandanten.Standort>().Where(s => s.SchuleId == w.SchuleId).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(abbruch);
        var neueKlassen = new Dictionary<string, Guid>();
        var vorgabeleitungen = await VorgabeleitungenAsync(w.Id, abbruch);
        foreach (var k in vorgaben)
        {
            var g = new Lerngruppe { SchuleId = w.SchuleId, SchuljahrId = w.NachSchuljahrId, Art = Lerngruppenart.Klasse };
            db.Add(g);
            db.Add(Zeitachse.Erfassen(new Lerngruppenangaben { LerngruppeId = g.Id, Name = k.Name, Jahrgang = k.Jahrgang, KlassenraumId = k.RaumId, StandortId = standort }, stichtag, null, v));
            foreach (var l in vorgabeleitungen[k.Name])
            {
                db.Add(Zeitachse.Erfassen(new Klassenleitung { KlasseId = g.Id, PersonId = l.PersonId, Funktion = l.Funktion }, stichtag, null, v));
            }

            neueKlassen[k.Name] = g.Id;
        }

        // bisherige Klassenzugehörigkeiten enden zum Stichtag
        var ids = schueler.Select(s => s.Person).ToList();
        var mitglied = await db.Q<Lerngruppenmitgliedschaft>().Where(m => ids.Contains(m.PersonId) && m.ErsetztDurchId == null).ToListAsync(abbruch);
        foreach (var g in mitglied.Where(m => m.Ueberschneidet(stichtag, null)).GroupBy(m => (m.PersonId, m.LerngruppeId)))
        {
            db.Anwenden(Zeitachse.Setzen(g.ToList(), null, stichtag, null, v, Erfassungsart.AenderungAbDatum));
        }

        foreach (var a in abgaenge)
        {
            var z = await db.Q<Zugehoerigkeit>().Where(x => x.PersonId == a.PersonId && x.SchuleId == w.SchuleId && x.Art == Zugehoerigkeitsart.Schueler).ToListAsync(abbruch);
            var aend = Zeitachse.Setzen(z, null, stichtag, null, v, Erfassungsart.AenderungAbDatum);
            foreach (var n in aend.Neu)
            {
                n.Abgangsgrund = a.Abgangsgrund;
            }

            db.Anwenden(aend);
            vorgaenge.Ereignis(v, Ereignisarten.ZugehoerigkeitBeendet, "Person", a.PersonId, stichtag.AddDays(-1));
            aenderungen.Add($"{namen[a.PersonId].Anzeigename}: {schueler.First(s => s.Person == a.PersonId).Name} → Abgang ({a.Abgangsgrund})");
        }

        foreach (var n in neu)
        {
            var z = await db.Q<Zugehoerigkeit>().Where(x => x.PersonId == n.PersonId && x.SchuleId == w.SchuleId && x.Art == Zugehoerigkeitsart.Angemeldet).ToListAsync(abbruch);
            db.Anwenden(Zeitachse.Setzen(z, null, stichtag, null, v, Erfassungsart.AenderungAbDatum));
            db.Add(Zeitachse.Erfassen(new Zugehoerigkeit { PersonId = n.PersonId, SchuleId = w.SchuleId, Art = Zugehoerigkeitsart.Schueler }, stichtag, null, v));
            vorgaenge.Ereignis(v, Ereignisarten.ZugehoerigkeitBegonnen, "Person", n.PersonId, stichtag);
        }

        foreach (var zu in zuteilungen)
        {
            if (!neueKlassen.TryGetValue(zu.Klassenname, out var klasse))
            {
                continue;
            }

            db.Add(Zeitachse.Erfassen(new Lerngruppenmitgliedschaft { LerngruppeId = klasse, PersonId = zu.PersonId,
                Anlass = neu.Any(n => n.PersonId == zu.PersonId) ? Mitgliedschaftsanlass.Aufnahme : Mitgliedschaftsanlass.Versetzung }, stichtag, null, v));
            var alt = schueler.FirstOrDefault(s => s.Person == zu.PersonId).Name ?? "neu";
            aenderungen.Add($"{namen[zu.PersonId].Anzeigename}: {alt} → {zu.Klassenname}");
        }

        // Elterninformation zum Stichtag (gestaffelt, FA-225): Klasse und Klassenleitung
        var kuerzel = await verzeichnis.KuerzelAsync(w.SchuleId, ausfuehrung.Heute, abbruch);
        foreach (var zu in zuteilungen)
        {
            var k = vorgaben.First(x => x.Name == zu.Klassenname);
            var titel = $"Schuljahr {name}: Klasse {zu.Klassenname}";
            var text = $"{namen[zu.PersonId].Vorname} besucht ab {stichtag:dd.MM.yyyy} die Klasse {zu.Klassenname}. Klassenleitung: {Leitungstext(vorgabeleitungen[k.Name], kuerzel) ?? "folgt"}.";
            foreach (var b in await familie.BefugteAsync(zu.PersonId, Befugnis.Zustellung, ausfuehrung.Heute, abbruch))
            {
                await postausgang.SendenAsync(v, Ausgangskanal.Push, b.PersonId, b.PersonId is { } pid ? Pseudonym.Person(pid) : "Organisation", titel, text, null, null, abbruch,
                    Schulzeit.AlsUtc(stichtag, new TimeOnly(8, 0)));
            }
        }

        vorgaenge.Bezug(v, "Wechselvorhaben", w.Id);
        vorgaenge.Ereignis(v, Ereignisarten.SchuljahreswechselScharf, "Wechselvorhaben", w.Id, stichtag);
        return (v, aenderungen);
    }

    /// <summary>
    /// Trockenlauf (UC-213): dieselbe Übernahme in einer Transaktion im Kontext „Trockenlauf“, danach Rücknahme der Transaktion. Bericht wird
    /// eingefroren (Dokument mit Prüfsumme) und erhält eine Laufnummer. NFA-18: unter 5 Minuten für 2.000 Schüler/innen.
    /// </summary>
    public async Task<(Wechsellauf Lauf, Wechselbericht Bericht)> TrockenlaufAsync(CancellationToken abbruch = default)
    {
        await PflegenDarfAsync(abbruch);
        var uhr = Stopwatch.StartNew();
        var w = await VorhabenAsync(abbruch);
        var nummer = (await db.Q<Wechsellauf>().Where(l => l.VorhabenId == w.Id).MaxAsync(l => (int?)l.Nummer, abbruch) ?? 0) + 1;
        var vorLauf = vorgaenge.Neu($"Trockenlauf {nummer} gestartet", Umkehrbarkeit.Umkehrbar);
        var lauf = new Wechsellauf { VorhabenId = w.Id, Nummer = nummer, Kontext = Ausfuehrungskontext.Trockenlauf, Zeitpunkt = ausfuehrung.Jetzt, Eingabestand = await EingabestandAsync(w, abbruch),
            VorgangId = vorLauf.Id };
        db.Add(lauf);
        var befunde = await BefundeAsync(w, abbruch);
        await db.SaveChangesAsync(abbruch);

        List<string> aenderungen;
        List<Postausgangseintrag> post;
        await using (var scope = bereiche.CreateAsyncScope())
        {
            var a = scope.ServiceProvider.GetRequiredService<Ausfuehrung>();
            (a.KontoId, a.PersonId, a.SchuleId, a.Kanal, a.ZweiterFaktor) = (ausfuehrung.KontoId, ausfuehrung.PersonId, ausfuehrung.SchuleId, ausfuehrung.Kanal, ausfuehrung.ZweiterFaktor);
            a.Kontext = Ausfuehrungskontext.Trockenlauf;
            a.TrockenlaufId = lauf.Id;
            var probe = scope.ServiceProvider.GetRequiredService<Datenbank>();
            await using var transaktion = await probe.Database.BeginTransactionAsync(abbruch);
            var dienst = scope.ServiceProvider.GetRequiredService<WechselDienst>();
            var vorhaben = await probe.Q<Wechselvorhaben>().SingleAsync(x => x.Id == w.Id, abbruch);
            (_, aenderungen) = await dienst.UebernehmenAsync(vorhaben, abbruch);
            await probe.SaveChangesAsync(abbruch);
            post = scope.ServiceProvider.GetRequiredService<Postsammler>().Eintraege.ToList();
            await transaktion.RollbackAsync(abbruch); // R1: keine Echtdaten verändert
        }

        var vorige = await db.Q<Wechsellauf>().Where(l => l.VorhabenId == w.Id && l.Nummer == nummer - 1).SingleOrDefaultAsync(abbruch);
        var vergleich = new List<string>();
        if (vorige is not null)
        {
            var alteBefunde = await db.Q<Befund>().Where(b => b.LaufId == vorige.Id).ToListAsync(abbruch);
            vergleich.AddRange(alteBefunde.Where(b => befunde.All(n => n.Code != b.Code)).Select(b => $"Befund behoben: {b.Text}"));
            vergleich.AddRange(befunde.Where(b => alteBefunde.All(n => n.Code != b.Code)).Select(b => $"Befund neu: {b.Text}"));
            vergleich.Add($"Änderungen: {aenderungen.Count} (vorher {vorige.AnzahlAenderungen})");
        }

        var zuteilungen = await db.Q<Klassenzuteilung>().Where(x => x.VorhabenId == w.Id && x.ErsetztDurchId == null).ToListAsync(abbruch);
        var klassen = await KlassenstandAsync(w, zuteilungen, abbruch);
        var stichproben = post.Take(5).Select(p => $"{p.Kanal} ab {Schulzeit.Lokal(p.Zeitpunkt):dd.MM.yyyy}: {p.Betreff}").ToList();
        var bericht = new Wechselbericht(nummer, aenderungen, klassen, stichproben, post.Count, befunde, vergleich, uhr.Elapsed, "");
        var text = new StringBuilder();
        text.Append($"Trockenlauf Nr. {nummer} vom {Schulzeit.Lokal(ausfuehrung.Jetzt):dd.MM.yyyy HH:mm}, Stichtag {w.Stichtag:dd.MM.yyyy}, Dauer {uhr.Elapsed.TotalSeconds:0.0} s.\n\n");
        text.Append("Klassen:\n").AppendJoin("\n", klassen.Select(k => $"{k.Name}: {k.Kinder} Kinder ({k.Maedchen} Mädchen), Klassenleitung {k.Klassenleitung ?? "fehlt"}, Raum {k.Raum ?? "–"}"));
        text.Append("\n\nBefunde:\n").AppendJoin("\n", befunde.Select(b => $"{b.Stufe}: {b.Text}").DefaultIfEmpty("keine"));
        text.Append($"\n\nPostausgang: {post.Count} Nachrichten würden versendet (zum Stichtag).\n").AppendJoin("\n", stichproben);
        if (vergleich.Count > 0)
        {
            text.Append("\n\nVergleich zum vorigen Lauf:\n").AppendJoin("\n", vergleich);
        }

        text.Append("\n\nÄnderungen je Person (Auszug):\n").AppendJoin("\n", aenderungen.Take(400));
        var kontext = ausfuehrung.Kontext;
        ausfuehrung.Kontext = Ausfuehrungskontext.Trockenlauf;
        var dok = await dokumente.ErzeugenAsync(vorLauf, Dokumentart.BerichtTrockenlauf, "Wechsellauf", lauf.Id, ausfuehrung.Heute, $"Bericht Trockenlauf Nr. {nummer}", text.ToString(),
            "Bericht eines Trockenlaufs – ohne Wirkung nach außen.", abbruch: abbruch);
        ausfuehrung.Kontext = kontext;
        lauf.BerichtId = dok.Id;
        lauf.AnzahlAenderungen = aenderungen.Count;
        lauf.AnzahlPostausgang = post.Count;
        lauf.Dauer = uhr.Elapsed;
        foreach (var b in befunde)
        {
            b.LaufId = lauf.Id;
            db.Add(b);
        }

        await db.SaveChangesAsync(abbruch);
        return (lauf, bericht);
    }

    /// <summary>Freigabe zur Scharfschaltung (FA-223): Schulleitung mit zweitem Faktor; zwei verschiedene Personen; aktueller Lauf ohne blockierende Befunde.</summary>
    public async Task<Freigabe> DarfFreigebenAsync(CancellationToken abbruch = default)
    {
        var lesen = await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Schuljahreswechsel, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        if (!lesen.Erlaubt)
        {
            return lesen;
        }

        var stand = await StandAsync(abbruch);
        if (stand.Status == Wechselstatus.ScharfGeschaltet)
        {
            return Freigabe.Nein("SCHON_SCHARF", "Der Schuljahreswechsel ist bereits scharf geschaltet.");
        }

        if (stand.LetzterLauf is null || !stand.LaufAktuell)
        {
            return Freigabe.Nein("LAUF_VERALTET", stand.LetzterLauf is null ? "Bitte zuerst einen Trockenlauf starten."
                : $"Bitte zuerst einen neuen Trockenlauf starten – seit Lauf {stand.LetzterLauf.Nummer} hat sich der Eingabestand geändert.", null, new Sprungziel("Trockenlauf starten", "schuljahreswechsel?schritt=7"));
        }

        if (stand.Befunde.Any(b => b.Stufe == Befundstufe.Blockierend))
        {
            return Freigabe.Nein("BEFUNDE", $"Noch {stand.Befunde.Count(b => b.Stufe == Befundstufe.Blockierend)} blockierende Befunde.");
        }

        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            return Freigabe.Nein("KEIN_RECHT", "Scharf schalten geben zwei Personen der Schulleitung frei.", "Schulleitung");
        }

        if (!ausfuehrung.ZweiterFaktor)
        {
            return Freigabe.Nein("ZWEITER_FAKTOR", "Die Freigabe braucht eine Anmeldung mit zweitem Faktor.", null, new Sprungziel("Zweiten Faktor einrichten", "konto"));
        }

        return stand.Freigaben.Contains(ausfuehrung.Person) ? Freigabe.Nein("SCHON_FREIGEGEBEN", "Sie haben bereits freigegeben; die zweite Freigabe muss eine andere Person erteilen.") : Freigabe.Ja;
    }

    /// <summary>Freigabe erteilen; die zweite Freigabe schaltet sofort scharf (Gültigkeit ab Stichtag, F3).</summary>
    public async Task<NaechsteSchritte> FreigebenAsync(CancellationToken abbruch = default)
    {
        (await DarfFreigebenAsync(abbruch)).Sicherstellen();
        var stand = await StandAsync(abbruch);
        var v = vorgaenge.Neu("Schuljahreswechsel freigegeben", Umkehrbarkeit.Umkehrbar);
        db.Add(new WechselFreigabe { LaufId = stand.LetzterLauf!.Id, PersonId = ausfuehrung.Person, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        if (stand.Freigaben.Count + 1 < 2)
        {
            return NaechsteSchritte.Mit("Erste Freigabe erteilt. Eine zweite Person der Schulleitung muss freigeben.", new Folgeschritt("Zur Übersicht", "schuljahreswechsel", true));
        }

        vorgaenge.Neu("Sicherungspunkt vor Schuljahreswechsel", Umkehrbarkeit.NurKorrigierbar, "technischer Notfallpunkt (FA-224) ⚑ pg_dump im Betrieb");
        var (wv, aenderungen) = await UebernehmenAsync(stand.Vorhaben, abbruch);
        db.Add(new Wechselstatuswechsel { VorhabenId = stand.Vorhaben.Id, Status = Wechselstatus.ScharfGeschaltet, VorgangId = wv.Id });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Scharf geschaltet: {aenderungen.Count} Änderungen gelten ab {stand.Vorhaben.Stichtag:dd.MM.yyyy}; bis dahin gilt alles Alte. Elterninformationen gehen am Stichtag hinaus.",
            new Folgeschritt("Abschlussbericht", "schuljahreswechsel", true), new Folgeschritt("Rückgängig-Frist beachten", "schuljahreswechsel"));
    }

    /// <summary>Rückgängig vor dem Stichtag (FA-224): Rücknahme des ganzen Vorgangs; nicht versendete Ausgänge werden zurückgezogen.</summary>
    public async Task<NaechsteSchritte> ZuruecknehmenAsync(string grund, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Zurücknehmen darf die Schulleitung.", "Schulleitung");
        }

        var w = await VorhabenAsync(abbruch);
        var scharf = await db.Q<Wechselstatuswechsel>().Where(s => s.VorhabenId == w.Id && s.Status == Wechselstatus.ScharfGeschaltet).OrderByDescending(s => s.Id).FirstOrDefaultAsync(abbruch)
                     ?? throw new FachlicherFehler("NICHT_SCHARF", "Der Schuljahreswechsel ist nicht scharf geschaltet.");
        if (ausfuehrung.Heute >= w.Stichtag)
        {
            throw new FachlicherFehler("NACH_STICHTAG", "Nach dem Stichtag gibt es keine Rücknahme als Ganzes mehr; bitte gezielte Korrekturen je Person (Klassenwechsel mit Grund).");
        }

        var versendet = await db.Q<Postausgangseintrag>().CountAsync(p => p.VorgangId == scharf.VorgangId && p.Status == Ausgangsstatus.Versendet, abbruch);
        var v = vorgaenge.Neu("Schuljahreswechsel zurückgenommen", Umkehrbarkeit.NurKorrigierbar, grund);
        v.MachtRueckgaengigId = scharf.VorgangId;
        db.Add(new Wechselstatuswechsel { VorhabenId = w.Id, Status = Wechselstatus.Zurueckgenommen, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        var n = await ruecknahme.ZuruecknehmenAsync(scharf.VorgangId, v.Id, abbruch);
        return NaechsteSchritte.Mit($"Zurückgenommen ({n} Versionen).{(versendet > 0 ? $" Hinweis: {versendet} Nachrichten sind bereits draußen." : "")}",
            new Folgeschritt("Zur Übersicht", "schuljahreswechsel", true));
    }

}

public static class Erweiterungen
{
    public static string Sortiername(this Personenkurz p) => $"{p.Nachname}, {p.Vorname}";
}
