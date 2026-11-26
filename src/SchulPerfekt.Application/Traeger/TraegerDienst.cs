using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Application.Traeger;

/// <summary>
/// Arbeit über Schulgrenzen hinweg (Schulträger, Schulaufsicht): welche Schulen eine Person mit einer Rolle betreut, und Ausführung je Schule
/// mit deren Mandantenbindung – so greifen Rechteprüfung und Row-Level Security wie in der Schule selbst.
/// </summary>
public static class Schulbezug
{
    public static async Task<IReadOnlyList<(Guid Id, string Name)>> SchulenAsync(Datenbank db, Ausfuehrung ausfuehrung, Rolle rolle, CancellationToken abbruch)
    {
        var bisher = ausfuehrung.SchuleId;
        try
        {
            // nur die eigenen Rollenvergaben, deshalb ohne Schulbindung lesbar
            ausfuehrung.SchuleId = null;
            var ich = ausfuehrung.Person;
            var ids = await db.Gueltig<Rollenvergabe>(ausfuehrung.Heute).Where(r => r.PersonId == ich && r.Rolle == rolle).Select(r => r.SchuleId).Distinct().ToListAsync(abbruch);
            return (await (from s in db.Q<Domain.Mandanten.Schule>().Where(s => ids.Contains(s.Id) && s.Kontext == Ausfuehrungskontext.Echtbetrieb)
                           join a in db.Gueltig<Domain.Mandanten.Schulangaben>(ausfuehrung.Heute) on s.Id equals a.SchuleId
                           select new { s.Id, a.Name }).ToListAsync(abbruch))
                .OrderBy(s => s.Name, StringComparer.CurrentCulture).Select(s => (s.Id, s.Name)).ToList();
        }
        finally
        {
            ausfuehrung.SchuleId = bisher;
        }
    }

    public static async Task<T> InSchuleAsync<T>(Ausfuehrung ausfuehrung, Guid schule, Func<Task<T>> arbeit)
    {
        var bisher = ausfuehrung.SchuleId;
        try
        {
            ausfuehrung.SchuleId = schule;
            return await arbeit();
        }
        finally
        {
            ausfuehrung.SchuleId = bisher;
        }
    }
}

public sealed record Schulkennzahlen(Guid SchuleId, string Schule, int Schueler, int Klassen, int Ganztag, IReadOnlyList<Statistikzeile> Jahrgaenge, int OffeneMaengel,
    int DringendeMaengel, int FaelligePruefungen);

/// <summary>Mangel für den Träger: ohne meldende Person (Datensparsamkeit), mit Schule.</summary>
public sealed record Traegermangel(Guid SchuleId, string Schule, Guid MangelId, string Titel, string? Ort, Dringlichkeit Dringlichkeit, DateTimeOffset Zeitpunkt, Mangelstatus Status,
    string? Bemerkung);

public sealed record Prognosezeile(int Schuljahr, IReadOnlyList<(int Jahrgang, int Kinder)> Jahrgaenge, int Gesamt, int Zuege);

/// <summary>
/// Trägerportal (Modul 18, FA-1802, FA-1803, UC-1802, UC-1803): je betreuter Schule Schülerzahlen je Jahrgang, Klassen, Ganztag, Gebäude
/// (offene Mängel, fällige Prüfungen) und eine einfache Prognose. Alles zur Laufzeit, nur Zahlen bzw. Gebäudedaten – keine Namen von Kindern.
/// Die Rechte prüfen die Dienste der jeweiligen Schule (Rolle „Schulträger“: Statistik lesen, Gebäude pflegen).
/// </summary>
public sealed class TraegerDienst(Datenbank db, Ausfuehrung ausfuehrung, StatistikDienst statistik, GebaeudeDienst gebaeude)
{
    /// <summary>Klassenfrequenzrichtwert für die Zügigkeit in der Prognose ⚑ (Landesrecht, NRW Grundschule 25, prüfen).</summary>
    public const int Richtwert = 25;

    public async Task<IReadOnlyList<(Guid Id, string Name)>> SchulenAsync(CancellationToken abbruch = default)
    {
        var schulen = await Schulbezug.SchulenAsync(db, ausfuehrung, Rolle.Schultraeger, abbruch);
        return schulen.Count == 0
            ? throw new FachlicherFehler("KEIN_RECHT", "Das Trägerportal sehen Personen mit der Rolle „Schulträger“ für mindestens eine Schule.", "Systemverwaltung der Schule")
            : schulen;
    }

    public async Task<IReadOnlyList<Schulkennzahlen>> KennzahlenAsync(CancellationToken abbruch = default)
    {
        var liste = new List<Schulkennzahlen>();
        foreach (var (id, name) in await SchulenAsync(abbruch))
        {
            liste.Add(await Schulbezug.InSchuleAsync(ausfuehrung, id, async () =>
            {
                var amtlich = await statistik.AmtlichAsync(ausfuehrung.Heute, abbruch);
                var klassen = await db.Q<Domain.Stundenplan.Lerngruppe>().Where(g => g.SchuleId == id && g.Art == Domain.Stundenplan.Lerngruppenart.Klasse)
                    .Join(db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(ausfuehrung.Heute), g => g.Id, a => a.LerngruppeId, (g, a) => g.Id).CountAsync(abbruch);
                var maengel = await gebaeude.MaengelAsync(true, abbruch);
                var fristen = await gebaeude.FristenAsync(abbruch);
                return new Schulkennzahlen(id, name, amtlich.Zeilen.Sum(z => z.Gesamt), klassen, amtlich.Zeilen.Sum(z => z.Ganztag), amtlich.Zeilen,
                    maengel.Count, maengel.Count(m => m.Dringlichkeit == Dringlichkeit.Sofort), fristen.Count(f => f.Ueberfaellig));
            }));
        }

        return liste;
    }

    /// <summary>Offene Gebäudemängel aller betreuten Schulen gebündelt (UC-1803), dringendste zuerst.</summary>
    public async Task<IReadOnlyList<Traegermangel>> MaengelAsync(CancellationToken abbruch = default)
    {
        var liste = new List<Traegermangel>();
        foreach (var (id, name) in await SchulenAsync(abbruch))
        {
            liste.AddRange(await Schulbezug.InSchuleAsync(ausfuehrung, id, async () => (await gebaeude.MaengelAsync(true, abbruch))
                .Select(m => new Traegermangel(id, name, m.Id, m.Titel, m.Ort, m.Dringlichkeit, m.Zeitpunkt, m.Status, m.Bemerkung)).ToList()));
        }

        return liste.OrderByDescending(m => m.Dringlichkeit).ThenBy(m => m.Zeitpunkt).ToList();
    }

    /// <summary>Status eines Mangels aus Sicht des Trägers setzen (Auftrag vergeben = „in Arbeit“, erledigt); die Schule sieht es sofort.</summary>
    public async Task MangelStatusAsync(Guid schule, Guid mangel, Mangelstatus status, string? bemerkung, CancellationToken abbruch = default)
    {
        if ((await SchulenAsync(abbruch)).All(s => s.Id != schule))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Diese Schule betreuen Sie nicht als Träger.");
        }

        await Schulbezug.InSchuleAsync(ausfuehrung, schule, async () =>
        {
            await gebaeude.StatusAsync(mangel, status, bemerkung, abbruch);
            return true;
        });
    }

    /// <summary>
    /// Schülerzahlprognose (FA-1803) für die nächsten Schuljahre: Jahrgänge rücken auf (Übergangsquote 1 ⚑, Wiederholungen und Zuzüge nicht
    /// geschätzt), Jahrgang 1 aus der Zahl der Anmeldungen bzw. dem Mittel der vorhandenen Jahrgänge; Zügigkeit über den Richtwert.
    /// Einwohnerdaten (Import) offen.
    /// </summary>
    public async Task<IReadOnlyList<Prognosezeile>> PrognoseAsync(Guid schule, int jahre = 4, CancellationToken abbruch = default)
    {
        if ((await SchulenAsync(abbruch)).All(s => s.Id != schule))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Diese Schule betreuen Sie nicht als Träger.");
        }

        return await Schulbezug.InSchuleAsync(ausfuehrung, schule, async () =>
        {
            var heute = ausfuehrung.Heute;
            var zeilen = (await statistik.AmtlichAsync(heute, abbruch)).Zeilen.ToDictionary(z => z.Jahrgang, z => z.Gesamt);
            var hoechster = zeilen.Keys.DefaultIfEmpty(4).Max();
            var verfahren = await db.Q<Domain.Aufnahme.Aufnahmeverfahren>().Where(v => v.SchuleId == schule).OrderByDescending(v => v.Id).Select(v => (Guid?)v.Id)
                .FirstOrDefaultAsync(abbruch);
            var anmeldungen = verfahren is null ? 0 : await db.Q<Domain.Aufnahme.Anmeldung>().CountAsync(a => a.VerfahrenId == verfahren, abbruch);
            var einschulung = anmeldungen > 0 ? anmeldungen : (int)Math.Round(zeilen.Values.DefaultIfEmpty(0).Average());
            var startjahr = heute.Month >= 8 ? heute.Year : heute.Year - 1;
            var stand = Enumerable.Range(1, hoechster).ToDictionary(j => j, j => zeilen.GetValueOrDefault(j));
            var liste = new List<Prognosezeile>();
            for (var i = 1; i <= Math.Clamp(jahre, 1, 8); i++)
            {
                stand = Enumerable.Range(1, hoechster).ToDictionary(j => j, j => j == 1 ? einschulung : stand[j - 1]);
                liste.Add(new Prognosezeile(startjahr + i, stand.Select(x => (x.Key, x.Value)).ToList(), stand.Values.Sum(),
                    stand.Values.Max(n => (int)Math.Ceiling(n / (double)Richtwert))));
            }

            return (IReadOnlyList<Prognosezeile>)liste;
        });
    }
}
