using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Personen;

/// <summary>Kurzangaben einer Person zum Stichtag (abgeleitet, nicht gespeichert).</summary>
public sealed record Personenkurz(Guid Id, string Vorname, string Nachname, string Anzeigename, DateOnly? Geburtsdatum, string? Klasse, Guid? KlasseId);

/// <summary>Lesezugriffe auf Namen, Klassen und Kürzel zum Stichtag.</summary>
public sealed class Personenverzeichnis(Datenbank db)
{
    public async Task<Dictionary<Guid, Personenkurz>> KurzAsync(IEnumerable<Guid> ids, DateOnly tag, CancellationToken abbruch = default)
    {
        var liste = ids.Distinct().ToList();
        var namen = await db.Gueltig<Personenname>(tag).Where(n => liste.Contains(n.PersonId)).ToListAsync(abbruch);
        var kerne = await db.Gueltig<Personenkern>(tag).Where(n => liste.Contains(n.PersonId)).ToListAsync(abbruch);
        var klassen = await KlassenAsync(liste, tag, abbruch);
        return liste.ToDictionary(id => id, id =>
        {
            var n = namen.FirstOrDefault(x => x.PersonId == id);
            var k = klassen.GetValueOrDefault(id);
            return new Personenkurz(id, n?.Rufname ?? n?.Vorname ?? "?", n?.Nachname ?? "?", n?.Anzeigename ?? "(unbekannt)",
                kerne.FirstOrDefault(x => x.PersonId == id)?.Geburtsdatum, k.Name, k.Id == Guid.Empty ? null : k.Id);
        });
    }

    public async Task<Personenkurz> KurzAsync(Guid id, DateOnly tag, CancellationToken abbruch = default) =>
        (await KurzAsync([id], tag, abbruch))[id];

    public async Task<string> NameAsync(Guid id, DateOnly tag, CancellationToken abbruch = default) =>
        (await db.Gueltig<Personenname>(tag).Where(n => n.PersonId == id).Select(n => (n.Rufname ?? n.Vorname) + " " + n.Nachname)
            .FirstOrDefaultAsync(abbruch)) ?? "(unbekannt)";

    /// <summary>Klasse je Person zum Stichtag (höchstens eine Klasse je Stichtag, FK-04).</summary>
    public async Task<Dictionary<Guid, (Guid Id, string? Name)>> KlassenAsync(IReadOnlyCollection<Guid> personen, DateOnly tag, CancellationToken abbruch = default)
    {
        var zeilen = await (from m in db.Gueltig<Lerngruppenmitgliedschaft>(tag)
                            join g in db.Q<Lerngruppe>() on m.LerngruppeId equals g.Id
                            join a in db.Gueltig<Lerngruppenangaben>(tag) on g.Id equals a.LerngruppeId
                            where g.Art == Lerngruppenart.Klasse && personen.Contains(m.PersonId)
                            select new { m.PersonId, g.Id, a.Name }).ToListAsync(abbruch);
        return zeilen.GroupBy(z => z.PersonId).ToDictionary(g => g.Key, g => (g.First().Id, (string?)g.First().Name));
    }

    /// <summary>Kürzel der Beschäftigten einer Schule zum Stichtag.</summary>
    public async Task<Dictionary<Guid, string>> KuerzelAsync(Guid schuleId, DateOnly tag, CancellationToken abbruch = default) =>
        await db.Gueltig<Beschaeftigung>(tag).Where(b => b.SchuleId == schuleId).ToDictionaryAsync(b => b.PersonId, b => b.Kuerzel, abbruch);

    /// <summary>
    /// Fehlertolerante Suche nach Namen innerhalb der Personen mit Zugehörigkeit zur Schule (F1: nur sichtbar mit Zugehörigkeit; FA-3227):
    /// Umlaute, Groß-/Kleinschreibung, Anfänge und kleine Tippfehler („Brener“ → Brenner), beste Treffer zuerst. Die Namen der Schule werden
    /// dafür im Arbeitsspeicher bewertet (wenige tausend Zeilen).
    /// </summary>
    public async Task<IReadOnlyList<Personenkurz>> SuchenAsync(Guid schuleId, string text, DateOnly tag, int hoechstens = 30, CancellationToken abbruch = default)
    {
        if (Fachregeln.Unscharf.Woerter(text).Count == 0)
        {
            return [];
        }

        var schulpersonen = db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == schuleId).Select(z => z.PersonId);
        return await UnscharfAsync(schulpersonen, text, tag, hoechstens, abbruch);
    }

    /// <summary>Fehlertolerante Suche unter Personen mit bestimmten Zugehörigkeiten (z. B. Schüler/innen und Beschäftigte für Krankmeldungen).</summary>
    public async Task<IReadOnlyList<Personenkurz>> SuchenAsync(Guid schuleId, string text, DateOnly tag, IReadOnlyCollection<Zugehoerigkeitsart> arten, int hoechstens = 30,
        CancellationToken abbruch = default)
    {
        if (Fachregeln.Unscharf.Woerter(text).Count == 0)
        {
            return [];
        }

        var personen = db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == schuleId && arten.Contains(z.Art)).Select(z => z.PersonId);
        return await UnscharfAsync(personen, text, tag, hoechstens, abbruch);
    }

    /// <summary>Fehlertolerante Suche nur unter den Beschäftigten der Schule (Schlüssel, Aufsichten, Zuständigkeiten).</summary>
    public async Task<IReadOnlyList<Personenkurz>> BeschaeftigteSuchenAsync(Guid schuleId, string text, DateOnly tag, int hoechstens = 30, CancellationToken abbruch = default)
    {
        if (Fachregeln.Unscharf.Woerter(text).Count == 0)
        {
            return [];
        }

        var beschaeftigte = db.Gueltig<Beschaeftigung>(tag).Where(b => b.SchuleId == schuleId).Select(b => b.PersonId);
        return await UnscharfAsync(beschaeftigte, text, tag, hoechstens, abbruch);
    }

    private async Task<IReadOnlyList<Personenkurz>> UnscharfAsync(IQueryable<Guid> personen, string text, DateOnly tag, int hoechstens, CancellationToken abbruch)
    {
        var namen = await db.Gueltig<Personenname>(tag).Where(n => personen.Contains(n.PersonId))
            .Select(n => new { n.PersonId, n.Vorname, n.Nachname, n.Rufname }).ToListAsync(abbruch);
        var ids = Fachregeln.Unscharf.Ordnen(text, namen, n => $"{n.Rufname} {n.Vorname} {n.Nachname}", hoechstens).Select(n => n.PersonId).Distinct().ToList();
        var kurz = await KurzAsync(ids, tag, abbruch);
        return ids.Select(i => kurz[i]).ToList();
    }
}
