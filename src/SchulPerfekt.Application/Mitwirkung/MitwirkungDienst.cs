using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Mitwirkung;
using SchulPerfekt.Domain.Personen;
using CorePerfect.Abstimmungen;

namespace SchulPerfekt.Application.Mitwirkung;

public sealed record Wahlberechtigte(Guid PersonId, string Name, IReadOnlyList<string> Kinder);

public sealed record Stimmen(Guid PersonId, int Anzahl, bool NimmtAn);

public sealed record Amtszeile(Amt Amt, string Name, DateOnly Seit, string? Protokoll, bool Akklamation = false);

/// <summary>Erfasste Wahl, deren Ergebnis noch nicht als Amt übernommen ist.</summary>
public sealed record OffeneWahl(Guid Id, Amt Amt, DateOnly Datum, string Gewaehlt, int Stimmen, string? Protokoll);

/// <summary>Zeile der Jahresübersicht (FA-3308): Klasse, Amt, wer es innehat, bis wann gewählt sein soll.</summary>
public sealed record Wahlfaelligkeit(Guid KlasseId, string Klasse, Amt Amt, string? Inhaber, DateOnly WaehlenBis)
{
    public bool Ueberfaellig(DateOnly heute) => Inhaber is null && heute > WaehlenBis;
}

/// <summary>
/// Gremien und Wahlen (Modul 33, Fahrplan I9): Klassenpflegschaft je Klasse und Schuljahr, Wahlberechtigung aus dem Familienmodell abgeleitet
/// (Sorgeberechtigte der Kinder der Klasse, je Kind eine Stimme ⚑ prüfen), Präsenzwahl mit Erfassung, einfache Mehrheit, bei Gleichstand
/// Stichwahl (⚑ Wahlordnung prüfen). Wer die Wahl annimmt, hat das Amt bis Schuljahresende; daraus folgt die Rolle „Gremienamt“ (FA-3305).
/// </summary>
public sealed class MitwirkungDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, Familienmodell familie, Dokumentdienst dokumente)
{
    public async Task<Gremium> KlassenpflegschaftAsync(Guid klasse, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Mitwirkung, new Gegenstandsbereich(ausfuehrung.Schule, [klasse]), abbruch);
        var sj = await plan.SchuljahrAsync(ausfuehrung.Schule, ausfuehrung.Heute, abbruch) ?? throw new FachlicherFehler("KEIN_SCHULJAHR", "Kein Schuljahr angelegt.");
        var g = await db.Q<Gremium>().FirstOrDefaultAsync(x => x.SchuljahrId == sj.Id && x.Art == Gremiumart.Klassenpflegschaft && x.LerngruppeId == klasse, abbruch);
        if (g is null)
        {
            g = new Gremium { SchuleId = ausfuehrung.Schule, SchuljahrId = sj.Id, Art = Gremiumart.Klassenpflegschaft, LerngruppeId = klasse };
            db.Add(g);
            await db.SaveChangesAsync(abbruch);
        }

        return g;
    }

    /// <summary>Wahlberechtigte und wählbare Eltern der Klasse, abgeleitet – nicht gepflegt (FA-3302).</summary>
    public async Task<IReadOnlyList<Wahlberechtigte>> BerechtigteAsync(Guid klasse, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Mitwirkung, new Gegenstandsbereich(ausfuehrung.Schule, [klasse]), abbruch);
        var kinder = await plan.MitgliederAsync(klasse, ausfuehrung.Heute, abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, ausfuehrung.Heute, abbruch);
        var eltern = new Dictionary<Guid, List<string>>();
        foreach (var k in kinder)
        {
            foreach (var b in (await familie.BefugteAsync(k, Befugnis.Auskunft, ausfuehrung.Heute, abbruch)).Where(b => b.PersonId is { } p && p != k))
            {
                (eltern.TryGetValue(b.PersonId!.Value, out var l) ? l : eltern[b.PersonId!.Value] = []).Add(namen[k].Vorname);
            }
        }

        var en = await verzeichnis.KurzAsync(eltern.Keys, ausfuehrung.Heute, abbruch);
        return eltern.Select(e => new Wahlberechtigte(e.Key, en[e.Key].Anzeigename, e.Value)).OrderBy(e => e.Name, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Präsenzwahl erfassen (FA-3303): Stimmen je Kandidatur, Enthaltungen; Gewählt ist, wer die meisten Stimmen hat und annimmt.</summary>
    public async Task<NaechsteSchritte> WahlErfassenAsync(Guid klasse, Amt amt, DateOnly datum, int anwesend, int enthaltungen, IReadOnlyList<Stimmen> stimmen,
        CancellationToken abbruch = default, bool uebernehmen = true)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Mitwirkung, new Gegenstandsbereich(ausfuehrung.Schule, [klasse]), abbruch);
        var g = await KlassenpflegschaftAsync(klasse, abbruch);
        var berechtigte = await BerechtigteAsync(klasse, abbruch);
        if (stimmen.Count == 0 || stimmen.Any(s => s.Anzahl < 0) || enthaltungen < 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte mindestens eine Kandidatur mit Stimmen erfassen.");
        }

        if (stimmen.FirstOrDefault(s => berechtigte.All(b => b.PersonId != s.PersonId)) is { } fremd)
        {
            throw new FachlicherFehler("NICHT_WAEHLBAR", "Wählbar sind die Sorgeberechtigten der Kinder dieser Klasse ⚑ Wahlordnung prüfen.");
        }

        var stimmrechte = (await plan.MitgliederAsync(klasse, datum, abbruch)).Count; // je Kind eine Stimme ⚑
        if (anwesend > stimmrechte || stimmen.Sum(s => s.Anzahl) + enthaltungen > anwesend)
        {
            throw new FachlicherFehler("STIMMEN_UNSTIMMIG", $"Mehr Stimmen als anwesende Stimmberechtigte (höchstens {Math.Min(anwesend, stimmrechte)}, je Kind eine Stimme ⚑).");
        }

        // Es entscheidet die höchste Stimmenzahl ⚑ Wahlordnung prüfen
        var ausgang = Wahlauswertung.Auswerten(stimmen.Select(s => new Personenstimmen(s.PersonId, s.Anzahl)).ToList(), relativ: true);
        if (ausgang.Gewaehlt.Count == 0)
        {
            throw ausgang.Strittig.Count > 1
                ? new FachlicherFehler("STICHWAHL", $"Gleichstand mit je {stimmen.Max(s => s.Anzahl)} Stimmen – bitte eine Stichwahl durchführen und deren Ergebnis erfassen.")
                : new FachlicherFehler("NICHT_GEWAEHLT", "Ohne eine einzige Stimme ist niemand gewählt – bitte neu wählen.");
        }

        var gewaehlt = stimmen.First(s => s.PersonId == ausgang.Gewaehlt[0]);
        if (!gewaehlt.NimmtAn)
        {
            throw new FachlicherFehler("NICHT_ANGENOMMEN", "Die gewählte Person hat die Wahl nicht angenommen – bitte neu wählen (ohne sie).");
        }

        var v = vorgaenge.Neu($"Wahl {amt.Anzeigetext()} der Klassenpflegschaft");
        vorgaenge.Bezug(v, "Gremium", g.Id);
        var wahl = new Wahl { GremiumId = g.Id, Amt = amt, Datum = datum, Stimmberechtigte = anwesend, Enthaltungen = enthaltungen, VorgangId = v.Id,
            UebernommenAm = uebernehmen ? datum : null };
        db.Add(wahl);
        foreach (var s in stimmen)
        {
            db.Add(new Kandidatur { WahlId = wahl.Id, PersonId = s.PersonId, Stimmen = s.Anzahl, NimmtAn = s.NimmtAn });
        }

        var sj = await db.Q<Domain.Stundenplan.Schuljahr>().SingleAsync(x => x.Id == g.SchuljahrId, abbruch);
        if (uebernehmen)
        {
            await AmtSetzenAsync(g, amt, gewaehlt.PersonId, wahl.Id, datum, sj, v, abbruch);
        }

        var namen = await verzeichnis.KurzAsync(stimmen.Select(s => s.PersonId), datum, abbruch);
        var klassenname = await db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(datum).Where(a => a.LerngruppeId == klasse).Select(a => a.Name).FirstAsync(abbruch);
        var text = $"""
            Wahl: {amt.Anzeigetext()} der Klassenpflegschaft {klassenname}, Schuljahr {sj.Name}, am {datum:dd.MM.yyyy}.
            Anwesende Stimmberechtigte: {anwesend} (je Kind eine Stimme ⚑), Enthaltungen: {enthaltungen}.
            {string.Join("\n", stimmen.OrderByDescending(s => s.Anzahl).Select(s => $"{namen[s.PersonId].Anzeigename}: {s.Anzahl} Stimmen"))}

            Gewählt: {namen[gewaehlt.PersonId].Anzeigename}; die Wahl wurde angenommen. Amtszeit bis {sj.Ende:dd.MM.yyyy}.
            """;
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Elternbrief, "Wahl", wahl.Id, datum, $"Wahlprotokoll {amt.Anzeigetext()} {klassenname}", text, abbruch: abbruch);
        wahl.ProtokollId = d.Id;
        await db.SaveChangesAsync(abbruch);
        return uebernehmen
            ? NaechsteSchritte.Mit($"{namen[gewaehlt.PersonId].Anzeigename} ist gewählt und kann ab sofort an die Eltern der Klasse schreiben (ohne Adressen zu sehen).",
                new Folgeschritt("Wahlprotokoll ansehen", $"pruefen/{d.Pruefcode}", true))
            : NaechsteSchritte.Mit($"Ergebnis erfasst: {namen[gewaehlt.PersonId].Anzeigename} vorn. Mit „Ergebnis übernehmen“ wird das Amt vergeben.",
                new Folgeschritt("Wahlprotokoll ansehen", $"pruefen/{d.Pruefcode}", true));
    }

    private async Task AmtSetzenAsync(Gremium g, Amt amt, Guid person, Guid wahlId, DateOnly ab, Domain.Stundenplan.Schuljahr sj, Vorgang v, CancellationToken abbruch)
    {
        var alt = await db.Q<Amtsinhabe>().Where(a => a.GremiumId == g.Id && a.Amt == amt).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alt, new Amtsinhabe { GremiumId = g.Id, Amt = amt, PersonId = person, WahlId = wahlId }, ab, sj.Ende.AddDays(1), v,
            alt.Count == 0 ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
    }

    /// <summary>Erfasste, noch nicht übernommene Wahlen der Klasse (Ergebnis per Klick übernehmen).</summary>
    public async Task<IReadOnlyList<OffeneWahl>> OffeneWahlenAsync(Guid klasse, CancellationToken abbruch = default)
    {
        var g = await KlassenpflegschaftAsync(klasse, abbruch);
        var wahlen = await db.Q<Wahl>().Where(w => w.GremiumId == g.Id && w.UebernommenAm == null).OrderByDescending(w => w.Datum).ToListAsync(abbruch);
        var ids = wahlen.Select(w => w.Id).ToList();
        var kandidaturen = (await db.Q<Kandidatur>().Where(k => ids.Contains(k.WahlId)).ToListAsync(abbruch)).ToLookup(k => k.WahlId);
        var namen = await verzeichnis.KurzAsync(kandidaturen.SelectMany(k => k).Select(k => k.PersonId).Distinct(), ausfuehrung.Heute, abbruch);
        var dokIds = wahlen.Where(w => w.ProtokollId is not null).Select(w => w.ProtokollId!.Value).ToList();
        var codes = await db.Q<Dokument>().Where(d => dokIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Pruefcode, abbruch);
        return wahlen.Select(w =>
        {
            var sieger = kandidaturen[w.Id].OrderByDescending(k => k.Stimmen).First();
            return new OffeneWahl(w.Id, w.Amt, w.Datum, namen.GetValueOrDefault(sieger.PersonId)?.Anzeigename ?? "?", sieger.Stimmen,
                w.ProtokollId is { } p ? codes.GetValueOrDefault(p) : null);
        }).ToList();
    }

    /// <summary>Wahlergebnis per Klick als Amt übernehmen (Klaus, 24.11.2026).</summary>
    public async Task<NaechsteSchritte> ErgebnisUebernehmenAsync(Guid wahlId, CancellationToken abbruch = default)
    {
        var w = await db.Q<Wahl>().SingleOrDefaultAsync(x => x.Id == wahlId, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Wahl gibt es nicht.");
        var g = await db.Q<Gremium>().SingleAsync(x => x.Id == w.GremiumId && x.SchuleId == ausfuehrung.Schule, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Mitwirkung, new Gegenstandsbereich(ausfuehrung.Schule, g.LerngruppeId is { } l ? [l] : null), abbruch);
        if (w.UebernommenAm is not null)
        {
            throw new FachlicherFehler("SCHON_UEBERNOMMEN", "Dieses Ergebnis ist schon übernommen.");
        }

        var sieger = await db.Q<Kandidatur>().Where(k => k.WahlId == w.Id).OrderByDescending(k => k.Stimmen).FirstAsync(abbruch);
        var sj = await db.Q<Domain.Stundenplan.Schuljahr>().SingleAsync(x => x.Id == g.SchuljahrId, abbruch);
        var v = vorgaenge.Neu($"Wahlergebnis übernommen: {w.Amt.Anzeigetext()}");
        vorgaenge.Bezug(v, "Gremium", g.Id);
        w.UebernommenAm = ausfuehrung.Heute;
        await AmtSetzenAsync(g, w.Amt, sieger.PersonId, w.Id, ausfuehrung.Heute, sj, v, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"{await verzeichnis.NameAsync(sieger.PersonId, ausfuehrung.Heute, abbruch)} hat jetzt das Amt {w.Amt.Anzeigetext()}.");
    }

    /// <summary>
    /// Amt direkt zuweisen, z. B. nach Akklamation (Klaus, 24.11.2026: eine Wahl im System ist nicht Pflicht). Wird als Wahl „per Akklamation“ mit
    /// kurzem versiegeltem Protokoll festgehalten, damit nachvollziehbar bleibt, wer das Amt seit wann hat.
    /// </summary>
    public async Task<NaechsteSchritte> DirektZuweisenAsync(Guid klasse, Amt amt, Guid person, DateOnly datum, string? bemerkung, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Mitwirkung, new Gegenstandsbereich(ausfuehrung.Schule, [klasse]), abbruch);
        var g = await KlassenpflegschaftAsync(klasse, abbruch);
        if ((await BerechtigteAsync(klasse, abbruch)).All(b => b.PersonId != person))
        {
            throw new FachlicherFehler("NICHT_WAEHLBAR", "Das Amt können Sorgeberechtigte der Kinder dieser Klasse übernehmen ⚑ Wahlordnung prüfen.");
        }

        var sj = await db.Q<Domain.Stundenplan.Schuljahr>().SingleAsync(x => x.Id == g.SchuljahrId, abbruch);
        var v = vorgaenge.Neu($"{amt.Anzeigetext()} der Klassenpflegschaft per Akklamation", Umkehrbarkeit.NurKorrigierbar, bemerkung);
        vorgaenge.Bezug(v, "Gremium", g.Id);
        var wahl = new Wahl { GremiumId = g.Id, Amt = amt, Datum = datum, VorgangId = v.Id, Akklamation = true, UebernommenAm = datum };
        db.Add(wahl);
        db.Add(new Kandidatur { WahlId = wahl.Id, PersonId = person, Stimmen = 0, NimmtAn = true });
        var name = await verzeichnis.NameAsync(person, datum, abbruch);
        var klassenname = await db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(datum).Where(a => a.LerngruppeId == klasse).Select(a => a.Name).FirstAsync(abbruch);
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Elternbrief, "Wahl", wahl.Id, datum, $"Protokoll {amt.Anzeigetext()} {klassenname}",
            $"{amt.Anzeigetext()} der Klassenpflegschaft {klassenname}, Schuljahr {sj.Name}: {name}, bestimmt am {datum:dd.MM.yyyy} per Akklamation (ohne Stimmenzählung)."
            + (string.IsNullOrWhiteSpace(bemerkung) ? "" : $"\nBemerkung: {bemerkung.Trim()}") + $"\nAmtszeit bis {sj.Ende:dd.MM.yyyy}.", abbruch: abbruch);
        wahl.ProtokollId = d.Id;
        await AmtSetzenAsync(g, amt, person, wahl.Id, datum, sj, v, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"{name} hat jetzt das Amt {amt.Anzeigetext()} (per Akklamation).", new Folgeschritt("Protokoll ansehen", $"pruefen/{d.Pruefcode}", true));
    }

    /// <summary>Frist für die Wahlen der Klassenpflegschaft nach Schuljahresbeginn ⚑ Landesprofil (NRW: in den ersten Wochen).</summary>
    public const int WahlfristTage = 42;

    /// <summary>
    /// Jahresübersicht der fälligen Wahlen (FA-3308): je Klasse Vorsitz und Stellvertretung der Klassenpflegschaft des laufenden Schuljahres,
    /// mit Inhaber oder offen; „überfällig“ nach der Wahlfrist. Für Schulleitung und Sekretariat (Mitwirkung schulweit lesen).
    /// </summary>
    public async Task<IReadOnlyList<Wahlfaelligkeit>> JahresuebersichtAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Mitwirkung, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var heute = ausfuehrung.Heute;
        var sj = await plan.SchuljahrAsync(ausfuehrung.Schule, heute, abbruch) ?? throw new FachlicherFehler("KEIN_SCHULJAHR", "Kein Schuljahr angelegt.");
        var klassen = await (from a in db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(heute)
                             join l in db.Q<Domain.Stundenplan.Lerngruppe>() on a.LerngruppeId equals l.Id
                             where l.SchuleId == ausfuehrung.Schule && l.Art == Domain.Stundenplan.Lerngruppenart.Klasse
                             select new { a.LerngruppeId, a.Name }).ToListAsync(abbruch);
        var gremien = await db.Q<Gremium>().Where(g => g.SchuljahrId == sj.Id && g.Art == Gremiumart.Klassenpflegschaft && g.LerngruppeId != null)
            .ToDictionaryAsync(g => g.LerngruppeId!.Value, g => g.Id, abbruch);
        var ids = gremien.Values.ToList();
        var aemter = await db.Gueltig<Amtsinhabe>(heute).Where(a => ids.Contains(a.GremiumId)).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(aemter.Select(a => a.PersonId).Distinct(), heute, abbruch);
        var frist = sj.Beginn.AddDays(WahlfristTage);
        return klassen.OrderBy(k => k.Name, StringComparer.Ordinal).SelectMany(k => new[] { Amt.Vorsitz, Amt.Stellvertretung }.Select(amt =>
        {
            var inhaber = gremien.TryGetValue(k.LerngruppeId, out var g) ? aemter.FirstOrDefault(a => a.GremiumId == g && a.Amt == amt) : null;
            return new Wahlfaelligkeit(k.LerngruppeId, k.Name, amt, inhaber is null ? null : namen.GetValueOrDefault(inhaber.PersonId)?.Anzeigename, frist);
        })).ToList();
    }

    public async Task<IReadOnlyList<Amtszeile>> AemterAsync(Guid klasse, CancellationToken abbruch = default)
    {
        var g = await KlassenpflegschaftAsync(klasse, abbruch);
        var aemter = await db.Gueltig<Amtsinhabe>(ausfuehrung.Heute).Where(a => a.GremiumId == g.Id).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(aemter.Select(a => a.PersonId), ausfuehrung.Heute, abbruch);
        var wahlen = aemter.Select(a => a.WahlId).ToList();
        var protokolle = await (from w in db.Q<Wahl>().Where(w => wahlen.Contains(w.Id))
                                join d in db.Q<Dokument>() on w.ProtokollId equals d.Id
                                select new { w.Id, d.Pruefcode }).ToDictionaryAsync(x => x.Id, x => x.Pruefcode, abbruch);
        var akklamation = await db.Q<Wahl>().Where(w => wahlen.Contains(w.Id) && w.Akklamation).Select(w => w.Id).ToListAsync(abbruch);
        return aemter.OrderBy(a => a.Amt).Select(a => new Amtszeile(a.Amt, namen[a.PersonId].Anzeigename, a.GueltigVon, protokolle.GetValueOrDefault(a.WahlId),
            akklamation.Contains(a.WahlId))).ToList();
    }
}
