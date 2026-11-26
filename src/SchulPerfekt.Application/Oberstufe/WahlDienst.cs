using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Oberstufe;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Planung;

namespace SchulPerfekt.Application.Oberstufe;

public sealed record Angebotsentwurf(string Name, int Mindestens, int Hoechstens);

public sealed record Wahlzeile(Guid Id, string Titel, Wahlart Art, string Zielgruppe, DateOnly WahlBis, bool Offen, bool Uebernommen, bool Leitung, int Wuensche);

public sealed record Wahlbogen(Guid Id, string Titel, Wahlart Art, int Wuensche, bool Offen, IReadOnlyList<(Guid Id, string Name)> Angebote, IReadOnlyList<Guid> MeineWuensche);

public sealed record Zuteilungsvorschau(IReadOnlyList<(string Angebot, int Teilnehmende, int Mindestens, int Hoechstens, bool Faellt)> Angebote,
    IReadOnlyDictionary<int, int> JeRang, int Abgegeben, int Mitglieder, IReadOnlyList<string> Befunde);

/// <summary>
/// Wahlpflicht-, AG- und Projektwahlen (FA-309): Angebote mit Mindest- und Höchstzahl, Wünsche in Reihenfolge, faire Zuteilung mit CP-SAT
/// (Kapazität hart, zu kleine Angebote fallen aus, Kosten wachsen mit dem Wunschrang), Übernahme als Lerngruppen (AG bzw. Kurs).
/// </summary>
public sealed class WahlDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan)
{
    private Gegenstandsbereich Gruppe(Guid g, Guid? person = null) => new(ausfuehrung.Schule, [g], person);

    public async Task<Guid> AnlegenAsync(Guid zielgruppe, Wahlart art, string titel, int wuensche, DateOnly wahlBis, IReadOnlyList<Angebotsentwurf> angebote,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Kurswahl, Gruppe(zielgruppe), abbruch);
        if (string.IsNullOrWhiteSpace(titel) || angebote.Count < 2 || wuensche is < 1 or > 5)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Titel, mindestens zwei Angebote und 1 bis 5 Wünsche angeben.");
        }

        if (angebote.Any(a => string.IsNullOrWhiteSpace(a.Name) || a.Mindestens < 0 || a.Hoechstens < Math.Max(1, a.Mindestens)))
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Jedes Angebot braucht einen Namen und eine Höchstzahl, die nicht kleiner als die Mindestzahl ist.");
        }

        var sj = await plan.SchuljahrAsync(ausfuehrung.Schule, ausfuehrung.Heute, abbruch) ?? throw new FachlicherFehler("KEIN_SCHULJAHR", "Kein Schuljahr angelegt.");
        var v = vorgaenge.Neu("Wahl angelegt");
        var w = new Zuteilungsverfahren
        {
            SchuleId = ausfuehrung.Schule, SchuljahrId = sj.Id, ZielgruppeId = zielgruppe, Art = art, Titel = titel.Trim(), Wuensche = Math.Min(wuensche, angebote.Count),
            WahlBis = wahlBis, VorgangId = v.Id,
        };
        db.Add(w);
        foreach (var a in angebote)
        {
            db.Add(new Zuteilungsangebot { ZuteilungsverfahrenId = w.Id, Name = a.Name.Trim(), Mindestens = a.Mindestens, Hoechstens = a.Hoechstens });
        }

        vorgaenge.Bezug(v, nameof(Zuteilungsverfahren), w.Id);
        await db.SaveChangesAsync(abbruch);
        return w.Id;
    }

    public async Task<IReadOnlyList<Wahlzeile>> WahlenAsync(CancellationToken abbruch = default)
    {
        var meine = await plan.LerngruppenVonAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch);
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var alle = rollen.Any(r => r.Rolle is Domain.Identitaet.Rolle.Schulleitung or Domain.Identitaet.Rolle.Koordination);
        var geleitet = rollen.Where(r => r.Rolle is Domain.Identitaet.Rolle.Klassenleitung or Domain.Identitaet.Rolle.Beratung).SelectMany(r => r.Bereich).ToHashSet();
        var liste = await db.Q<Zuteilungsverfahren>().Where(w => w.SchuleId == ausfuehrung.Schule).OrderByDescending(w => w.WahlBis).ToListAsync(abbruch);
        var namen = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        var ids = liste.Select(w => w.Id).ToList();
        var abgegeben = await db.Gueltig<Zuteilungswunsch>(ausfuehrung.Heute).Where(x => ids.Contains(x.ZuteilungsverfahrenId)).GroupBy(x => x.ZuteilungsverfahrenId)
            .Select(g => new { g.Key, N = g.Select(x => x.PersonId).Distinct().Count() }).ToDictionaryAsync(x => x.Key, x => x.N, abbruch);
        return liste.Where(w => alle || geleitet.Contains(w.ZielgruppeId) || meine.Contains(w.ZielgruppeId))
            .Select(w => new Wahlzeile(w.Id, w.Titel, w.Art, namen.GetValueOrDefault(w.ZielgruppeId, "?"), w.WahlBis, ausfuehrung.Heute <= w.WahlBis, w.UebernommenUm is not null,
                alle || geleitet.Contains(w.ZielgruppeId), abgegeben.GetValueOrDefault(w.Id))).ToList();
    }

    private async Task<Zuteilungsverfahren> VerfahrenAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Zuteilungsverfahren>().SingleOrDefaultAsync(w => w.Id == id && w.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Diese Wahl gibt es nicht.");

    public async Task<Wahlbogen> BogenAsync(Guid id, CancellationToken abbruch = default)
    {
        var w = await VerfahrenAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Kurswahl, Gruppe(w.ZielgruppeId, ausfuehrung.Person), abbruch);
        var angebote = await db.Q<Zuteilungsangebot>().Where(a => a.ZuteilungsverfahrenId == w.Id).OrderBy(a => a.Name).Select(a => new { a.Id, a.Name }).ToListAsync(abbruch);
        var meine = await db.Gueltig<Zuteilungswunsch>(ausfuehrung.Heute).Where(x => x.ZuteilungsverfahrenId == w.Id && x.PersonId == ausfuehrung.Person).OrderBy(x => x.Rang)
            .Select(x => x.ZuteilungsangebotId).ToListAsync(abbruch);
        return new Wahlbogen(w.Id, w.Titel, w.Art, w.Wuensche, ausfuehrung.Heute <= w.WahlBis && w.UebernommenUm is null, angebote.Select(a => (a.Id, a.Name)).ToList(), meine);
    }

    /// <summary>Wünsche in Reihenfolge abgeben (eigene, bis Wahlschluss); jedes Angebot höchstens einmal.</summary>
    public async Task WuenschenAsync(Guid id, IReadOnlyList<Guid> wuensche, Guid? personId = null, CancellationToken abbruch = default)
    {
        var w = await VerfahrenAsync(id, abbruch);
        var person = personId ?? ausfuehrung.Person;
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Kurswahl, Gruppe(w.ZielgruppeId, person), abbruch);
        if (!(await plan.MitgliederAsync(w.ZielgruppeId, ausfuehrung.Heute, abbruch)).Contains(person))
        {
            throw new FachlicherFehler("NICHT_IN_GRUPPE", "Gewählt wird nur in der eigenen Gruppe.");
        }

        if (w.UebernommenUm is not null || (ausfuehrung.Heute > w.WahlBis && personId is null))
        {
            throw new FachlicherFehler("WAHL_GESCHLOSSEN", $"Die Wahl war bis {w.WahlBis:dd.MM.yyyy} möglich.");
        }

        var angebote = await db.Q<Zuteilungsangebot>().Where(a => a.ZuteilungsverfahrenId == w.Id).Select(a => a.Id).ToListAsync(abbruch);
        if (wuensche.Count == 0 || wuensche.Count > w.Wuensche || wuensche.Distinct().Count() != wuensche.Count || wuensche.Any(x => !angebote.Contains(x)))
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", $"Bitte 1 bis {w.Wuensche} verschiedene Angebote in Reihenfolge wählen.");
        }

        var bisher = await db.Q<Zuteilungswunsch>().Where(x => x.ZuteilungsverfahrenId == w.Id && x.PersonId == person).ToListAsync(abbruch);
        var v = vorgaenge.Neu("Wünsche abgegeben");
        vorgaenge.Bezug(v, nameof(Zuteilungsverfahren), w.Id);
        for (var rang = 1; rang <= w.Wuensche; rang++)
        {
            var alt = bisher.Where(b => b.Rang == rang).ToList();
            var aktuell = alt.FirstOrDefault(b => b.IstAktuell && b.GiltAm(ausfuehrung.Heute));
            var neu = rang <= wuensche.Count ? wuensche[rang - 1] : (Guid?)null;
            if (aktuell?.ZuteilungsangebotId == neu)
            {
                continue;
            }

            db.Anwenden(Zeitachse.Setzen(alt, neu is { } n ? new Zuteilungswunsch { ZuteilungsverfahrenId = w.Id, PersonId = person, Rang = rang, ZuteilungsangebotId = n } : null,
                ausfuehrung.Heute, null, v, aktuell is null ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        }

        await db.SaveChangesAsync(abbruch);
    }

    private async Task<(Zuteilungsproblem P, Dictionary<Guid, Zuteilungsangebot> Angebote, int Mitglieder)> ProblemAsync(Zuteilungsverfahren w, CancellationToken abbruch)
    {
        var angebote = await db.Q<Zuteilungsangebot>().Where(a => a.ZuteilungsverfahrenId == w.Id).OrderBy(a => a.Name).ToListAsync(abbruch);
        var mitglieder = await plan.MitgliederAsync(w.ZielgruppeId, ausfuehrung.Heute, abbruch);
        var wuensche = (await db.Gueltig<Zuteilungswunsch>(ausfuehrung.Heute).Where(x => x.ZuteilungsverfahrenId == w.Id).ToListAsync(abbruch)).ToLookup(x => x.PersonId);
        var teilnehmer = mitglieder.Where(m => wuensche[m].Any()).OrderBy(m => m)
            .Select(m => new Wahlteilnehmer(m, m.ToString("N")[..6], wuensche[m].OrderBy(x => x.Rang).Select(x => x.ZuteilungsangebotId).ToList())).ToList();
        return (new Zuteilungsproblem(angebote.Select(a => new Wahlangebot(a.Id, a.Name, a.Mindestens, a.Hoechstens)).ToList(), teilnehmer),
            angebote.ToDictionary(a => a.Id), mitglieder.Count);
    }

    public async Task<Zuteilungsvorschau> ZuteilenAsync(Guid id, CancellationToken abbruch = default)
    {
        var w = await VerfahrenAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kurswahl, Gruppe(w.ZielgruppeId), abbruch);
        var (p, angebote, mitglieder) = await ProblemAsync(w, abbruch);
        var e = Wahlzuteiler.Loesen(p);
        var befunde = e.Befunde.ToList();
        if (p.Teilnehmer.Count < mitglieder)
        {
            befunde.Add($"{mitglieder - p.Teilnehmer.Count} Person(en) haben noch nicht gewählt – sie werden bei der Übernahme nicht zugeteilt.");
        }

        return new Zuteilungsvorschau(angebote.Values.OrderBy(a => a.Name).Select(a => (a.Name, e.Zuteilung.Values.Count(x => x == a.Id), a.Mindestens, a.Hoechstens,
            e.AbgesagteAngebote.Contains(a.Id))).ToList(), e.JeWunschrang, p.Teilnehmer.Count, mitglieder, befunde);
    }

    /// <summary>Zuteilung übernehmen: je stattfindendem Angebot eine Lerngruppe (AG bzw. Kurs bei Wahlpflicht) mit den Zugeteilten.</summary>
    public async Task<int> UebernehmenAsync(Guid id, CancellationToken abbruch = default)
    {
        var w = await VerfahrenAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kurswahl, Gruppe(w.ZielgruppeId), abbruch);
        if (w.UebernommenUm is not null)
        {
            throw new FachlicherFehler("SCHON_UEBERNOMMEN", "Diese Wahl ist schon übernommen.");
        }

        var (p, angebote, _) = await ProblemAsync(w, abbruch);
        var e = Wahlzuteiler.Loesen(p);
        var jahrgang = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => a.LerngruppeId == w.ZielgruppeId).Select(a => a.Jahrgang).FirstOrDefaultAsync(abbruch);
        var v = vorgaenge.Neu("Wahl zugeteilt und übernommen");
        vorgaenge.Bezug(v, nameof(Zuteilungsverfahren), w.Id);
        var anzahl = 0;
        foreach (var a in angebote.Values.Where(a => !e.AbgesagteAngebote.Contains(a.Id)))
        {
            var lg = new Lerngruppe { SchuleId = ausfuehrung.Schule, SchuljahrId = w.SchuljahrId, Art = w.Art == Wahlart.Wahlpflicht ? Lerngruppenart.Kurs : Lerngruppenart.AG };
            db.Add(lg);
            db.Add(Zeitachse.Erfassen(new Lerngruppenangaben { LerngruppeId = lg.Id, Name = a.Name, Jahrgang = jahrgang }, ausfuehrung.Heute, null, v));
            foreach (var m in e.Zuteilung.Where(z => z.Value == a.Id).Select(z => z.Key))
            {
                db.Add(Zeitachse.Erfassen(new Lerngruppenmitgliedschaft { LerngruppeId = lg.Id, PersonId = m, Anlass = Mitgliedschaftsanlass.Zuordnung }, ausfuehrung.Heute, null, v));
            }

            a.LerngruppeId = lg.Id;
            anzahl++;
        }

        w.UebernommenUm = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
        return anzahl;
    }
}
