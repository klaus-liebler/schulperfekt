using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Wohlbefinden;

namespace SchulPerfekt.Application.Wohlbefinden;

/// <summary>Offene Abfrage für ein Kind (ohne Hinweis, ob es schon geantwortet hat, außer für sich selbst).</summary>
public sealed record OffeneAbfrage(Guid Id, string Frage, string Klasse, DateOnly Ende, bool Beantwortet);

/// <summary>Ergebnis einer Abfrage: Anteile nur ab der Mindestgröße, sonst nur die Zahl der Antworten.</summary>
public sealed record Stimmungsergebnis(Guid Id, string Klasse, string Frage, DateOnly Beginn, DateOnly Ende, int Antworten, int Mindestgroesse,
    int? Gut, int? Mittel, int? Schlecht)
{
    public bool Auswertbar => Gut is not null;
}

/// <summary>Zusammengefasste Stimmung der Schule (Startseite): Anteil „gut“ über alle auswertbaren Abfragen der letzten Wochen.</summary>
public sealed record Schulstimmung(int? ProzentGut, int Antworten, int Klassen, string Zeitraum, int NeueMeldungen, int Wiedervorlagen = 0, int Kinderschutz = 0,
    int UeberfaelligeBeschwerden = 0);

public sealed record Kummerzeile(Guid Id, Kummerart Art, DateOnly Tag, string Text, bool Gelesen, string? Antwort, DateOnly? BeantwortetAm, bool VonEltern);

/// <summary>
/// Wohlbefinden (Modul 24, erste Version): anonyme Stimmungsabfragen je Klasse ab Jahrgang 3 mit Mindestgröße k (Schulregel
/// „Statistik.Mindestzellgroesse“, in NRW 5) und ein anonymer Kummerkasten an das Beratungsteam (FA-2401, FA-2403). Antworten und Meldungen tragen
/// keine Person; die Teilnahme wird getrennt vermerkt, damit niemand doppelt abstimmt. Das Absenden erzeugt keinen Vorgang mit Personenbezug.
/// </summary>
public sealed class WohlbefindenDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    Schulregeln regeln, ISchluesseldienst schluessel)
{
    /// <summary>Stimmungsabfragen erst ab diesem Jahrgang (jüngere Kinder sprechen mit der Klassenleitung) ⚑ Schulregel.</summary>
    public const int AbJahrgang = 3;

    private const int Hoechstlaenge = 2000;

    private async Task<int> MindestgroesseAsync(CancellationToken abbruch) =>
        (await regeln.WertAsync(ausfuehrung.Schule, SmartStatistikDienst.Mindestzellgroesse, ausfuehrung.Heute, abbruch)).AlsZahl;

    private async Task<(string Name, int Jahrgang)> KlasseAsync(Guid lerngruppe, CancellationToken abbruch)
    {
        var a = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => a.LerngruppeId == lerngruppe).Select(a => new { a.Name, a.Jahrgang }).FirstOrDefaultAsync(abbruch);
        return (a?.Name ?? "?", a?.Jahrgang ?? 0);
    }

    /// <summary>Abfrage in der eigenen Klasse starten (UC-2403); nur Klassenleitung (oder Schulleitung), nur ab Jahrgang 3, höchstens 14 Tage offen.</summary>
    public async Task<Guid> AbfrageStartenAsync(Guid klasse, string frage, int tage = 7, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Wohlbefinden, new Gegenstandsbereich(ausfuehrung.Schule, [klasse]), abbruch);
        var (name, jahrgang) = await KlasseAsync(klasse, abbruch);
        if (jahrgang < AbJahrgang)
        {
            throw new FachlicherFehler("JAHRGANG", $"Stimmungsabfragen gibt es ab Jahrgang {AbJahrgang}; in jüngeren Klassen ist das Gespräch der bessere Weg.");
        }

        if (string.IsNullOrWhiteSpace(frage) || frage.Length > 200)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte eine kurze Frage angeben (höchstens 200 Zeichen).");
        }

        var heute = ausfuehrung.Heute;
        if (await db.Q<Stimmungsabfrage>().AnyAsync(a => a.LerngruppeId == klasse && a.Ende >= heute, abbruch))
        {
            throw new FachlicherFehler("LAEUFT", $"In der {name} läuft schon eine Abfrage.");
        }

        var v = vorgaenge.Neu("Stimmungsabfrage gestartet");
        var a = new Stimmungsabfrage { SchuleId = ausfuehrung.Schule, LerngruppeId = klasse, Frage = frage.Trim(), Beginn = heute, Ende = heute.AddDays(Math.Clamp(tage, 1, 14)),
            VorgangId = v.Id };
        db.Add(a);
        vorgaenge.Bezug(v, "Lerngruppe", klasse);
        await db.SaveChangesAsync(abbruch);
        return a.Id;
    }

    /// <summary>Offene Abfragen der eigenen Klasse (für das Kind in der App).</summary>
    public async Task<IReadOnlyList<OffeneAbfrage>> OffenAsync(CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var person = ausfuehrung.Person;
        var klasse = (await verzeichnis.KlassenAsync([person], heute, abbruch)).GetValueOrDefault(person);
        if (klasse.Id == Guid.Empty)
        {
            return [];
        }

        var offen = await db.Q<Stimmungsabfrage>().Where(a => a.LerngruppeId == klasse.Id && a.Beginn <= heute && heute <= a.Ende).ToListAsync(abbruch);
        var ids = offen.Select(a => a.Id).ToList();
        var schon = await db.Q<Stimmungsteilnahme>().Where(t => ids.Contains(t.StimmungsabfrageId) && t.PersonId == person).Select(t => t.StimmungsabfrageId).ToListAsync(abbruch);
        return offen.Select(a => new OffeneAbfrage(a.Id, a.Frage, klasse.Name ?? "", a.Ende, schon.Contains(a.Id))).ToList();
    }

    /// <summary>Anonym antworten: nur Kinder der Klasse, nur einmal; gespeichert werden Stimmung und Tag, getrennt davon die Teilnahme.</summary>
    public async Task AntwortenAsync(Guid abfrageId, Stimmung stimmung, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var person = ausfuehrung.Person;
        var a = await db.Q<Stimmungsabfrage>().SingleOrDefaultAsync(x => x.Id == abfrageId, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Abfrage gibt es nicht.");
        var klasse = (await verzeichnis.KlassenAsync([person], heute, abbruch)).GetValueOrDefault(person);
        if (klasse.Id != a.LerngruppeId)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Diese Abfrage ist für eine andere Klasse.");
        }

        if (heute < a.Beginn || heute > a.Ende)
        {
            throw new FachlicherFehler("GESCHLOSSEN", "Diese Abfrage ist nicht mehr offen.");
        }

        if (await db.Q<Stimmungsteilnahme>().AnyAsync(t => t.StimmungsabfrageId == abfrageId && t.PersonId == person, abbruch))
        {
            throw new FachlicherFehler("SCHON_GEANTWORTET", "Du hast schon geantwortet. Danke!");
        }

        db.Add(new Stimmungsteilnahme { StimmungsabfrageId = abfrageId, PersonId = person });
        db.Add(new Stimmungsantwort { StimmungsabfrageId = abfrageId, Stimmung = stimmung, Tag = heute });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Ergebnisse der Abfragen, die die Person sehen darf (Klassenleitung: eigene Klassen; Schulleitung und Beratungsteam: alle) – Anteile erst ab k Antworten.</summary>
    public async Task<IReadOnlyList<Stimmungsergebnis>> ErgebnisseAsync(CancellationToken abbruch = default)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var alle = rollen.Any(r => r.Rolle is Rolle.Schulleitung or Rolle.Beratungsteam);
        var eigene = rollen.Where(r => r.Rolle == Rolle.Klassenleitung).SelectMany(r => r.Bereich).ToHashSet();
        if (!alle && eigene.Count == 0)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Ergebnisse sehen die Klassenleitung, die Schulleitung und das Beratungsteam.", "Klassenleitung");
        }

        var k = await MindestgroesseAsync(abbruch);
        var abfragen = await db.Q<Stimmungsabfrage>().Where(a => a.SchuleId == ausfuehrung.Schule).OrderByDescending(a => a.Beginn).Take(60).ToListAsync(abbruch);
        abfragen = abfragen.Where(a => alle || eigene.Contains(a.LerngruppeId)).ToList();
        var ids = abfragen.Select(a => a.Id).ToList();
        var antworten = (await db.Q<Stimmungsantwort>().Where(x => ids.Contains(x.StimmungsabfrageId)).Select(x => new { x.StimmungsabfrageId, x.Stimmung }).ToListAsync(abbruch))
            .ToLookup(x => x.StimmungsabfrageId, x => x.Stimmung);
        var namen = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(x => abfragen.Select(a => a.LerngruppeId).Contains(x.LerngruppeId))
            .ToDictionaryAsync(x => x.LerngruppeId, x => x.Name, abbruch);
        return abfragen.Select(a =>
        {
            var liste = antworten[a.Id].ToList();
            var ok = liste.Count >= k;
            return new Stimmungsergebnis(a.Id, namen.GetValueOrDefault(a.LerngruppeId, "?"), a.Frage, a.Beginn, a.Ende, liste.Count, k,
                ok ? liste.Count(s => s == Stimmung.Gut) : null, ok ? liste.Count(s => s == Stimmung.Mittel) : null, ok ? liste.Count(s => s == Stimmung.Schlecht) : null);
        }).ToList();
    }

    /// <summary>
    /// Stimmung der Schule für die Startseite (Schulleitung): Anteil „gut“ über die auswertbaren Abfragen der letzten 6 Wochen (nur Klassen ab k Antworten)
    /// und die Zahl ungelesener Meldungen im Kummerkasten – nur die Zahl, nie der Inhalt.
    /// </summary>
    public async Task<Schulstimmung?> SchuleAsync(CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Beratungsteam))
        {
            return null;
        }

        var k = await MindestgroesseAsync(abbruch);
        var seit = ausfuehrung.Heute.AddDays(-42);
        var abfragen = await db.Q<Stimmungsabfrage>().Where(a => a.SchuleId == ausfuehrung.Schule && a.Beginn >= seit && a.Beginn <= ausfuehrung.Heute).ToListAsync(abbruch);
        var ids = abfragen.Select(a => a.Id).ToList();
        var antworten = (await db.Q<Stimmungsantwort>().Where(x => ids.Contains(x.StimmungsabfrageId)).Select(x => new { x.StimmungsabfrageId, x.Stimmung }).ToListAsync(abbruch))
            .GroupBy(x => x.StimmungsabfrageId).Where(g => g.Count() >= k).SelectMany(g => g).ToList();
        var klassen = antworten.Select(a => a.StimmungsabfrageId).Distinct().Count();
        var neu = await db.Q<Kummermeldung>().CountAsync(m => m.SchuleId == ausfuehrung.Schule && m.GelesenAm == null, abbruch);
        var heute = ausfuehrung.Heute;
        var bereich = Gegenstandsbereich.Schule(ausfuehrung.Schule);
        var wiedervorlagen = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Beratung, bereich, abbruch)).Erlaubt
            ? await db.Q<Beratungsfall>().CountAsync(f => f.SchuleId == ausfuehrung.Schule && f.AbgeschlossenAm == null && f.Wiedervorlage <= heute, abbruch) : 0;
        var kinderschutz = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Kinderschutz, bereich, abbruch)).Erlaubt
            ? await db.Q<Domain.Foerderung.Kinderschutzvorgang>().CountAsync(k => k.SchuleId == ausfuehrung.Schule && k.AbgeschlossenAm == null, abbruch) : 0;
        var beschwerden = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Beschwerden, bereich, abbruch)).Erlaubt
            ? await db.Q<Beschwerde>().CountAsync(b => b.SchuleId == ausfuehrung.Schule && b.BeantwortetAm == null && b.Frist < heute, abbruch) : 0;
        if (abfragen.Count == 0 && neu == 0 && wiedervorlagen + kinderschutz + beschwerden == 0)
        {
            return null;
        }

        var jahrgaenge = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(x => abfragen.Select(a => a.LerngruppeId).Contains(x.LerngruppeId))
            .Select(x => x.Jahrgang).Distinct().OrderBy(j => j).ToListAsync(abbruch);
        var zeitraum = abfragen.Count == 0 ? "" : $"Abfrage Klasse {string.Join("/", jahrgaenge)}, {abfragen.Max(a => a.Beginn).ToString("MMMM", Kultur)}";
        return new Schulstimmung(antworten.Count == 0 ? null : (int)Math.Round(100.0 * antworten.Count(a => a.Stimmung == Stimmung.Gut) / antworten.Count), antworten.Count,
            klassen, zeitraum, neu, wiedervorlagen, kinderschutz, beschwerden);
    }

    private static readonly System.Globalization.CultureInfo Kultur = System.Globalization.CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Anonym melden (UC-2401), Kinder und Eltern: nur Text, Art und Tag; zurück kommt ein Fallcode für die Antwort. Kein Vorgang mit Person.</summary>
    public async Task<string> MeldenAsync(Kummerart art, string text, CancellationToken abbruch = default)
    {
        var kind = await rechte.HatRolleAsync(Rolle.Schueler);
        if (!kind && !await rechte.HatRolleAsync(Rolle.Sorgeberechtigt))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Der Kummerkasten ist für Kinder und ihre Eltern.");
        }

        if (string.IsNullOrWhiteSpace(text) || text.Length > Hoechstlaenge)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", $"Schreib bitte kurz, worum es geht (höchstens {Hoechstlaenge} Zeichen).");
        }

        var code = Fallcode();
        db.Add(new Kummermeldung { SchuleId = ausfuehrung.Schule, Art = art, Text = schluessel.Verschluesseln(Encoding.UTF8.GetBytes(text.Trim())), Tag = ausfuehrung.Heute,
            FallcodePruefwert = Pruefwert(code), VonEltern = !kind });
        await db.SaveChangesAsync(abbruch);
        return code;
    }

    /// <summary>Antwort zu einem Fallcode abrufen (ohne Anmeldung an der Person hängend; nur, wer den Code kennt).</summary>
    public async Task<(bool Gefunden, string? Antwort, DateOnly? Am)> AntwortAsync(string fallcode, CancellationToken abbruch = default)
    {
        var p = Pruefwert(fallcode.Trim().ToUpperInvariant());
        var m = await db.Q<Kummermeldung>().SingleOrDefaultAsync(x => x.SchuleId == ausfuehrung.Schule && x.FallcodePruefwert == p, abbruch);
        return m is null ? (false, null, null) : (true, m.Antwort is null ? null : Encoding.UTF8.GetString(schluessel.Entschluesseln(m.Antwort)), m.BeantwortetAm);
    }

    /// <summary>Meldungen für das Beratungsteam (UC-2402); jeder Lesezugriff wird von der Rechteprüfung protokolliert.</summary>
    public async Task<IReadOnlyList<Kummerzeile>> KummerkastenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Kummerkasten, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var liste = await db.Q<Kummermeldung>().Where(m => m.SchuleId == ausfuehrung.Schule).OrderByDescending(m => m.Tag).Take(100).ToListAsync(abbruch);
        return liste.Select(m => new Kummerzeile(m.Id, m.Art, m.Tag, Encoding.UTF8.GetString(schluessel.Entschluesseln(m.Text)), m.GelesenAm is not null,
            m.Antwort is null ? null : Encoding.UTF8.GetString(schluessel.Entschluesseln(m.Antwort)), m.BeantwortetAm, m.VonEltern)).ToList();
    }

    public async Task GelesenAsync(Guid meldung, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kummerkasten, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var m = await db.Q<Kummermeldung>().SingleAsync(x => x.Id == meldung && x.SchuleId == ausfuehrung.Schule, abbruch);
        m.GelesenAm ??= ausfuehrung.Heute;
        vorgaenge.Neu("Kummerkasten: Meldung gelesen");
        await db.SaveChangesAsync(abbruch);
    }

    public async Task BeantwortenAsync(Guid meldung, string antwort, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kummerkasten, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        if (string.IsNullOrWhiteSpace(antwort) || antwort.Length > Hoechstlaenge)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte eine Antwort schreiben.");
        }

        var m = await db.Q<Kummermeldung>().SingleAsync(x => x.Id == meldung && x.SchuleId == ausfuehrung.Schule, abbruch);
        m.GelesenAm ??= ausfuehrung.Heute;
        m.Antwort = schluessel.Verschluesseln(Encoding.UTF8.GetBytes(antwort.Trim()));
        m.BeantwortetAm = ausfuehrung.Heute;
        vorgaenge.Neu("Kummerkasten: Antwort hinterlegt");
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Fallcode aus 8 Zeichen ohne verwechselbare Zeichen, z. B. „K7QM-4TXA“.</summary>
    private static string Fallcode()
    {
        const string zeichen = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var b = RandomNumberGenerator.GetBytes(8);
        var s = new string(b.Select(x => zeichen[x % zeichen.Length]).ToArray());
        return s[..4] + "-" + s[4..];
    }

    private static string Pruefwert(string code) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("Kummerkasten:" + code)));
}
