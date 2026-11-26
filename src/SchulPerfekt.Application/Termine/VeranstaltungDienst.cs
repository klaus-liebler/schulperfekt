using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Vertretung;

namespace SchulPerfekt.Application.Termine;

public sealed record Veranstaltungsplan(Guid LerngruppeId, Veranstaltungsart Art, string Bezeichnung, DateOnly Von, DateOnly Bis, string Ort, decimal? KostenJeKind,
    IReadOnlyList<Guid> Begleitung, string Elternbrief, bool Oeffentlich = false);

public sealed record Rueckmeldezeile(Guid KindId, string Kind, string Status);

public sealed record Veranstaltungsansicht(SchulischeVeranstaltung Veranstaltung, string Lerngruppe, IReadOnlyList<string> Begleitung, bool Genehmigt,
    IReadOnlyList<Rueckmeldezeile> Rueckmeldungen, IReadOnlyList<string> Hinweise)
{
    public int Zusagen => Rueckmeldungen.Count(r => r.Status == "Zusage");

    public int Absagen => Rueckmeldungen.Count(r => r.Status == "Absage");

    public int Offen => Rueckmeldungen.Count(r => r.Status == "offen");
}

/// <summary>
/// Veranstaltungen und Ausflüge (FA-903, Wirkungskette W6 in Teilen): Klassenleitung plant mit Lerngruppe, Begleitung, Kosten und Elternbrief;
/// Konflikte (Klassenarbeit, Ferien) werden genannt. Die Schulleitung genehmigt (zweiter Faktor) – dann gehen der Elternbrief mit Zusage/Absage
/// und die Abwesenheit „Fahrt“ der Begleitung (für die Vertretung) raus. Teilnehmende sind im Klassenbuch „schulisch veranlasst“ erklärt; wer
/// absagt, nimmt nicht teil und wird im Unterricht der Parallelklasse erwartet.
/// </summary>
public sealed class VeranstaltungDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, KommunikationDienst kommunikation, VertretungDienst vertretung, Campus.MensaDienst mensa)
{
    public const string Absage = "absage";

    private Gegenstandsbereich Gruppe(Guid lerngruppe) => new(ausfuehrung.Schule, [lerngruppe]);

    public async Task<(Guid Id, IReadOnlyList<string> Hinweise)> PlanenAsync(Veranstaltungsplan p, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Termine, Gruppe(p.LerngruppeId), abbruch);
        if (string.IsNullOrWhiteSpace(p.Bezeichnung) || p.Bis < p.Von || p.Von < ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Bezeichnung und einen Zeitraum ab heute angeben („bis“ nicht vor „von“).");
        }

        if (string.IsNullOrWhiteSpace(p.Elternbrief))
        {
            throw new FachlicherFehler("ELTERNBRIEF_FEHLT", "Bitte den Text für die Eltern schreiben (Ablauf, Treffpunkt, Kosten, Mitzubringen).");
        }

        var hinweise = await KonflikteAsync(p, abbruch);
        var v = vorgaenge.Neu($"{p.Art.Anzeigetext()} geplant: {p.Bezeichnung.Trim()}");
        var ver = new SchulischeVeranstaltung
        {
            SchuleId = ausfuehrung.Schule, Bezeichnung = p.Bezeichnung.Trim(), Von = p.Von, Bis = p.Bis, Art = p.Art, LerngruppeId = p.LerngruppeId, Ort = p.Ort.Trim(),
            KostenJeKind = p.KostenJeKind, ErstelltDurchId = v.Id, Oeffentlich = p.Oeffentlich,
        };
        db.Add(ver);
        vorgaenge.Bezug(v, "SchulischeVeranstaltung", ver.Id);
        foreach (var kind in await plan.MitgliederAsync(p.LerngruppeId, p.Von, abbruch))
        {
            db.Add(Zeitachse.Erfassen(new Veranstaltungsteilnahme { VeranstaltungId = ver.Id, PersonId = kind }, p.Von, p.Bis.AddDays(1), v));
        }

        foreach (var b in p.Begleitung.Distinct())
        {
            db.Add(Zeitachse.Erfassen(new Veranstaltungsbegleitung { VeranstaltungId = ver.Id, PersonId = b }, p.Von, p.Bis.AddDays(1), v));
        }

        // Elternbrief als Entwurf mit Zusage/Absage; versendet wird erst mit der Genehmigung
        var frist = new[] { p.Von.AddDays(-2), ausfuehrung.Heute.AddDays(7) }.Min();
        ver.NachrichtId = await kommunikation.EntwurfAsync($"{p.Art.Anzeigetext()}: {p.Bezeichnung.Trim()} am {p.Von:dd.MM.yyyy}",
            p.Elternbrief.Trim() + (p.KostenJeKind is { } k ? $"\n\nKosten je Kind: {k:0.00} €." : ""),
            [new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = p.LerngruppeId }], Wichtigkeit.Wichtig, Bestaetigungsregel.MindestensEinSorgeberechtigter,
            Bestaetigungsart.ZusageAbsage, frist < ausfuehrung.Heute ? ausfuehrung.Heute : frist, 2, abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return (ver.Id, hinweise);
    }

    /// <summary>Konfliktprüfung (FA-901): Klassenarbeit der Lerngruppe im Zeitraum, unterrichtsfreie Tage, zweite Veranstaltung.</summary>
    private async Task<IReadOnlyList<string>> KonflikteAsync(Veranstaltungsplan p, CancellationToken abbruch)
    {
        var hinweise = new List<string>();
        var arbeiten = await db.Q<Leistungsnachweis>().Where(l => l.LerngruppeId == p.LerngruppeId && l.Art == Leistungsnachweisart.Klassenarbeit && l.Datum >= p.Von && l.Datum <= p.Bis)
            .ToListAsync(abbruch);
        hinweise.AddRange(arbeiten.Select(a => $"Am {a.Datum:dd.MM.} ist „{a.Titel}“ geplant – bitte verlegen."));
        for (var tag = p.Von; tag <= p.Bis; tag = tag.AddDays(1))
        {
            var k = await plan.KalendertagAsync(ausfuehrung.Schule, tag, p.LerngruppeId, abbruch);
            if (!k.Unterricht && tag.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                hinweise.Add($"{tag:dd.MM.}: {k.Bezeichnung}.");
            }
        }

        if (await db.Q<SchulischeVeranstaltung>().AnyAsync(v => v.LerngruppeId == p.LerngruppeId && v.Von <= p.Bis && v.Bis >= p.Von, abbruch))
        {
            hinweise.Add("Die Lerngruppe hat im Zeitraum schon eine andere Veranstaltung.");
        }

        return hinweise;
    }

    /// <summary>Genehmigung durch die Schulleitung: Elternbrief geht raus, Begleitung wird für die Vertretungsplanung abwesend gemeldet.</summary>
    public async Task<NaechsteSchritte> GenehmigenAsync(Guid id, CancellationToken abbruch = default)
    {
        var ver = await db.Q<SchulischeVeranstaltung>().SingleOrDefaultAsync(v => v.Id == id && v.SchuleId == ausfuehrung.Schule, abbruch)
                  ?? throw new FachlicherFehler("UNBEKANNT", "Diese Veranstaltung gibt es nicht.");
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Termine, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        if (ver.GenehmigtDurchId is not null)
        {
            return NaechsteSchritte.Mit("Bereits genehmigt.");
        }

        var v = vorgaenge.Neu("Veranstaltung genehmigt", Umkehrbarkeit.NurKorrigierbar);
        vorgaenge.Bezug(v, "SchulischeVeranstaltung", id);
        ver.GenehmigtDurchId = v.Id;
        await db.SaveChangesAsync(abbruch);
        if (ver.NachrichtId is { } n)
        {
            // automatische Folge der Genehmigung: geht mit dem Schulsiegel raus (CLAUDE.md „Signatur“), nicht mit der persönlichen Signatur
            var (konto, person, kanal, regel) = (ausfuehrung.KontoId, ausfuehrung.PersonId, ausfuehrung.Kanal, ausfuehrung.Regel);
            ausfuehrung.AlsAutomatik(ausfuehrung.Schule, "Veranstaltung genehmigt", ausfuehrung.Kontext);
            try
            {
                await kommunikation.VersendenAsync(n, abbruch);
            }
            finally
            {
                (ausfuehrung.KontoId, ausfuehrung.PersonId, ausfuehrung.Kanal, ausfuehrung.Regel) = (konto, person, kanal, regel);
            }
        }

        var begleitung = await db.Gueltig<Veranstaltungsbegleitung>(ver.Von).Where(b => b.VeranstaltungId == id).Select(b => b.PersonId).ToListAsync(abbruch);
        foreach (var person in begleitung)
        {
            await vertretung.MeldenAsync(person, Abwesenheitsart.Fahrt, ver.Von, ver.Bis, null, ver.Bezeichnung, abbruch);
        }

        // Wirkung auf die Mensa (FA-903): bei Ausflug und Klassenfahrt bestellte Essen der Teilnehmenden abbestellen und gutschreiben ⚑ Schulregel
        var essen = 0;
        if (ver.Art is Veranstaltungsart.Ausflug or Veranstaltungsart.Klassenfahrt)
        {
            var kinder = await db.Q<Veranstaltungsteilnahme>().Where(t => t.VeranstaltungId == id && t.ErsetztDurchId == null).Select(t => t.PersonId).Distinct().ToListAsync(abbruch);
            essen = await mensa.FuerVeranstaltungAbbestellenAsync(kinder, ver.Von, ver.Bis, ver.Bezeichnung, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Genehmigt. Elternbrief verschickt, {begleitung.Count} Begleitpersonen für die Vertretung als abwesend gemeldet"
                                    + (essen > 0 ? $", {essen} Mensaessen abbestellt." : "."),
            new Folgeschritt("Vertretung planen", "vertretung", true));
    }

    public async Task<Veranstaltungsansicht> AnsichtAsync(Guid id, CancellationToken abbruch = default)
    {
        var ver = await db.Q<SchulischeVeranstaltung>().SingleOrDefaultAsync(v => v.Id == id && v.SchuleId == ausfuehrung.Schule, abbruch)
                  ?? throw new FachlicherFehler("UNBEKANNT", "Diese Veranstaltung gibt es nicht.");
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Termine, ver.LerngruppeId is { } g ? Gruppe(g) : Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var kinder = ver.LerngruppeId is { } lg ? await plan.MitgliederAsync(lg, ver.Von, abbruch) : [];
        var namen = await verzeichnis.KurzAsync(kinder, ver.Von, abbruch);
        var antworten = ver.NachrichtId is { } n
            ? (await db.Q<Bestaetigung>().Where(b => b.NachrichtId == n).OrderBy(b => b.Id).ToListAsync(abbruch)).GroupBy(b => b.KindId).ToDictionary(g => g.Key, g => g.Last().Antwort)
            : [];
        var rueck = kinder.Select(k => new Rueckmeldezeile(k, namen[k].Anzeigename,
            antworten.TryGetValue(k, out var a) ? (a.Equals(Absage, StringComparison.OrdinalIgnoreCase) ? "Absage" : "Zusage") : "offen"))
            .OrderBy(r => r.Kind, StringComparer.CurrentCulture).ToList();
        var begleitung = await db.Gueltig<Veranstaltungsbegleitung>(ver.Von).Where(b => b.VeranstaltungId == id).Select(b => b.PersonId).ToListAsync(abbruch);
        var bNamen = await verzeichnis.KurzAsync(begleitung, ver.Von, abbruch);
        var gruppe = ver.LerngruppeId is { } l2 ? await db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(ver.Von).Where(a => a.LerngruppeId == l2).Select(a => a.Name).FirstOrDefaultAsync(abbruch) ?? "" : "";
        var hinweise = ver.LerngruppeId is { } l3 && ver.GenehmigtDurchId is null
            ? await KonflikteOhneSelbstAsync(ver, l3, abbruch)
            : [];
        return new Veranstaltungsansicht(ver, gruppe, begleitung.Select(b => bNamen[b].Anzeigename).ToList(), ver.GenehmigtDurchId is not null, rueck, hinweise);
    }

    private async Task<IReadOnlyList<string>> KonflikteOhneSelbstAsync(SchulischeVeranstaltung ver, Guid lerngruppe, CancellationToken abbruch)
    {
        var arbeiten = await db.Q<Leistungsnachweis>().Where(l => l.LerngruppeId == lerngruppe && l.Art == Leistungsnachweisart.Klassenarbeit && l.Datum >= ver.Von && l.Datum <= ver.Bis)
            .ToListAsync(abbruch);
        return arbeiten.Select(a => $"Am {a.Datum:dd.MM.} ist „{a.Titel}“ geplant – bitte verlegen.").ToList();
    }

    public async Task<IReadOnlyList<SchulischeVeranstaltung>> ListeAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Termine, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        return await db.Q<SchulischeVeranstaltung>().Where(v => v.SchuleId == ausfuehrung.Schule && v.Bis >= ausfuehrung.Heute.AddDays(-60)).OrderBy(v => v.Von).ToListAsync(abbruch);
    }
}

/// <summary>Absage der Eltern → Kind nimmt nicht teil: Teilnahme endet, im Klassenbuch wird es wieder erwartet (W6).</summary>
public sealed class VeranstaltungEmpfaenger(Datenbank db, Vorgaenge vorgaenge, Ausfuehrung ausfuehrung) : IEreignisempfaenger
{
    public string Name => "Teilnahme an Veranstaltungen";

    public bool Interessiert(string art) => art == Ereignisarten.BestaetigungEingegangen;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        var ver = await db.Q<SchulischeVeranstaltung>().FirstOrDefaultAsync(v => v.NachrichtId == ereignis.GegenstandId, abbruch);
        if (ver is null)
        {
            return;
        }

        var antworten = (await db.Q<Bestaetigung>().Where(b => b.NachrichtId == ver.NachrichtId).OrderBy(b => b.Id).ToListAsync(abbruch))
            .GroupBy(b => b.KindId).Select(g => g.Last()).Where(b => b.Antwort.Equals(VeranstaltungDienst.Absage, StringComparison.OrdinalIgnoreCase)).Select(b => b.KindId).ToList();
        var teilnahmen = await db.Q<Veranstaltungsteilnahme>().Where(t => t.VeranstaltungId == ver.Id && antworten.Contains(t.PersonId)).ToListAsync(abbruch);
        var aktiv = teilnahmen.Where(t => t.IstAktuell).ToList();
        if (aktiv.Count == 0)
        {
            return;
        }

        ausfuehrung.SchuleId ??= ver.SchuleId;
        var v = vorgaenge.Neu("Teilnahme abgesagt", Umkehrbarkeit.Umkehrbar, "Absage der Eltern", ver.SchuleId);
        foreach (var kind in aktiv.Select(t => t.PersonId).Distinct())
        {
            db.Anwenden(Zeitachse.Setzen(teilnahmen.Where(t => t.PersonId == kind), null, ver.Von, ver.Bis.AddDays(1), v, Erfassungsart.Korrektur));
        }

        await db.SaveChangesAsync(abbruch);
    }
}
