using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Application.Foerderung;

public sealed record Foerderbedarfansicht(Foerderschwerpunkt Schwerpunkt, Verfahrensstand Stand, Foerderort? Foerderort, DateOnly? BescheidVom, DateOnly? UeberpruefenBis,
    DateOnly Seit)
{
    public bool UeberpruefungFaellig(DateOnly heute) => Stand == Verfahrensstand.Festgestellt && UeberpruefenBis is { } u && u <= heute.AddDays(30);
}

public sealed record Begleitungsansicht(Guid Id, Guid KindId, string Kind, string? Klasse, Guid BegleitpersonId, string Begleitperson, string Traeger, decimal Wochenstunden,
    DateOnly Von, DateOnly? Bis);

/// <summary>Was die Schulbegleitung für ihr Kind heute braucht: Stunden des Tages (mit Vertretung) und Nachteilsausgleiche.</summary>
public sealed record Begleitungstag(Begleitungsansicht Begleitung, IReadOnlyList<Planstunde> Stunden, IReadOnlyList<Nachteilsausgleichansicht> Nachteilsausgleiche);

/// <summary>
/// Sonderpädagogischer Unterstützungsbedarf (FA-702) und Schulbegleitungen (FA-705). Bedarfe sind versioniert je Kind und Förderschwerpunkt
/// (Verfahren, Bescheid, Förderort, jährliche Überprüfung ⚑ Landesprofil). Schulbegleitungen legt das Sekretariat an; die Begleitperson erhält
/// daraus die Rolle „Schulbegleitung“ nur für das begleitete Kind und nur für die Laufzeit.
/// </summary>
public sealed class SonderpaedagogikDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    StundenplanDienst plan, FoerderDienst foerderung)
{
    private async Task<Gegenstandsbereich> BereichAsync(Guid kind, CancellationToken abbruch)
    {
        var klasse = (await verzeichnis.KlassenAsync([kind], ausfuehrung.Heute, abbruch)).GetValueOrDefault(kind).Id;
        return new Gegenstandsbereich(ausfuehrung.Schule, klasse == Guid.Empty ? null : [klasse], kind);
    }

    /// <summary>Stand des Verfahrens bzw. Bedarfs ab einem Tag setzen; „festgestellt“ verlangt Förderort und Bescheiddatum.</summary>
    public async Task BedarfAsync(Guid kind, Foerderschwerpunkt schwerpunkt, Verfahrensstand stand, Foerderort? ort, DateOnly? bescheidVom, DateOnly? ueberpruefenBis,
        DateOnly ab, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Foerderung, await BereichAsync(kind, abbruch), abbruch);
        if (stand == Verfahrensstand.Festgestellt && (ort is null || bescheidVom is null))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Ein festgestellter Bedarf braucht Förderort und Datum des Bescheids.");
        }

        var v = vorgaenge.Neu($"Sonderpädagogischer Bedarf: {schwerpunkt.Anzeigetext()} – {stand.Anzeigetext()}");
        vorgaenge.Bezug(v, "Person", kind);
        var bisher = await db.Q<Foerderbedarf>().Where(b => b.PersonId == kind && b.Schwerpunkt == schwerpunkt && b.ErsetztDurchId == null).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(bisher, new Foerderbedarf
        {
            PersonId = kind, Schwerpunkt = schwerpunkt, Stand = stand, Foerderort = ort, BescheidVom = bescheidVom,
            UeberpruefenBis = ueberpruefenBis ?? (stand == Verfahrensstand.Festgestellt ? ab.AddYears(1) : null),
        }, ab, null, v, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Foerderbedarfansicht>> BedarfeAsync(Guid kind, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Foerderung, await BereichAsync(kind, abbruch), abbruch);
        return (await db.Gueltig<Foerderbedarf>(ausfuehrung.Heute).Where(b => b.PersonId == kind).OrderBy(b => b.Schwerpunkt).ToListAsync(abbruch))
            .Select(b => new Foerderbedarfansicht(b.Schwerpunkt, b.Stand, b.Foerderort, b.BescheidVom, b.UeberpruefenBis, b.GueltigVon)).ToList();
    }

    /// <summary>Kinder mit festgestelltem Bedarf, deren Überprüfung in 30 Tagen fällig ist (für Schulleitung und Förderteam).</summary>
    public async Task<IReadOnlyList<(Guid Kind, string Name, Foerderschwerpunkt Schwerpunkt, DateOnly Bis)>> UeberpruefungenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Foerderung, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var heute = ausfuehrung.Heute;
        var grenze = heute.AddDays(30);
        var kinder = db.Gueltig<Domain.Personen.Zugehoerigkeit>(heute).Where(z => z.SchuleId == ausfuehrung.Schule).Select(z => z.PersonId);
        var liste = await db.Gueltig<Foerderbedarf>(heute)
            .Where(b => kinder.Contains(b.PersonId) && b.Stand == Verfahrensstand.Festgestellt && b.UeberpruefenBis != null && b.UeberpruefenBis <= grenze).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Select(b => b.PersonId).Distinct(), heute, abbruch);
        return liste.Select(b => (b.PersonId, namen.TryGetValue(b.PersonId, out var p) ? p.Anzeigename : "?", b.Schwerpunkt, b.UeberpruefenBis!.Value)).OrderBy(x => x.Item4).ToList();
    }

    // ---------- Schulbegleitung (FA-705) ----------

    public async Task<Guid> BegleitungAsync(Guid kind, Guid begleitperson, string traeger, decimal wochenstunden, DateOnly von, DateOnly? bis, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stammdaten, await BereichAsync(kind, abbruch), abbruch);
        if (string.IsNullOrWhiteSpace(traeger) || wochenstunden is <= 0 or > 40 || bis < von || kind == begleitperson)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Bitte Träger, Wochenstunden (bis 40) und einen gültigen Zeitraum angeben.");
        }

        var b = new Schulbegleitung { SchuleId = ausfuehrung.Schule, KindId = kind, BegleitpersonId = begleitperson, Traeger = traeger.Trim(), Wochenstunden = wochenstunden,
            Von = von, Bis = bis };
        db.Add(b);
        var v = vorgaenge.Neu("Schulbegleitung eingetragen");
        vorgaenge.Bezug(v, "Person", kind);
        await db.SaveChangesAsync(abbruch);
        return b.Id;
    }

    public async Task BegleitungBeendenAsync(Guid begleitung, DateOnly letzterTag, CancellationToken abbruch = default)
    {
        var b = await db.Q<Schulbegleitung>().SingleOrDefaultAsync(x => x.Id == begleitung && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Schulbegleitung gibt es nicht.");
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stammdaten, await BereichAsync(b.KindId, abbruch), abbruch);
        b.Bis = letzterTag < b.Von ? b.Von : letzterTag;
        vorgaenge.Neu("Schulbegleitung beendet");
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Laufende Schulbegleitungen der Schule (Sekretariat, Schulleitung).</summary>
    public async Task<IReadOnlyList<Begleitungsansicht>> BegleitungenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Stammdaten, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var heute = ausfuehrung.Heute;
        return await AnsichtenAsync(await db.Q<Schulbegleitung>().Where(b => b.SchuleId == ausfuehrung.Schule && (b.Bis == null || b.Bis >= heute)).ToListAsync(abbruch), abbruch);
    }

    private async Task<IReadOnlyList<Begleitungsansicht>> AnsichtenAsync(List<Schulbegleitung> liste, CancellationToken abbruch)
    {
        var namen = await verzeichnis.KurzAsync(liste.Select(b => b.KindId).Concat(liste.Select(b => b.BegleitpersonId)).Distinct(), ausfuehrung.Heute, abbruch);
        string Name(Guid id) => namen.TryGetValue(id, out var p) ? p.Anzeigename : "?";
        return liste.Select(b => new Begleitungsansicht(b.Id, b.KindId, Name(b.KindId), namen.GetValueOrDefault(b.KindId)?.Klasse, b.BegleitpersonId, Name(b.BegleitpersonId),
            b.Traeger, b.Wochenstunden, b.Von, b.Bis)).OrderBy(x => x.Klasse).ThenBy(x => x.Kind, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Sicht der Begleitperson: je begleitetem Kind die Stunden des Tages und die Nachteilsausgleiche – nur mit der Rolle Schulbegleitung.</summary>
    public async Task<IReadOnlyList<Begleitungstag>> MeinTagAsync(DateOnly? tag = null, CancellationToken abbruch = default)
    {
        var t = tag ?? ausfuehrung.Heute;
        var ich = ausfuehrung.Person;
        var meine = await db.Q<Schulbegleitung>().Where(b => b.BegleitpersonId == ich && b.SchuleId == ausfuehrung.Schule && b.Von <= t && (b.Bis == null || t <= b.Bis))
            .ToListAsync(abbruch);
        var ansichten = await AnsichtenAsync(meine, abbruch);
        var ergebnis = new List<Begleitungstag>();
        var tagesplan = ansichten.Count == 0 ? [] : await plan.TagesplanAsync(ausfuehrung.Schule, t, abbruch);
        foreach (var a in ansichten)
        {
            var bereich = await BereichAsync(a.KindId, abbruch);
            await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Stundenplan, bereich, abbruch);
            var stunden = tagesplan.Where(s => bereich.Lerngruppen is { } lg && s.Lerngruppen.Any(lg.Contains)).OrderBy(s => s.Stunde).ToList();
            ergebnis.Add(new Begleitungstag(a, stunden, await foerderung.NachteilsausgleicheAsync(a.KindId, abbruch)));
        }

        return ergebnis;
    }
}
