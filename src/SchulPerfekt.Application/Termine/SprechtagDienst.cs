using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Termine;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Termine;

public sealed record Sprechlehrkraft(Guid PersonId, string Name, string? Raum);

public sealed record Terminzeile(Guid WunschId, string Kind, string Eltern, string Lehrkraft, string? Raum, TimeOnly? Beginn, string? Grund);

public sealed record Sprechtagsstand(Sprechtag Sprechtag, int Wuensche, int Lehrkraefte, Guid? LetztePlanung, bool Veroeffentlicht, IReadOnlyList<Terminzeile> Termine);

/// <summary>
/// Elternsprechtag (UC-806, FA-807): Koordination legt den Tag an (alle Lehrkräfte mit Unterricht nehmen teil), Eltern wünschen Termine bei den
/// Lehrkräften ihres Kindes, die Planung verteilt die Zeitfenster leerlaufarm und mit Geschwistern hintereinander (<see cref="Sprechtagsverteilung"/>),
/// veröffentlicht wird ein Planungslauf. Familie = Haushalt des wünschenden Elternteils (Geschwister mit Termin direkt hintereinander).
/// </summary>
public sealed class SprechtagDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    Familienmodell familie)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public async Task<Guid> AnlegenAsync(DateOnly datum, TimeOnly beginn, TimeOnly ende, int minuten, DateOnly wunschfrist, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Termine, Schulbereich, abbruch);
        if (ende <= beginn || minuten is < 5 or > 30 || wunschfrist >= datum || datum <= ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Ende nach Beginn, Zeitfenster von 5 bis 30 Minuten, Wunschfrist vor dem Sprechtag, Sprechtag in der Zukunft.");
        }

        var v = vorgaenge.Neu("Elternsprechtag angelegt");
        var s = new Sprechtag { SchuleId = ausfuehrung.Schule, Datum = datum, Beginn = beginn, Ende = ende, Minuten = minuten, Wunschfrist = wunschfrist };
        db.Add(s);
        vorgaenge.Bezug(v, "Sprechtag", s.Id);
        var lehrkraefte = await (from ul in db.Gueltig<UnterrichtLehrkraft>(datum)
                                 join u in db.Q<Unterricht>().Where(u => u.SchuleId == ausfuehrung.Schule) on ul.UnterrichtId equals u.Id
                                 select ul.PersonId).Distinct().ToListAsync(abbruch);
        var raeume = await db.Gueltig<Klassenleitung>(datum).Join(db.Gueltig<Lerngruppenangaben>(datum), k => k.KlasseId, a => a.LerngruppeId, (k, a) => new { k.PersonId, a.KlassenraumId })
            .ToListAsync(abbruch);
        foreach (var l in lehrkraefte)
        {
            db.Add(Zeitachse.Erfassen(new Sprechtagsteilnahme { SprechtagId = s.Id, PersonId = l, RaumId = raeume.FirstOrDefault(r => r.PersonId == l)?.KlassenraumId }, ausfuehrung.Heute, null, v));
        }

        await db.SaveChangesAsync(abbruch);
        return s.Id;
    }

    public async Task<Sprechtag?> NaechsterAsync(CancellationToken abbruch = default) =>
        await db.Q<Sprechtag>().Where(s => s.SchuleId == ausfuehrung.Schule && s.Datum >= ausfuehrung.Heute).OrderBy(s => s.Datum).FirstOrDefaultAsync(abbruch);

    /// <summary>Lehrkräfte, die ein Kind unterrichten bzw. seine Klasse leiten und am Sprechtag teilnehmen (Auswahl für die Eltern).</summary>
    public async Task<IReadOnlyList<Sprechlehrkraft>> LehrkraefteFuerKindAsync(Guid sprechtagId, Guid kind, CancellationToken abbruch = default)
    {
        var s = await db.Q<Sprechtag>().SingleAsync(x => x.Id == sprechtagId, abbruch);
        var klasse = (await verzeichnis.KlassenAsync([kind], s.Datum, abbruch)).GetValueOrDefault(kind).Id;
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Termine, new Gegenstandsbereich(ausfuehrung.Schule, klasse == Guid.Empty ? null : [klasse], kind), abbruch);
        var unterrichtend = await (from ul in db.Gueltig<UnterrichtLerngruppe>(s.Datum).Where(u => u.LerngruppeId == klasse)
                                   join l in db.Gueltig<UnterrichtLehrkraft>(s.Datum) on ul.UnterrichtId equals l.UnterrichtId
                                   select l.PersonId)
            .Union(db.Gueltig<Klassenleitung>(s.Datum).Where(k => k.KlasseId == klasse).Select(k => k.PersonId)).Distinct().ToListAsync(abbruch);
        var teilnahme = await db.Gueltig<Sprechtagsteilnahme>(ausfuehrung.Heute).Where(t => t.SprechtagId == sprechtagId && unterrichtend.Contains(t.PersonId)).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(teilnahme.Select(t => t.PersonId), s.Datum, abbruch);
        var raeume = await RaumnamenAsync(teilnahme.Select(t => t.RaumId), s.Datum, abbruch);
        return teilnahme.Select(t => new Sprechlehrkraft(t.PersonId, namen[t.PersonId].Anzeigename, t.RaumId is { } r ? raeume.GetValueOrDefault(r) : null))
            .OrderBy(t => t.Name, StringComparer.CurrentCulture).ToList();
    }

    private async Task<Dictionary<Guid, string>> RaumnamenAsync(IEnumerable<Guid?> ids, DateOnly tag, CancellationToken abbruch)
    {
        var liste = ids.Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();
        return await db.Gueltig<Raumangaben>(tag).Where(r => liste.Contains(r.RaumId)).ToDictionaryAsync(r => r.RaumId, r => r.Name, abbruch);
    }

    /// <summary>Terminwunsch der Eltern (bis zur Wunschfrist); nur bei Lehrkräften des Kindes.</summary>
    public async Task<Guid> WuenschenAsync(Guid sprechtagId, Guid kind, Guid lehrkraft, bool dringend, CancellationToken abbruch = default)
    {
        var s = await db.Q<Sprechtag>().SingleOrDefaultAsync(x => x.Id == sprechtagId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Sprechtag gibt es nicht.");
        var klasse = (await verzeichnis.KlassenAsync([kind], s.Datum, abbruch)).GetValueOrDefault(kind).Id;
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Termine, new Gegenstandsbereich(ausfuehrung.Schule, klasse == Guid.Empty ? null : [klasse], kind), abbruch);
        if (ausfuehrung.Heute > s.Wunschfrist)
        {
            throw new FachlicherFehler("FRIST_VORBEI", $"Wünsche waren bis {s.Wunschfrist:dd.MM.} möglich. Bitte die Lehrkraft direkt um einen Termin bitten.");
        }

        if ((await LehrkraefteFuerKindAsync(sprechtagId, kind, abbruch)).All(l => l.PersonId != lehrkraft))
        {
            throw new FachlicherFehler("NICHT_LEHRKRAFT_DES_KINDES", "Termine gibt es bei den Lehrkräften, die das Kind unterrichten, und bei der Klassenleitung.");
        }

        var vorhanden = await db.Q<Sprechtagswunsch>().FirstOrDefaultAsync(w => w.SprechtagId == sprechtagId && w.KindId == kind && w.LehrkraftId == lehrkraft
                                                                               && w.ZurueckgezogenUm == null, abbruch);
        if (vorhanden is not null)
        {
            return vorhanden.Id;
        }

        var v = vorgaenge.Neu("Sprechtag: Terminwunsch");
        var w2 = new Sprechtagswunsch
        {
            SprechtagId = sprechtagId, ElternId = ausfuehrung.Person, KindId = kind, LehrkraftId = lehrkraft, Dringend = dringend, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id,
        };
        db.Add(w2);
        await db.SaveChangesAsync(abbruch);
        return w2.Id;
    }

    /// <summary>Bisherige Wünsche für ein Kind (für die Auswahl in der App).</summary>
    public async Task<IReadOnlyList<Guid>> GewuenschtAsync(Guid sprechtagId, Guid kind, CancellationToken abbruch = default) =>
        await db.Q<Sprechtagswunsch>().Where(w => w.SprechtagId == sprechtagId && w.KindId == kind && w.ZurueckgezogenUm == null).Select(w => w.LehrkraftId).ToListAsync(abbruch);

    /// <summary>Planung rechnen und als neuen Lauf speichern (die vorige bleibt nachvollziehbar).</summary>
    public async Task<Sprechtagsstand> PlanenAsync(Guid sprechtagId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Termine, Schulbereich, abbruch);
        var s = await db.Q<Sprechtag>().SingleAsync(x => x.Id == sprechtagId && x.SchuleId == ausfuehrung.Schule, abbruch);
        var wuensche = await db.Q<Sprechtagswunsch>().Where(w => w.SprechtagId == sprechtagId && w.ZurueckgezogenUm == null).OrderBy(w => w.Zeitpunkt).ToListAsync(abbruch);
        var lehrkraefte = await db.Gueltig<Sprechtagsteilnahme>(ausfuehrung.Heute).Where(t => t.SprechtagId == sprechtagId).Select(t => t.PersonId).ToListAsync(abbruch);
        // Familie = Haushalt des wünschenden Elternteils (beide Eltern eines Haushalts teilen sich die Zeit), sonst die Person
        var eltern = wuensche.Select(w => w.ElternId).Distinct().ToList();
        var haushalte = await db.Gueltig<Haushaltsmitgliedschaft>(s.Datum).Where(h => eltern.Contains(h.PersonId)).ToListAsync(abbruch);
        Guid Familie(Guid p) => haushalte.Where(h => h.PersonId == p).OrderByDescending(h => h.Hauptwohnung).Select(h => h.HaushaltId).FirstOrDefault() is var h && h != Guid.Empty ? h : p;
        var fenster = (int)((s.Ende - s.Beginn).TotalMinutes / s.Minuten);
        var zuteilung = Sprechtagsverteilung.Verteilen(wuensche.Select(w => new Sprechwunsch(w.Id, Familie(w.ElternId), w.LehrkraftId, w.Dringend)).ToList(), fenster, lehrkraefte);
        var v = vorgaenge.Neu("Sprechtag geplant", Umkehrbarkeit.Umkehrbar);
        vorgaenge.Bezug(v, "Sprechtag", s.Id);
        var lauf = new Domain.Termine.Sprechtagsplanung { SprechtagId = s.Id, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id };
        db.Add(lauf);
        foreach (var z in zuteilung)
        {
            db.Add(new Sprechtagstermin
            {
                SprechtagsplanungId = lauf.Id, SprechtagswunschId = z.WunschId, Beginn = z.Fenster is { } f ? s.Beginn.AddMinutes(f * s.Minuten) : null, Grund = z.Grund,
            });
        }

        await db.SaveChangesAsync(abbruch);
        return await StandAsync(sprechtagId, abbruch);
    }

    public async Task<NaechsteSchritte> VeroeffentlichenAsync(Guid sprechtagId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Termine, Schulbereich, abbruch);
        var s = await db.Q<Sprechtag>().SingleAsync(x => x.Id == sprechtagId && x.SchuleId == ausfuehrung.Schule, abbruch);
        var lauf = await db.Q<Domain.Termine.Sprechtagsplanung>().Where(p => p.SprechtagId == sprechtagId).OrderByDescending(p => p.Zeitpunkt).FirstOrDefaultAsync(abbruch)
                   ?? throw new FachlicherFehler("NICHT_GEPLANT", "Bitte zuerst planen.");
        var v = vorgaenge.Neu("Sprechtag veröffentlicht");
        vorgaenge.Bezug(v, "Sprechtag", s.Id);
        s.VeroeffentlichtePlanungId = lauf.Id;
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Veröffentlicht: Eltern sehen ihre Termine in der App, Lehrkräfte ihren Terminplan.");
    }

    public async Task<Sprechtagsstand> StandAsync(Guid sprechtagId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Termine, Schulbereich, abbruch);
        var s = await db.Q<Sprechtag>().SingleAsync(x => x.Id == sprechtagId && x.SchuleId == ausfuehrung.Schule, abbruch);
        var lauf = await db.Q<Domain.Termine.Sprechtagsplanung>().Where(p => p.SprechtagId == sprechtagId).OrderByDescending(p => p.Zeitpunkt).Select(p => (Guid?)p.Id)
            .FirstOrDefaultAsync(abbruch);
        var wuensche = await db.Q<Sprechtagswunsch>().CountAsync(w => w.SprechtagId == sprechtagId && w.ZurueckgezogenUm == null, abbruch);
        var lehrkraefte = await db.Gueltig<Sprechtagsteilnahme>(ausfuehrung.Heute).CountAsync(t => t.SprechtagId == sprechtagId, abbruch);
        return new Sprechtagsstand(s, wuensche, lehrkraefte, lauf, s.VeroeffentlichtePlanungId is not null && s.VeroeffentlichtePlanungId == lauf,
            lauf is { } l ? await TermineAsync(l, null, null, abbruch) : []);
    }

    private async Task<IReadOnlyList<Terminzeile>> TermineAsync(Guid planung, Guid? lehrkraft, IReadOnlyCollection<Guid>? kinder, CancellationToken abbruch)
    {
        var zeilen = await (from t in db.Q<Sprechtagstermin>().Where(t => t.SprechtagsplanungId == planung)
                            join w in db.Q<Sprechtagswunsch>() on t.SprechtagswunschId equals w.Id
                            where (lehrkraft == null || w.LehrkraftId == lehrkraft) && (kinder == null || kinder.Contains(w.KindId))
                            select new { w.Id, w.SprechtagId, w.KindId, w.ElternId, w.LehrkraftId, t.Beginn, t.Grund }).ToListAsync(abbruch);
        var s = zeilen.Count == 0 ? null : await db.Q<Sprechtag>().SingleAsync(x => x.Id == zeilen[0].SprechtagId, abbruch);
        var tag = s?.Datum ?? ausfuehrung.Heute;
        var namen = await verzeichnis.KurzAsync(zeilen.SelectMany(z => new[] { z.KindId, z.ElternId, z.LehrkraftId }), tag, abbruch);
        var raeume = s is null ? [] : (await db.Gueltig<Sprechtagsteilnahme>(ausfuehrung.Heute).Where(t => t.SprechtagId == s.Id).ToListAsync(abbruch)).ToDictionary(t => t.PersonId, t => t.RaumId);
        var raumnamen = await RaumnamenAsync(raeume.Values, tag, abbruch);
        return zeilen.Select(z => new Terminzeile(z.Id, namen[z.KindId].Anzeigename, namen[z.ElternId].Anzeigename, namen[z.LehrkraftId].Anzeigename,
                raeume.GetValueOrDefault(z.LehrkraftId) is { } r ? raumnamen.GetValueOrDefault(r) : null, z.Beginn, z.Grund))
            .OrderBy(z => z.Beginn ?? TimeOnly.MaxValue).ThenBy(z => z.Lehrkraft, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Veröffentlichte Termine: für Eltern die ihrer Kinder, für Lehrkräfte die eigenen.</summary>
    public async Task<IReadOnlyList<Terminzeile>> MeineTermineAsync(Guid sprechtagId, IReadOnlyCollection<Guid>? kinder, CancellationToken abbruch = default)
    {
        var s = await db.Q<Sprechtag>().SingleAsync(x => x.Id == sprechtagId && x.SchuleId == ausfuehrung.Schule, abbruch);
        if (s.VeroeffentlichtePlanungId is not { } lauf)
        {
            return [];
        }

        if (kinder is not null)
        {
            foreach (var k in kinder)
            {
                if (!(await familie.DarfAsync(ausfuehrung.Person, k, Befugnis.Auskunft, s.Datum, abbruch)).Darf)
                {
                    throw new FachlicherFehler("KEIN_RECHT", "Nur Sorgeberechtigte mit Auskunftsrecht sehen die Termine des Kindes.");
                }
            }

            return await TermineAsync(lauf, null, kinder, abbruch);
        }

        return await TermineAsync(lauf, ausfuehrung.Person, null, abbruch);
    }
}
