using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Mitwirkung;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Termine;

namespace SchulPerfekt.Application.Termine;

public sealed record Teilnahmezeile(Guid PersonId, string Name, bool Stimmberechtigt, Sitzungsanwesenheit Status);

public sealed record Beschlusszeile(Guid Id, int? Punkt, string Text, int Ja, int Nein, int Enthaltungen, string? Umsetzung, DateOnly? Bis, DateOnly? UmgesetztAm)
{
    public bool Angenommen => Ja > Nein;
}

public sealed record Sitzungsansicht(Guid Id, Sitzungsart Art, string Titel, DateTimeOffset Beginn, string Ort, string Leitung, DateOnly? EingeladenAm, bool Fristgerecht,
    IReadOnlyList<(int Nummer, string Titel)> Tagesordnung, IReadOnlyList<Teilnahmezeile> Teilnehmende, string? Protokoll, IReadOnlyList<Beschlusszeile> Beschluesse,
    DateOnly? AbgeschlossenAm, bool Leiten)
{
    public bool Beschlussfaehig => Teilnehmende.Count(t => t.Stimmberechtigt && t.Status == Sitzungsanwesenheit.Anwesend) * 2 > Teilnehmende.Count(t => t.Stimmberechtigt);
}

/// <summary>
/// Konferenzen und Gremiensitzungen (UC-902, FA-902, FA-3307): anlegen mit Tagesordnung; Teilnehmende ergeben sich aus der Art (Lehrerkonferenz:
/// Lehrkräfte; Dienstbesprechung: alle Beschäftigten; Klassenpflegschaft: Eltern der Klasse und Klassenleitung; Schulpflegschaft: Vorsitzende der
/// Klassenpflegschaften) und lassen sich ergänzen. Einladung mit Frist (7 Tage ⚑ Landesprofil) als Nachricht, Anwesenheit, Beschlussfähigkeit
/// (mehr als die Hälfte der Stimmberechtigten ⚑), Protokoll, Beschlüsse mit Umsetzung als Aufgabe (Beschlussverfolgung).
/// </summary>
public sealed class SitzungDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    Familienmodell familie, StundenplanDienst plan, KommunikationDienst kommunikation, AufgabenDienst aufgaben)
{
    /// <summary>Einladungsfrist in Tagen ⚑ Landesprofil (NRW: SchulG § 63 bzw. Geschäftsordnung).</summary>
    public const int Einladungsfrist = 7;

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    private Task PlanenRecht(CancellationToken abbruch) => rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Termine, Schulbereich, abbruch);

    public async Task<Guid> AnlegenAsync(Sitzungsart art, string titel, DateTimeOffset beginn, string ort, IReadOnlyList<string> tagesordnung, Guid? lerngruppe = null,
        CancellationToken abbruch = default)
    {
        await PlanenRecht(abbruch);
        if (string.IsNullOrWhiteSpace(titel) || string.IsNullOrWhiteSpace(ort))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Titel und Ort angeben.");
        }

        if (art == Sitzungsart.Klassenpflegschaft && lerngruppe is null)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte die Klasse der Klassenpflegschaft wählen.");
        }

        var heute = ausfuehrung.Heute;
        Guid? gremium = art switch
        {
            Sitzungsart.Klassenpflegschaft => await db.Q<Gremium>().Where(g => g.SchuleId == ausfuehrung.Schule && g.Art == Gremiumart.Klassenpflegschaft && g.LerngruppeId == lerngruppe)
                .Select(g => (Guid?)g.Id).FirstOrDefaultAsync(abbruch),
            Sitzungsart.Schulpflegschaft => await db.Q<Gremium>().Where(g => g.SchuleId == ausfuehrung.Schule && g.Art == Gremiumart.Schulpflegschaft).Select(g => (Guid?)g.Id)
                .FirstOrDefaultAsync(abbruch),
            Sitzungsart.Schulkonferenz => await db.Q<Gremium>().Where(g => g.SchuleId == ausfuehrung.Schule && g.Art == Gremiumart.Schulkonferenz).Select(g => (Guid?)g.Id)
                .FirstOrDefaultAsync(abbruch),
            _ => null,
        };
        var s = new Sitzung { SchuleId = ausfuehrung.Schule, Art = art, GremiumId = gremium, Titel = titel.Trim(), Beginn = beginn, Ort = ort.Trim(), LeitungId = ausfuehrung.Person };
        db.Add(s);
        var n = 1;
        foreach (var p in tagesordnung.Where(t => !string.IsNullOrWhiteSpace(t)))
        {
            db.Add(new Tagesordnungspunkt { SitzungId = s.Id, Nummer = n++, Titel = p.Trim() });
        }

        foreach (var (person, stimme) in await StandardteilnehmendeAsync(art, lerngruppe, heute, abbruch))
        {
            db.Add(new Sitzungsteilnahme { SitzungId = s.Id, PersonId = person, Stimmberechtigt = stimme, Status = Sitzungsanwesenheit.Eingeladen });
        }

        if (!await db.Q<Sitzungsteilnahme>().AnyAsync(t => t.SitzungId == s.Id && t.PersonId == ausfuehrung.Person, abbruch)
            && !db.ChangeTracker.Entries<Sitzungsteilnahme>().Any(e => e.Entity.SitzungId == s.Id && e.Entity.PersonId == ausfuehrung.Person))
        {
            db.Add(new Sitzungsteilnahme { SitzungId = s.Id, PersonId = ausfuehrung.Person, Stimmberechtigt = art is Sitzungsart.Lehrerkonferenz or Sitzungsart.Dienstbesprechung,
                Status = Sitzungsanwesenheit.Eingeladen });
        }

        vorgaenge.Neu($"Sitzung angelegt: {s.Titel}");
        await db.SaveChangesAsync(abbruch);
        return s.Id;
    }

    private async Task<IReadOnlyList<(Guid Person, bool Stimme)>> StandardteilnehmendeAsync(Sitzungsart art, Guid? lerngruppe, DateOnly heute, CancellationToken abbruch)
    {
        switch (art)
        {
            case Sitzungsart.Lehrerkonferenz:
                return (await db.Gueltig<Beschaeftigung>(heute).Where(b => b.SchuleId == ausfuehrung.Schule && b.Art == Beschaeftigungsart.Lehrkraft).Select(b => b.PersonId)
                    .Distinct().ToListAsync(abbruch)).Select(p => (p, true)).ToList();
            case Sitzungsart.Dienstbesprechung:
                return (await db.Gueltig<Beschaeftigung>(heute).Where(b => b.SchuleId == ausfuehrung.Schule).Select(b => b.PersonId).Distinct().ToListAsync(abbruch))
                    .Select(p => (p, true)).ToList();
            case Sitzungsart.Klassenpflegschaft when lerngruppe is { } g:
                var eltern = new HashSet<Guid>();
                foreach (var kind in await plan.MitgliederAsync(g, heute, abbruch))
                {
                    foreach (var b in await familie.BefugteAsync(kind, Befugnis.Zustellung, heute, abbruch))
                    {
                        if (b.PersonId is { } p)
                        {
                            eltern.Add(p);
                        }
                    }
                }

                var leitung = await db.Gueltig<Domain.Stundenplan.Klassenleitung>(heute).Where(k => k.KlasseId == g).Select(k => k.PersonId).ToListAsync(abbruch);
                return eltern.Select(p => (p, true)).Concat(leitung.Where(l => !eltern.Contains(l)).Select(l => (l, false))).ToList();
            case Sitzungsart.Schulpflegschaft:
                var vorsitz = await (from a in db.Gueltig<Amtsinhabe>(heute).Where(a => a.Amt == Amt.Vorsitz)
                                     join gr in db.Q<Gremium>().Where(x => x.SchuleId == ausfuehrung.Schule && x.Art == Gremiumart.Klassenpflegschaft) on a.GremiumId equals gr.Id
                                     select a.PersonId).Distinct().ToListAsync(abbruch);
                return vorsitz.Select(p => (p, true)).ToList();
            default:
                return [];
        }
    }

    private async Task<Sitzung> LadenAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Sitzung>().SingleOrDefaultAsync(s => s.Id == id && s.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Diese Sitzung gibt es nicht.");

    private async Task<Sitzung> LeitenAsync(Guid id, CancellationToken abbruch)
    {
        var s = await LadenAsync(id, abbruch);
        if (s.LeitungId != ausfuehrung.Person && !(await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Termine, Schulbereich, abbruch)).Erlaubt)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Das darf die Sitzungsleitung bzw. die Terminplanung.");
        }

        if (s.AbgeschlossenAm is not null)
        {
            throw new FachlicherFehler("ABGESCHLOSSEN", "Das Protokoll ist abgeschlossen.");
        }

        return s;
    }

    public async Task TeilnehmendeHinzufuegenAsync(Guid sitzung, Guid person, bool stimmberechtigt, CancellationToken abbruch = default)
    {
        var s = await LeitenAsync(sitzung, abbruch);
        if (await db.Q<Sitzungsteilnahme>().AnyAsync(t => t.SitzungId == s.Id && t.PersonId == person, abbruch))
        {
            throw new FachlicherFehler("DOPPELT", "Diese Person ist schon eingeladen.");
        }

        db.Add(new Sitzungsteilnahme { SitzungId = s.Id, PersonId = person, Stimmberechtigt = stimmberechtigt, Status = Sitzungsanwesenheit.Eingeladen });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Einladung senden (Nachricht an Teilnehmende); gibt einen Hinweis, wenn die Frist unterschritten ist (nicht verboten: Eilsitzung).</summary>
    public async Task<string?> EinladenAsync(Guid sitzung, CancellationToken abbruch = default)
    {
        var s = await LeitenAsync(sitzung, abbruch);
        var tage = DateOnly.FromDateTime(Schulzeit.Lokal(s.Beginn)).DayNumber - ausfuehrung.Heute.DayNumber;
        var punkte = await db.Q<Tagesordnungspunkt>().Where(p => p.SitzungId == s.Id).OrderBy(p => p.Nummer).Select(p => $"{p.Nummer}. {p.Titel}").ToListAsync(abbruch);
        var lokal = Schulzeit.Lokal(s.Beginn);
        var text = $"Einladung zur {s.Art.Anzeigetext()} am {lokal:dddd, dd.MM.yyyy} um {lokal:HH:mm} Uhr, {s.Ort}.\n\nTagesordnung:\n{string.Join("\n", punkte)}";
        if (s.Art is Sitzungsart.Lehrerkonferenz or Sitzungsart.Dienstbesprechung)
        {
            var n = await kommunikation.EntwurfAsync(s.Titel, text, [new Nachrichtenziel { Art = Zielart.Kollegium }], Wichtigkeit.Wichtig, Bestaetigungsregel.Keine,
                Bestaetigungsart.Gelesen, null, null, abbruch: abbruch);
            await kommunikation.VersendenAsync(n, abbruch);
        }
        else if (s.Art == Sitzungsart.Klassenpflegschaft && s.GremiumId is { } g
                 && await db.Q<Gremium>().Where(x => x.Id == g).Select(x => x.LerngruppeId).FirstOrDefaultAsync(abbruch) is { } klasse)
        {
            var n = await kommunikation.EntwurfAsync(s.Titel, text, [new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = klasse }], Wichtigkeit.Wichtig,
                Bestaetigungsregel.Keine, Bestaetigungsart.Gelesen, null, null, abbruch: abbruch);
            await kommunikation.VersendenAsync(n, abbruch);
        }

        s.EingeladenAm = ausfuehrung.Heute;
        vorgaenge.Neu($"Zur Sitzung eingeladen: {s.Titel}");
        await db.SaveChangesAsync(abbruch);
        return tage < Einladungsfrist ? $"Hinweis: Die Einladungsfrist von {Einladungsfrist} Tagen ist unterschritten (noch {Math.Max(tage, 0)} Tage)." : null;
    }

    public async Task AnwesenheitAsync(Guid sitzung, Guid person, Sitzungsanwesenheit status, CancellationToken abbruch = default)
    {
        var s = await LeitenAsync(sitzung, abbruch);
        var t = await db.Q<Sitzungsteilnahme>().SingleOrDefaultAsync(x => x.SitzungId == s.Id && x.PersonId == person, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Person ist nicht eingeladen.");
        t.Status = status;
        await db.SaveChangesAsync(abbruch);
    }

    public async Task ProtokollAsync(Guid sitzung, string protokoll, CancellationToken abbruch = default)
    {
        var s = await LeitenAsync(sitzung, abbruch);
        s.Protokoll = string.IsNullOrWhiteSpace(protokoll) ? null : protokoll.Trim();
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Beschluss festhalten; mit Umsetzung entsteht eine Aufgabe für die Person bis zur Frist.</summary>
    public async Task<Guid> BeschlussAsync(Guid sitzung, int? punkt, string text, int ja, int nein, int enthaltungen, Guid? umsetzung, DateOnly? bis,
        CancellationToken abbruch = default)
    {
        var s = await LeitenAsync(sitzung, abbruch);
        if (string.IsNullOrWhiteSpace(text) || ja < 0 || nein < 0 || enthaltungen < 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte den Beschlusstext und das Abstimmungsergebnis angeben.");
        }

        var stimmberechtigt = await db.Q<Sitzungsteilnahme>().CountAsync(t => t.SitzungId == s.Id && t.Stimmberechtigt && t.Status == Sitzungsanwesenheit.Anwesend, abbruch);
        if (stimmberechtigt > 0 && ja + nein + enthaltungen > stimmberechtigt)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", $"Mehr Stimmen ({ja + nein + enthaltungen}) als anwesende Stimmberechtigte ({stimmberechtigt}).");
        }

        var top = punkt is { } p ? await db.Q<Tagesordnungspunkt>().Where(t => t.SitzungId == s.Id && t.Nummer == p).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(abbruch) : null;
        var b = new Beschluss { SitzungId = s.Id, TagesordnungspunktId = top, Text = text.Trim(), Ja = ja, Nein = nein, Enthaltungen = enthaltungen,
            UmsetzungDurchId = ja > nein ? umsetzung : null, UmsetzungBis = ja > nein && umsetzung is not null ? bis : null };
        db.Add(b);
        var v = vorgaenge.Neu($"Beschluss: {b.Text}");
        if (b.UmsetzungDurchId is { } person)
        {
            await aufgaben.AnlegenAsync(v, "Beschluss", $"Beschluss:{b.Id:N}", "Beschluss", b.Id, Rolle.Beschaeftigt, null, $"Beschluss umsetzen: {b.Text}",
                Schulzeit.AlsUtc(b.UmsetzungBis ?? ausfuehrung.Heute.AddDays(30), new TimeOnly(12, 0)), "sitzungen", korbPersonId: person, abbruch: abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return b.Id;
    }

    /// <summary>Beschluss entfernen, solange das Protokoll nicht abgeschlossen ist (Fehleingabe); eine Umsetzungsaufgabe entfällt.</summary>
    public async Task BeschlussEntfernenAsync(Guid beschluss, CancellationToken abbruch = default)
    {
        var b = await db.Q<Beschluss>().SingleOrDefaultAsync(x => x.Id == beschluss, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Beschluss gibt es nicht.");
        await LeitenAsync(b.SitzungId, abbruch);
        var v = vorgaenge.Neu("Beschluss entfernt (vor Abschluss des Protokolls)", Umkehrbarkeit.NurKorrigierbar);
        await aufgaben.AutomatischSchliessenAsync(v, "Beschluss", b.Id, abbruch);
        db.Remove(b);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task UmgesetztAsync(Guid beschluss, CancellationToken abbruch = default)
    {
        var b = await db.Q<Beschluss>().SingleOrDefaultAsync(x => x.Id == beschluss, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Beschluss gibt es nicht.");
        var s = await LadenAsync(b.SitzungId, abbruch);
        if (b.UmsetzungDurchId != ausfuehrung.Person && s.LeitungId != ausfuehrung.Person
            && !(await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Termine, Schulbereich, abbruch)).Erlaubt)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Als umgesetzt markieren darf die zuständige Person oder die Sitzungsleitung.");
        }

        b.UmgesetztAm ??= ausfuehrung.Heute;
        var v = vorgaenge.Neu($"Beschluss umgesetzt: {b.Text}");
        await aufgaben.AutomatischSchliessenAsync(v, "Beschluss", b.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task AbschliessenAsync(Guid sitzung, CancellationToken abbruch = default)
    {
        var s = await LeitenAsync(sitzung, abbruch);
        if (string.IsNullOrWhiteSpace(s.Protokoll))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Ohne Protokoll lässt sich die Sitzung nicht abschließen.");
        }

        s.AbgeschlossenAm = ausfuehrung.Heute;
        vorgaenge.Neu($"Protokoll abgeschlossen: {s.Titel}");
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Sitzungen, an denen die Person teilnimmt oder die sie planen darf.</summary>
    public async Task<IReadOnlyList<Sitzungsansicht>> ListeAsync(CancellationToken abbruch = default)
    {
        var ich = ausfuehrung.Person;
        var planen = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Termine, Schulbereich, abbruch)).Erlaubt;
        var meine = db.Q<Sitzungsteilnahme>().Where(t => t.PersonId == ich).Select(t => t.SitzungId);
        var sitzungen = await db.Q<Sitzung>().Where(s => s.SchuleId == ausfuehrung.Schule && (planen || s.LeitungId == ich || meine.Contains(s.Id)))
            .OrderByDescending(s => s.Beginn).Take(40).ToListAsync(abbruch);
        var ids = sitzungen.Select(s => s.Id).ToList();
        var punkte = (await db.Q<Tagesordnungspunkt>().Where(p => ids.Contains(p.SitzungId)).ToListAsync(abbruch)).ToLookup(p => p.SitzungId);
        var teilnahmen = (await db.Q<Sitzungsteilnahme>().Where(t => ids.Contains(t.SitzungId)).ToListAsync(abbruch)).ToLookup(t => t.SitzungId);
        var beschluesse = (await db.Q<Beschluss>().Where(b => ids.Contains(b.SitzungId)).ToListAsync(abbruch)).ToLookup(b => b.SitzungId);
        var personen = teilnahmen.SelectMany(g => g).Select(t => t.PersonId).Concat(sitzungen.Select(s => s.LeitungId))
            .Concat(beschluesse.SelectMany(g => g).Where(b => b.UmsetzungDurchId is not null).Select(b => b.UmsetzungDurchId!.Value)).Distinct();
        var namen = await verzeichnis.KurzAsync(personen, ausfuehrung.Heute, abbruch);
        string Name(Guid id) => namen.TryGetValue(id, out var p) ? p.Anzeigename : "?";
        return sitzungen.Select(s =>
        {
            var nummern = punkte[s.Id].ToDictionary(p => p.Id, p => p.Nummer);
            var frist = s.EingeladenAm is { } e && DateOnly.FromDateTime(Schulzeit.Lokal(s.Beginn)).DayNumber - e.DayNumber >= Einladungsfrist;
            return new Sitzungsansicht(s.Id, s.Art, s.Titel, s.Beginn, s.Ort, Name(s.LeitungId), s.EingeladenAm, frist,
                punkte[s.Id].OrderBy(p => p.Nummer).Select(p => (p.Nummer, p.Titel)).ToList(),
                teilnahmen[s.Id].Select(t => new Teilnahmezeile(t.PersonId, Name(t.PersonId), t.Stimmberechtigt, t.Status)).OrderBy(t => t.Name, StringComparer.CurrentCulture).ToList(),
                s.Protokoll,
                beschluesse[s.Id].Select(b => new Beschlusszeile(b.Id, b.TagesordnungspunktId is { } tp ? nummern.GetValueOrDefault(tp) : null, b.Text, b.Ja, b.Nein, b.Enthaltungen,
                    b.UmsetzungDurchId is { } u ? Name(u) : null, b.UmsetzungBis, b.UmgesetztAm)).ToList(),
                s.AbgeschlossenAm, planen || s.LeitungId == ich);
        }).ToList();
    }
}
