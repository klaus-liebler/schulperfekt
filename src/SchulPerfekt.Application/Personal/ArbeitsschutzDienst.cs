using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personal;

namespace SchulPerfekt.Application.Personal;

public sealed record Beurteilungszeile(Guid Id, string Gegenstand, DateOnly Durchgefuehrt, DateOnly NaechsteBis, bool Faellig, string? Ergebnis,
    IReadOnlyList<(Guid Id, string Text, DateOnly Frist, DateOnly? Erledigt)> Massnahmen);

public sealed record Unterweisungszeile(Guid Id, string Thema, DateOnly Datum, DateOnly Wiederholung, int Teilnehmende, IReadOnlyList<string> Fehlende);

public sealed record Ausbildungszeile(Guid Id, string Person, Ausbildungsart Art, string Ausbildungslehrkraft, string? Seminar, DateOnly Von, DateOnly Bis,
    IReadOnlyList<(DateOnly Datum, int Stunde, string Fach, string? Besuchende, Guid Id)> Besuche);

/// <summary>
/// Arbeitsschutz und Ausbildung (Modul 28, erste Version): Gefährdungsbeurteilungen mit Frist und Maßnahmen als Aufgabe für die Haustechnik (FA-2803),
/// Unterweisungen mit Teilnahme und Wiederholung (wer fehlt, steht dabei), Ausbildung im Vorbereitungsdienst, Praxissemester und Praktikum mit
/// Ausbildungslehrkraft und Unterrichtsbesuchen (FA-2804).
/// </summary>
public sealed class ArbeitsschutzDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    AufgabenDienst aufgaben)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public async Task<Guid> BeurteilungAsync(string gegenstand, string? ergebnis, int wiederholungMonate, IReadOnlyList<(string Text, DateOnly Frist)> massnahmen,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(gegenstand) || wiederholungMonate is < 1 or > 60)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte angeben, was beurteilt wurde, und eine Wiederholung zwischen 1 und 60 Monaten.");
        }

        var v = vorgaenge.Neu("Gefährdungsbeurteilung erfasst");
        var b = new Gefaehrdungsbeurteilung
        {
            SchuleId = ausfuehrung.Schule, Gegenstand = gegenstand.Trim(), Durchgefuehrt = ausfuehrung.Heute, NaechsteBis = ausfuehrung.Heute.AddMonths(wiederholungMonate),
            Ergebnis = string.IsNullOrWhiteSpace(ergebnis) ? null : ergebnis.Trim(), ErfasstVonId = ausfuehrung.Person, VorgangId = v.Id,
        };
        db.Add(b);
        foreach (var (text, frist) in massnahmen.Where(m => !string.IsNullOrWhiteSpace(m.Text)))
        {
            var m = new Arbeitsschutzmassnahme { BeurteilungId = b.Id, Text = text.Trim(), Frist = frist };
            db.Add(m);
            await aufgaben.AnlegenAsync(v, "Arbeitsschutzmassnahme", $"Massnahme:{m.Id:N}", "Arbeitsschutzmassnahme", m.Id, Rolle.Haustechnik, null,
                $"Arbeitsschutz {b.Gegenstand}: {m.Text}", Schulzeit.AlsUtc(frist, new TimeOnly(12, 0)), "arbeitsschutz", abbruch: abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return b.Id;
    }

    /// <summary>Fehlerhafte Beurteilung zurückziehen; offene Maßnahmen und ihre Aufgaben entfallen (Korrekturregel).</summary>
    public async Task BeurteilungZurueckziehenAsync(Guid beurteilung, string? grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch);
        var b = await db.Q<Gefaehrdungsbeurteilung>().SingleOrDefaultAsync(x => x.Id == beurteilung && x.SchuleId == ausfuehrung.Schule && x.StorniertUm == null, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Beurteilung gibt es nicht (mehr).");
        var um = await db.Q<Vorgang>().Where(v => v.Id == b.VorgangId).Select(v => v.Zeitpunkt).FirstOrDefaultAsync(abbruch);
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch)).Erlaubt;
        Korrekturregel.Pruefen(b.ErfasstVonId == ausfuehrung.Person, um, ausfuehrung.Jetzt, verwaltung, grund);
        var v = vorgaenge.Neu("Gefährdungsbeurteilung zurückgezogen", Umkehrbarkeit.NurKorrigierbar, grund);
        b.StorniertUm = ausfuehrung.Jetzt;
        b.Stornogrund = Korrekturregel.Grund(grund);
        foreach (var m in await db.Q<Arbeitsschutzmassnahme>().Where(m => m.BeurteilungId == b.Id && m.ErledigtAm == null).ToListAsync(abbruch))
        {
            await aufgaben.AutomatischSchliessenAsync(v, "Arbeitsschutzmassnahme", m.Id, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Teilnahme an einer Unterweisung zurückziehen (falsche Person angehakt); nur mit Begründung, außer kurz nach dem Erfassen.</summary>
    public async Task TeilnahmeZurueckziehenAsync(Guid unterweisung, Guid person, string? grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch);
        var u = await db.Q<Unterweisung>().SingleOrDefaultAsync(x => x.Id == unterweisung && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Unterweisung gibt es nicht.");
        var t = await db.Q<Unterweisungsteilnahme>().SingleOrDefaultAsync(x => x.UnterweisungId == u.Id && x.PersonId == person && x.StorniertUm == null, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Person ist nicht als teilnehmend erfasst.");
        var v0 = await db.Q<Vorgang>().Where(v => v.Id == u.VorgangId).Select(v => new { v.KontoId, v.Zeitpunkt }).FirstAsync(abbruch);
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch)).Erlaubt;
        Korrekturregel.Pruefen(v0.KontoId == ausfuehrung.KontoId, v0.Zeitpunkt, ausfuehrung.Jetzt, verwaltung, grund);
        vorgaenge.Neu("Teilnahme an Unterweisung zurückgezogen", Umkehrbarkeit.NurKorrigierbar, grund);
        t.StorniertUm = ausfuehrung.Jetzt;
        t.Stornogrund = Korrekturregel.Grund(grund);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Teilnehmende einer Unterweisung (für Korrekturen).</summary>
    public async Task<IReadOnlyList<Personenkurz>> TeilnehmendeAsync(Guid unterweisung, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch);
        var ids = await db.Q<Unterweisungsteilnahme>().Where(t => t.UnterweisungId == unterweisung && t.StorniertUm == null).Select(t => t.PersonId).ToListAsync(abbruch);
        return (await verzeichnis.KurzAsync(ids, ausfuehrung.Heute, abbruch)).Values.OrderBy(p => p.Anzeigename, StringComparer.CurrentCulture).ToList();
    }

    public async Task MassnahmeErledigtAsync(Guid massnahme, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch);
        var m = await db.Q<Arbeitsschutzmassnahme>().SingleOrDefaultAsync(x => x.Id == massnahme && x.ErledigtAm == null, abbruch)
                ?? throw new FachlicherFehler("NICHT_OFFEN", "Diese Maßnahme ist schon erledigt.");
        var v = vorgaenge.Neu("Arbeitsschutzmaßnahme erledigt");
        m.ErledigtAm = ausfuehrung.Heute;
        await aufgaben.AutomatischSchliessenAsync(v, "Arbeitsschutzmassnahme", m.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Beurteilungszeile>> BeurteilungenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch);
        var liste = await db.Q<Gefaehrdungsbeurteilung>().Where(b => b.SchuleId == ausfuehrung.Schule && b.StorniertUm == null).ToListAsync(abbruch);
        // je Gegenstand gilt die jüngste Beurteilung
        var aktuell = liste.GroupBy(b => b.Gegenstand).Select(g => g.OrderBy(b => b.Durchgefuehrt).Last()).OrderBy(b => b.NaechsteBis).ToList();
        var ids = aktuell.Select(b => b.Id).ToList();
        var massnahmen = await db.Q<Arbeitsschutzmassnahme>().Where(m => ids.Contains(m.BeurteilungId)).ToListAsync(abbruch);
        return aktuell.Select(b => new Beurteilungszeile(b.Id, b.Gegenstand, b.Durchgefuehrt, b.NaechsteBis, b.NaechsteBis <= ausfuehrung.Heute.AddDays(30), b.Ergebnis,
            massnahmen.Where(m => m.BeurteilungId == b.Id).OrderBy(m => m.Frist).Select(m => (m.Id, m.Text, m.Frist, m.ErledigtAm)).ToList())).ToList();
    }

    public async Task<Guid> UnterweisungAsync(string thema, DateOnly datum, int wiederholungMonate, IReadOnlyCollection<Guid> teilnehmende, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(thema))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte das Thema eintragen.");
        }

        var v = vorgaenge.Neu("Unterweisung erfasst");
        var u = new Unterweisung { SchuleId = ausfuehrung.Schule, Thema = thema.Trim(), Datum = datum, WiederholungMonate = wiederholungMonate, VorgangId = v.Id };
        db.Add(u);
        db.AddRange(teilnehmende.Distinct().Select(p => new Unterweisungsteilnahme { UnterweisungId = u.Id, PersonId = p }));
        await db.SaveChangesAsync(abbruch);
        return u.Id;
    }

    /// <summary>Je Thema die jüngste Unterweisung; „fehlen“ alle Beschäftigten ohne Teilnahme.</summary>
    public async Task<IReadOnlyList<Unterweisungszeile>> UnterweisungenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch);
        var liste = await db.Q<Unterweisung>().Where(u => u.SchuleId == ausfuehrung.Schule).ToListAsync(abbruch);
        var aktuell = liste.GroupBy(u => u.Thema).Select(g => g.OrderBy(u => u.Datum).Last()).OrderBy(u => u.Thema).ToList();
        var ids = aktuell.Select(u => u.Id).ToList();
        var teilnahmen = await db.Q<Unterweisungsteilnahme>().Where(t => ids.Contains(t.UnterweisungId) && t.StorniertUm == null).ToListAsync(abbruch);
        var beschaeftigte = await db.Gueltig<Domain.Personen.Beschaeftigung>(ausfuehrung.Heute).Where(b => b.SchuleId == ausfuehrung.Schule).Select(b => b.PersonId).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(beschaeftigte, ausfuehrung.Heute, abbruch);
        return aktuell.Select(u =>
        {
            var dabei = teilnahmen.Where(t => t.UnterweisungId == u.Id).Select(t => t.PersonId).ToHashSet();
            return new Unterweisungszeile(u.Id, u.Thema, u.Datum, u.Datum.AddMonths(u.WiederholungMonate), dabei.Count,
                beschaeftigte.Where(p => !dabei.Contains(p)).Select(p => namen[p].Anzeigename).OrderBy(n => n, StringComparer.CurrentCulture).ToList());
        }).ToList();
    }

    /// <summary>Beschäftigte für Unterweisungen und Ausbildung, fehlertolerant (FA-3227); mit dem Recht für Arbeitsschutz oder Ausbildung.</summary>
    public async Task<IReadOnlyList<Personenkurz>> BeschaeftigteSuchenAsync(string text, CancellationToken abbruch = default)
    {
        if (!(await rechte.PruefenAsync(Taetigkeit.Erfassen, Datenkategorie.Arbeitsschutz, Schulbereich, abbruch)).Erlaubt)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Ausbildung, Schulbereich, abbruch);
        }

        return await verzeichnis.BeschaeftigteSuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, 20, abbruch);
    }

    // ---------- Ausbildung ----------

    public async Task<Guid> AusbildungAsync(Guid person, Ausbildungsart art, Guid ausbildungslehrkraft, string? seminar, DateOnly von, DateOnly bis,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Ausbildung, Schulbereich, abbruch);
        if (bis <= von || person == ausbildungslehrkraft)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Bitte einen gültigen Zeitraum und eine andere Person als Ausbildungslehrkraft angeben.");
        }

        var v = vorgaenge.Neu($"Ausbildung erfasst: {art.Anzeigetext()}");
        vorgaenge.Bezug(v, "Person", person);
        var a = new Ausbildung
        {
            SchuleId = ausfuehrung.Schule, PersonId = person, Art = art, AusbildungslehrkraftId = ausbildungslehrkraft, Seminar = seminar, Von = von, Bis = bis, VorgangId = v.Id,
        };
        db.Add(a);
        await db.SaveChangesAsync(abbruch);
        return a.Id;
    }

    public async Task BesuchAsync(Guid ausbildung, DateOnly datum, int stunde, string fach, string? besuchende, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Ausbildung, Schulbereich, abbruch);
        var a = await db.Q<Ausbildung>().SingleOrDefaultAsync(x => x.Id == ausbildung && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("NICHT_GEFUNDEN", "Ausbildung nicht gefunden.");
        if (datum < a.Von || datum > a.Bis)
        {
            throw new FachlicherFehler("AUSSERHALB", $"Der Besuch liegt außerhalb der Ausbildung ({a.Von:dd.MM.yyyy}–{a.Bis:dd.MM.yyyy}).");
        }

        vorgaenge.Neu("Unterrichtsbesuch geplant");
        db.Add(new Unterrichtsbesuch { AusbildungId = ausbildung, Datum = datum, Stunde = stunde, Fach = fach.Trim(), Besuchende = besuchende });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Geplanten Unterrichtsbesuch zurückziehen (falsch eingetragen oder abgesagt), mit Begründung.</summary>
    public async Task BesuchZurueckziehenAsync(Guid besuch, string grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Ausbildung, Schulbereich, abbruch);
        var b = await (from x in db.Q<Unterrichtsbesuch>()
                       join a in db.Q<Ausbildung>() on x.AusbildungId equals a.Id
                       where x.Id == besuch && a.SchuleId == ausfuehrung.Schule && x.StorniertUm == null
                       select x).SingleOrDefaultAsync(abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Besuch gibt es nicht (mehr).");
        if (string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("GRUND_FEHLT", "Bitte kurz begründen (z. B. abgesagt, falsches Datum).");
        }

        vorgaenge.Neu("Unterrichtsbesuch zurückgezogen", Umkehrbarkeit.NurKorrigierbar, grund);
        b.StorniertUm = ausfuehrung.Jetzt;
        b.Stornogrund = grund.Trim();
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Ausbildungszeile>> AusbildungenAsync(CancellationToken abbruch = default)
    {
        var alle = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Ausbildung, Schulbereich, abbruch)).Erlaubt;
        var ich = ausfuehrung.PersonId;
        var liste = await db.Q<Ausbildung>().Where(a => a.SchuleId == ausfuehrung.Schule && a.Bis >= ausfuehrung.Heute.AddMonths(-1)
                                                       && (alle || a.PersonId == ich || a.AusbildungslehrkraftId == ich)).OrderBy(a => a.Von).ToListAsync(abbruch);
        var ids = liste.Select(a => a.Id).ToList();
        var besuche = await db.Q<Unterrichtsbesuch>().Where(b => ids.Contains(b.AusbildungId) && b.StorniertUm == null).OrderBy(b => b.Datum).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.SelectMany(a => new[] { a.PersonId, a.AusbildungslehrkraftId }), ausfuehrung.Heute, abbruch);
        return liste.Select(a => new Ausbildungszeile(a.Id, namen[a.PersonId].Anzeigename, a.Art, namen[a.AusbildungslehrkraftId].Anzeigename, a.Seminar, a.Von, a.Bis,
            besuche.Where(b => b.AusbildungId == a.Id).Select(b => (b.Datum, b.Stunde, b.Fach, b.Besuchende, b.Id)).ToList())).ToList();
    }
}
