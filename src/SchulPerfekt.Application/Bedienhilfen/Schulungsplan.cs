using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Querschnitt;

namespace SchulPerfekt.Application.Bedienhilfen;

/// <summary>Tour aus dem Katalog der Oberfläche (Touren sind Daten im Repository, FK-11 R9).</summary>
public sealed record Tourangabe(string Id, string Titel, IReadOnlyList<string> Rollen, int Minuten, string Start);

/// <summary>Zugriff auf den Tourkatalog; die Oberfläche stellt ihn bereit.</summary>
public interface ITourverzeichnis
{
    IReadOnlyList<Tourangabe> Alle();
}

/// <summary>Stand einer Zuweisung für die Schulleitung: nur Zahlen, und erst ab der Mindestgröße (FA-3215).</summary>
public sealed record Zuweisungsstand(Guid Id, string TourId, string Titel, string Zielgruppe, DateOnly Frist, int Personen, int? Abgeschlossen, int Mindestgroesse);

/// <summary>
/// Schulungsverwaltung (FA-3215, UC-3208): Die Schulleitung weist Touren mit Frist zu; sie gelten für alle Beschäftigten mit einer Rolle der Tour
/// und erscheinen bei ihnen in „Was als Nächstes?“, bis die Tour abgeschlossen ist. Der Fortschritt ist für die Schulleitung nur als Anzahl
/// sichtbar und erst ab k Personen (Schulregel „Statistik.Mindestzellgroesse“); wer welche Tour gemacht hat, sieht nur die Person selbst.
/// </summary>
public sealed class SchulungsplanDienst(Datenbank db, Ausfuehrung ausfuehrung, Rechtepruefer rechte, Schulregeln regeln, ITourverzeichnis touren)
{
    private async Task LeitungAsync()
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Systemverwaltung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Touren zuweisen dürfen Schulleitung und Systemverwaltung.", "Schulleitung");
        }
    }

    public async Task<Guid> ZuweisenAsync(string tourId, DateOnly frist, CancellationToken abbruch = default)
    {
        await LeitungAsync();
        var tour = touren.Alle().SingleOrDefault(t => t.Id == tourId) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Tour gibt es nicht.");
        if (frist < ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Die Frist liegt in der Vergangenheit.");
        }

        if (await db.Q<Tourzuweisung>().AnyAsync(z => z.SchuleId == ausfuehrung.Schule && z.TourId == tour.Id && z.AufgehobenAm == null, abbruch))
        {
            throw new FachlicherFehler("DOPPELT", $"„{tour.Titel}“ ist schon zugewiesen.");
        }

        var z = new Tourzuweisung { SchuleId = ausfuehrung.Schule, TourId = tour.Id, ZugewiesenAm = ausfuehrung.Heute, Frist = frist };
        db.Add(z);
        await db.SaveChangesAsync(abbruch);
        return z.Id;
    }

    public async Task AufhebenAsync(Guid zuweisung, CancellationToken abbruch = default)
    {
        await LeitungAsync();
        var z = await db.Q<Tourzuweisung>().SingleOrDefaultAsync(x => x.Id == zuweisung && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Zuweisung gibt es nicht.");
        z.AufgehobenAm ??= ausfuehrung.Heute;
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Beschäftigte der Schule mit den Texten ihrer wirksamen Rollen.</summary>
    private async Task<Dictionary<Guid, HashSet<string>>> RollentexteAsync(CancellationToken abbruch)
    {
        var heute = ausfuehrung.Heute;
        var personen = await db.Gueltig<Beschaeftigung>(heute).Where(b => b.SchuleId == ausfuehrung.Schule).Select(b => b.PersonId).Distinct().ToListAsync(abbruch);
        var ergebnis = new Dictionary<Guid, HashSet<string>>();
        foreach (var p in personen)
        {
            ergebnis[p] = (await rechte.RollenAsync(p, ausfuehrung.Schule, heute, abbruch)).Select(r => Berechtigungen.Text(r.Rolle)).ToHashSet();
        }

        return ergebnis;
    }

    public async Task<IReadOnlyList<Zuweisungsstand>> UebersichtAsync(CancellationToken abbruch = default)
    {
        await LeitungAsync();
        var k = (await regeln.WertAsync(ausfuehrung.Schule, SmartStatistikDienst.Mindestzellgroesse, ausfuehrung.Heute, abbruch)).AlsZahl;
        var zuweisungen = await db.Q<Tourzuweisung>().Where(z => z.SchuleId == ausfuehrung.Schule && z.AufgehobenAm == null).OrderBy(z => z.Frist).ToListAsync(abbruch);
        if (zuweisungen.Count == 0)
        {
            return [];
        }

        var katalog = touren.Alle().ToDictionary(t => t.Id);
        var rollen = await RollentexteAsync(abbruch);
        var ids = zuweisungen.Select(z => z.TourId).ToList();
        var personen = rollen.Keys.ToList();
        var fertig = (await db.Q<Lernstand>().Where(l => ids.Contains(l.TourId) && personen.Contains(l.PersonId) && l.Status == Tourstatus.Abgeschlossen)
            .Select(l => new { l.TourId, l.PersonId }).Distinct().ToListAsync(abbruch)).ToLookup(x => x.TourId, x => x.PersonId);
        return zuweisungen.Select(z =>
        {
            var t = katalog.GetValueOrDefault(z.TourId);
            var gruppe = t is null ? [] : rollen.Where(r => r.Value.Overlaps(t.Rollen)).Select(r => r.Key).ToHashSet();
            var anzahl = fertig[z.TourId].Count(gruppe.Contains);
            return new Zuweisungsstand(z.Id, z.TourId, t?.Titel ?? z.TourId, t is null ? "" : string.Join(", ", t.Rollen), z.Frist, gruppe.Count,
                gruppe.Count >= k ? anzahl : null, k);
        }).ToList();
    }

    /// <summary>Zugewiesene, noch nicht abgeschlossene Touren der angemeldeten Person.</summary>
    public async Task<IReadOnlyList<(Tourangabe Tour, DateOnly Frist)>> MeineAsync(CancellationToken abbruch = default)
    {
        if (ausfuehrung.SchuleId is null || ausfuehrung.PersonId is null)
        {
            return [];
        }

        var zuweisungen = await db.Q<Tourzuweisung>().Where(z => z.SchuleId == ausfuehrung.Schule && z.AufgehobenAm == null).ToListAsync(abbruch);
        if (zuweisungen.Count == 0)
        {
            return [];
        }

        var meine = (await rechte.EigeneRollenAsync(abbruch)).Select(r => Berechtigungen.Text(r.Rolle)).ToHashSet();
        var person = ausfuehrung.Person;
        var fertig = await db.Q<Lernstand>().Where(l => l.PersonId == person && l.Status == Tourstatus.Abgeschlossen).Select(l => l.TourId).Distinct().ToListAsync(abbruch);
        var katalog = touren.Alle().ToDictionary(t => t.Id);
        return zuweisungen.Where(z => !fertig.Contains(z.TourId) && katalog.TryGetValue(z.TourId, out var t) && t.Rollen.Any(meine.Contains))
            .Select(z => (katalog[z.TourId], z.Frist)).ToList();
    }
}

/// <summary>Zugewiesene Touren in „Was als Nächstes?“ (FA-3215).</summary>
public sealed class SchulungsQuelle(SchulungsplanDienst plan) : IAnstehendQuelle
{
    public async Task<IReadOnlyList<AnstehenderSchritt>> AnstehendAsync(CancellationToken abbruch) =>
        (await plan.MeineAsync(abbruch)).Select(x => new AnstehenderSchritt("Schulung", $"Tour „{x.Tour.Titel}“ ({x.Tour.Minuten} min)",
            $"von der Schulleitung zugewiesen, bis {x.Frist:dd.MM.}", $"{x.Tour.Start}?tour={x.Tour.Id}", Schulzeit.AlsUtc(x.Frist, new TimeOnly(18, 0)), 80)).ToList();
}

/// <summary>Ohne Oberfläche (Tests, Werkzeuge) gibt es keine Touren.</summary>
public sealed class LeeresTourverzeichnis : ITourverzeichnis
{
    public IReadOnlyList<Tourangabe> Alle() => [];
}
