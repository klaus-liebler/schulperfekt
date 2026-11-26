using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Organisation;

namespace SchulPerfekt.Application.Organisation;

public sealed record Ausleihzeile(Guid AusleiheId, string Code, string Titel, string Person, Guid PersonId, DateOnly Von, DateOnly Frist, bool Ueberfaellig);

/// <summary>
/// Ausleihe (UC-1003, FA-1004, Phase 3): Titel und Exemplare mit Code (QR/Barcode), Ausgabe und Rücknahme per Code, Schulbücher bis
/// Schuljahresende, sonst Leihfrist; überfällige Ausleihen werden Aufgaben der Klassenleitung bzw. des Sekretariats (Mahnung).
/// Eigenanteil und Lernmittelfreiheit ⚑ prüfen (Modul 16).
/// </summary>
public sealed class AusleiheDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    StundenplanDienst plan, AufgabenDienst aufgaben)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public async Task<Guid> TitelAsync(string titel, Medienart art, string? isbn, int leihfrist, int exemplare, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Raeume, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(titel) || exemplare is < 1 or > 500)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Titel und 1 bis 500 Exemplare angeben.");
        }

        var v = vorgaenge.Neu("Medien erfasst");
        var t = new Medientitel { SchuleId = ausfuehrung.Schule, Titel = titel.Trim(), Art = art, Isbn = isbn, Leihfrist = leihfrist };
        db.Add(t);
        var vorhanden = await db.Q<Exemplar>().CountAsync(abbruch);
        for (var i = 1; i <= exemplare; i++)
        {
            db.Add(new Exemplar { MedientitelId = t.Id, Code = $"M{vorhanden + i:D6}" });
        }

        vorgaenge.Bezug(v, "Medientitel", t.Id);
        await db.SaveChangesAsync(abbruch);
        return t.Id;
    }

    public async Task<IReadOnlyList<string>> CodesAsync(Guid titel, CancellationToken abbruch = default) =>
        await db.Q<Exemplar>().Where(e => e.MedientitelId == titel).OrderBy(e => e.Code).Select(e => e.Code).ToListAsync(abbruch);

    /// <summary>Exemplar per Code ausleihen; Schulbücher bis Schuljahresende.</summary>
    public async Task<DateOnly> AusleihenAsync(string code, Guid person, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Raeume, Schulbereich, abbruch);
        var (exemplar, titel) = await ExemplarAsync(code, abbruch);
        if (await db.Q<Ausleihe>().AnyAsync(a => a.ExemplarId == exemplar.Id && a.ZurueckUm == null, abbruch))
        {
            throw new FachlicherFehler("AUSGELIEHEN", $"{code} ist schon ausgeliehen – bitte zuerst zurückbuchen.");
        }

        var sj = await plan.SchuljahrAsync(ausfuehrung.Schule, ausfuehrung.Heute, abbruch);
        var frist = titel.Art == Medienart.Schulbuch && sj is not null ? sj.Ende : ausfuehrung.Heute.AddDays(titel.Leihfrist);
        var v = vorgaenge.Neu("Ausleihe");
        vorgaenge.Bezug(v, "Person", person);
        db.Add(new Ausleihe { ExemplarId = exemplar.Id, PersonId = person, Von = ausfuehrung.Heute, Frist = frist, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        return frist;
    }

    private async Task<(Exemplar Exemplar, Medientitel Titel)> ExemplarAsync(string code, CancellationToken abbruch)
    {
        var e = await (from x in db.Q<Exemplar>().Where(x => x.Code == code.Trim().ToUpperInvariant())
                       join t in db.Q<Medientitel>().Where(t => t.SchuleId == ausfuehrung.Schule) on x.MedientitelId equals t.Id
                       select new { x, t }).SingleOrDefaultAsync(abbruch)
                ?? throw new FachlicherFehler("CODE_UNBEKANNT", $"Den Code „{code}“ gibt es in dieser Schule nicht.");
        return (e.x, e.t);
    }

    public async Task<string> ZurueckAsync(string code, string? zustand, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Raeume, Schulbereich, abbruch);
        var (exemplar, titel) = await ExemplarAsync(code, abbruch);
        var a = await db.Q<Ausleihe>().SingleOrDefaultAsync(x => x.ExemplarId == exemplar.Id && x.ZurueckUm == null, abbruch)
                ?? throw new FachlicherFehler("NICHT_AUSGELIEHEN", $"{code} ist nicht ausgeliehen.");
        var v = vorgaenge.Neu("Rückgabe", Umkehrbarkeit.Umkehrbar, zustand);
        vorgaenge.Bezug(v, "Person", a.PersonId);
        a.ZurueckUm = ausfuehrung.Jetzt;
        a.Zustand = string.IsNullOrWhiteSpace(zustand) ? null : zustand.Trim();
        await aufgaben.AutomatischSchliessenAsync(v, "Mahnung", a.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
        return a.Zustand is null ? $"„{titel.Titel}“ zurück." : $"„{titel.Titel}“ zurück mit Vermerk „{a.Zustand}“ – Ersatzforderung prüfen (Modul 16).";
    }

    public async Task<IReadOnlyList<Ausleihzeile>> OffenAsync(Guid? person = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Raeume, Schulbereich, abbruch);
        return await OffenOhneRechteAsync(person, abbruch);
    }

    private async Task<IReadOnlyList<Ausleihzeile>> OffenOhneRechteAsync(Guid? person, CancellationToken abbruch)
    {
        var zeilen = await (from a in db.Q<Ausleihe>().Where(a => a.ZurueckUm == null && (person == null || a.PersonId == person))
                            join e in db.Q<Exemplar>() on a.ExemplarId equals e.Id
                            join t in db.Q<Medientitel>().Where(t => t.SchuleId == ausfuehrung.Schule) on e.MedientitelId equals t.Id
                            select new { a.Id, e.Code, t.Titel, a.PersonId, a.Von, a.Frist }).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(zeilen.Select(z => z.PersonId), ausfuehrung.Heute, abbruch);
        return zeilen.Select(z => new Ausleihzeile(z.Id, z.Code, z.Titel, namen[z.PersonId].Anzeigename, z.PersonId, z.Von, z.Frist, z.Frist < ausfuehrung.Heute))
            .OrderByDescending(z => z.Ueberfaellig).ThenBy(z => z.Frist).ToList();
    }

    /// <summary>Zeitplaner: überfällige Ausleihen → Aufgabe „Mahnung“ für die Klassenleitung (Kinder) bzw. das Sekretariat (einmal je Ausleihe).</summary>
    public async Task<int> MahnenAsync(Guid schule, CancellationToken abbruch = default)
    {
        var anzahl = 0;
        foreach (var z in (await OffenOhneRechteAsync(null, abbruch)).Where(z => z.Ueberfaellig))
        {
            var klasse = (await verzeichnis.KlassenAsync([z.PersonId], ausfuehrung.Heute, abbruch)).GetValueOrDefault(z.PersonId).Id;
            var v = vorgaenge.Neu("Ausleihe überfällig", Umkehrbarkeit.NurKorrigierbar, schuleId: schule);
            if (await aufgaben.AnlegenAsync(v, "Mahnung", $"Mahnung:{z.AusleiheId:N}", "Ausleihe", z.AusleiheId, klasse == Guid.Empty ? Rolle.Sekretariat : Rolle.Klassenleitung,
                    klasse == Guid.Empty ? null : klasse, $"„{z.Titel}“ ({z.Code}) von {z.Person} seit {z.Frist:dd.MM.} überfällig", ausfuehrung.Jetzt.AddDays(7), "ausleihe",
                    abbruch: abbruch) is not null)
            {
                anzahl++;
            }
        }

        return anzahl;
    }
}
