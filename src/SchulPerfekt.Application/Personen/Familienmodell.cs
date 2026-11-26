using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Personen;

/// <summary>Eine Person oder Organisation mit einer Befugnis für ein Kind und der Begründungskette (FK-02 R5).</summary>
public sealed record Befugte(Guid? PersonId, Guid? OrganisationId, Guid? SorgebeziehungId, string Grundlage, IReadOnlyList<string> Begruendung);

/// <summary>Sorgebeziehung zum Stichtag mit wirksamen Befugnissen (für Anzeige und Wirkungsvorschau).</summary>
public sealed record SorgeStand(
    Guid SorgebeziehungId,
    Guid KindId,
    Guid? PersonId,
    Guid? OrganisationId,
    Sorgeart Art,
    IReadOnlySet<Befugnis> Befugnisse,
    IReadOnlyList<Sperrart> Sperren);

/// <summary>Laut Wechselmodell heute zuständiger Haushalt (Abholung, erster Ansprechpartner) – nur zum Hervorheben (NFA-21).</summary>
public sealed record Zustaendigkeit(Guid HaushaltId, IReadOnlyList<Guid> Erwachsene, string Grundlage);

public sealed record Geschwisterangabe(Guid KindId, Guid GeschwisterId, Geschwisterart Art, Geschwisterherkunft Herkunft, string Begruendung);

/// <summary>
/// Das Familienmodell als einzige Quelle für alles, was Familien betrifft (FK-02, FA-214). Jede Ableitung wird zum Stichtag berechnet
/// (FK-00 R3) und erklärt sich (R5). Nichts davon wird in Fachmodule kopiert (R7).
/// </summary>
public sealed class Familienmodell(Datenbank db)
{
    public const int Volljaehrigkeit = 18;

    public async Task<bool> VolljaehrigAsync(Guid personId, DateOnly tag, CancellationToken abbruch = default)
    {
        var kern = await db.Gueltig<Personenkern>(tag).Where(k => k.PersonId == personId).SingleOrDefaultAsync(abbruch);
        return kern is not null && Lebensalter.Volljaehrig(kern.Geburtsdatum, tag, Volljaehrigkeit);
    }

    /// <summary>Sorgebeziehungen eines Kindes zum Stichtag mit wirksamen Befugnissen (Art, Abweichungen, Sperren, Volljährigkeit).</summary>
    public async Task<IReadOnlyList<SorgeStand>> SorgeAsync(Guid kindId, DateOnly tag, CancellationToken abbruch = default)
    {
        var beziehungen = await db.Q<Sorgebeziehung>().Where(s => s.KindId == kindId).ToListAsync(abbruch);
        var ids = beziehungen.Select(b => b.Id).ToList();
        var versionen = await db.Gueltig<Sorgebeziehungsversion>(tag).Where(v => ids.Contains(v.SorgebeziehungId)).ToListAsync(abbruch);
        var abweichungen = await db.Gueltig<Befugnisabweichung>(tag).Where(a => ids.Contains(a.SorgebeziehungId)).ToListAsync(abbruch);
        var sperren = await db.Gueltig<Sperre>(tag).Where(s => s.KindId == kindId).ToListAsync(abbruch);
        var volljaehrig = await VolljaehrigAsync(kindId, tag, abbruch);

        var ergebnis = new List<SorgeStand>();
        foreach (var b in beziehungen)
        {
            var v = versionen.SingleOrDefault(x => x.SorgebeziehungId == b.Id);
            if (v is null)
            {
                continue;
            }

            var befugnisse = new HashSet<Befugnis>();
            foreach (var befugnis in Enum.GetValues<Befugnis>())
            {
                var standard = Befugnisregel.Standard((SorgeartRegel)v.Art, (BefugnisRegel)befugnis);
                var abweichung = abweichungen.SingleOrDefault(a => a.SorgebeziehungId == b.Id && a.Befugnis == befugnis);
                var hat = abweichung?.Erteilt ?? standard;
                if (volljaehrig && Befugnisregel.EndetMitVolljaehrigkeit((BefugnisRegel)befugnis))
                {
                    hat = false;
                }

                if (hat)
                {
                    befugnisse.Add(befugnis);
                }
            }

            var gegen = b.PersonId is { } pid ? sperren.Where(s => s.GesperrtePersonId == pid).Select(s => s.Art).ToList() : [];
            ergebnis.Add(new SorgeStand(b.Id, kindId, b.PersonId, b.OrganisationId, v.Art, befugnisse, gegen));
        }

        return ergebnis;
    }

    /// <summary>Wer hat für Kind K zum Stichtag die Befugnis B? (minus Sperren, R2; bei Volljährigkeit das Kind selbst, R6)</summary>
    public async Task<IReadOnlyList<Befugte>> BefugteAsync(Guid kindId, Befugnis befugnis, DateOnly tag, CancellationToken abbruch = default)
    {
        var ergebnis = new List<Befugte>();
        if (befugnis is Befugnis.Auskunft or Befugnis.Zustellung or Befugnis.Krankmeldung or Befugnis.Einwilligung
            && await VolljaehrigAsync(kindId, tag, abbruch))
        {
            ergebnis.Add(new Befugte(kindId, null, null, "volljährig", [$"Schüler/in ist am {tag:dd.MM.yyyy} volljährig (FK-02 R6)"]));
        }

        foreach (var s in await SorgeAsync(kindId, tag, abbruch))
        {
            var begruendung = new List<string> { $"Sorgebeziehung „{Befugnisregel.Text((SorgeartRegel)s.Art)}“ gültig am {tag:dd.MM.yyyy}" };
            if (!s.Befugnisse.Contains(befugnis))
            {
                continue;
            }

            var sperrt = befugnis switch
            {
                Befugnis.Abholung => s.Sperren.Contains(Sperrart.Abholverbot),
                Befugnis.Auskunft or Befugnis.Zustellung => s.Sperren.Contains(Sperrart.Auskunftssperre) || s.Sperren.Contains(Sperrart.Kontaktsperre),
                _ => s.Sperren.Count > 0,
            };
            if (sperrt)
            {
                continue;
            }

            begruendung.Add($"Befugnis {befugnis}");
            ergebnis.Add(new Befugte(s.PersonId, s.OrganisationId, s.SorgebeziehungId, Befugnisregel.Text((SorgeartRegel)s.Art), begruendung));
        }

        if (befugnis == Befugnis.Abholung)
        {
            var abholer = await db.Gueltig<Bezugsperson>(tag).Where(b => b.KindId == kindId && b.Funktion == Bezugsfunktion.Abholberechtigt)
                .OrderBy(b => b.Reihenfolge).ToListAsync(abbruch);
            var verbote = await db.Gueltig<Sperre>(tag).Where(s => s.KindId == kindId && s.Art == Sperrart.Abholverbot).Select(s => s.GesperrtePersonId)
                .ToListAsync(abbruch);
            ergebnis.AddRange(abholer.Where(a => !verbote.Contains(a.PersonId))
                .Select(a => new Befugte(a.PersonId, null, null, "abholberechtigte Bezugsperson", ["Bezugsperson „abholberechtigt“"])));
        }

        return ergebnis;
    }

    /// <summary>Darf Person P für Kind K die Befugnis B ausüben? (mit Begründung)</summary>
    public async Task<(bool Darf, string Begruendung)> DarfAsync(Guid personId, Guid kindId, Befugnis befugnis, DateOnly tag, CancellationToken abbruch = default)
    {
        var befugte = await BefugteAsync(kindId, befugnis, tag, abbruch);
        var treffer = befugte.FirstOrDefault(b => b.PersonId == personId);
        if (treffer is not null)
        {
            return (true, string.Join("; ", treffer.Begruendung));
        }

        var gesperrt = await db.Gueltig<Sperre>(tag).AnyAsync(s => s.KindId == kindId && s.GesperrtePersonId == personId, abbruch);
        return (false, gesperrt ? "Besonderheit beim Sorgerecht – bitte Sekretariat fragen" : $"keine Befugnis „{befugnis}“ für dieses Kind");
    }

    /// <summary>Kinder, für die Person P zum Stichtag eine Befugnis hat (Elternportal, FK-01 R5; volljährige Schüler/innen sich selbst).</summary>
    public async Task<IReadOnlyList<Guid>> KinderVonAsync(Guid personId, Befugnis befugnis, DateOnly tag, CancellationToken abbruch = default)
    {
        var kinder = await db.Q<Sorgebeziehung>().Where(s => s.PersonId == personId).Select(s => s.KindId).Distinct().ToListAsync(abbruch);
        var ergebnis = new List<Guid>();
        foreach (var k in kinder)
        {
            if ((await BefugteAsync(k, befugnis, tag, abbruch)).Any(b => b.PersonId == personId))
            {
                ergebnis.Add(k);
            }
        }

        if (await VolljaehrigAsync(personId, tag, abbruch) && await db.Gueltig<Zugehoerigkeit>(tag)
                .AnyAsync(z => z.PersonId == personId && z.Art == Zugehoerigkeitsart.Schueler, abbruch))
        {
            ergebnis.Add(personId);
        }

        return ergebnis;
    }

    /// <summary>
    /// Wer laut Wechselmodell an <paramref name="tag"/> zuständig ist: Ausnahme vor Rhythmus. <c>null</c>, wenn kein Rhythmus hinterlegt ist oder
    /// die Daten nicht zusammenpassen (z. B. Abschnitt verweist auf einen Haushalt ohne Erwachsene) – dann wird nichts hervorgehoben.
    /// </summary>
    public async Task<Zustaendigkeit?> ZustaendigAsync(Guid kindId, DateOnly tag, CancellationToken abbruch = default)
    {
        Guid? haushalt = null;
        string grundlage;
        if (await db.Gueltig<Wechselausnahme>(tag).FirstOrDefaultAsync(a => a.KindId == kindId, abbruch) is { } ausnahme)
        {
            haushalt = ausnahme.HaushaltId;
            grundlage = $"Ausnahme vom Wechselmodell{(string.IsNullOrWhiteSpace(ausnahme.Grund) ? "" : $": {ausnahme.Grund}")}";
        }
        else
        {
            var rhythmus = await db.Gueltig<Wechselrhythmus>(tag).FirstOrDefaultAsync(r => r.KindId == kindId, abbruch);
            if (rhythmus is null || rhythmus.Zyklustage <= 0)
            {
                return null;
            }

            var abschnitte = await db.Gueltig<Wechselabschnitt>(tag).Where(a => a.KindId == kindId).OrderBy(a => a.Zyklustag).ToListAsync(abbruch);
            var tagImZyklus = ((tag.DayNumber - rhythmus.Bezugstag.DayNumber) % rhythmus.Zyklustage + rhythmus.Zyklustage) % rhythmus.Zyklustage;
            var abschnitt = abschnitte.LastOrDefault(a => a.Zyklustag <= tagImZyklus) ?? abschnitte.LastOrDefault();
            if (abschnitt is null)
            {
                return null;
            }

            haushalt = abschnitt.HaushaltId;
            grundlage = "laut Wechselmodell";
        }

        var erwachsene = await db.Gueltig<Haushaltsmitgliedschaft>(tag).Where(h => h.HaushaltId == haushalt && h.Rolle == Haushaltsrolle.Erwachsen)
            .Select(h => h.PersonId).ToListAsync(abbruch);
        return erwachsene.Count == 0 ? null : new Zustaendigkeit(haushalt.Value, erwachsene, grundlage);
    }

    /// <summary>Beschreibung des Rhythmus für die Anzeige, z. B. „wochenweise im Wechsel, Wechsel montags“.</summary>
    public async Task<string?> RhythmusTextAsync(Guid kindId, DateOnly tag, IReadOnlyDictionary<Guid, string> haushaltsnamen, CancellationToken abbruch = default)
    {
        var rhythmus = await db.Gueltig<Wechselrhythmus>(tag).FirstOrDefaultAsync(r => r.KindId == kindId, abbruch);
        if (rhythmus is null)
        {
            return null;
        }

        var abschnitte = await db.Gueltig<Wechselabschnitt>(tag).Where(a => a.KindId == kindId).OrderBy(a => a.Zyklustag).ToListAsync(abbruch);
        var wochentag = rhythmus.Bezugstag.ToString("dddd", System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
        if (rhythmus.Zyklustage == 14 && abschnitte.Count == 2 && abschnitte[0].Zyklustag == 0 && abschnitte[1].Zyklustag == 7)
        {
            return $"wochenweise im Wechsel, Wechsel {wochentag.ToLowerInvariant()}s";
        }

        return $"Zyklus von {rhythmus.Zyklustage} Tagen ab {rhythmus.Bezugstag:dd.MM.yyyy}: "
               + string.Join(", ", abschnitte.Select(a => $"ab Tag {a.Zyklustag + 1} {haushaltsnamen.GetValueOrDefault(a.HaushaltId, "Haushalt")}"));
    }

    /// <summary>Notfallkontakte in Reihenfolge: Sorgeberechtigte mit Auskunft, dann Bezugspersonen „Notfall“.</summary>
    public async Task<IReadOnlyList<(Guid PersonId, string Funktion)>> NotfallkontakteAsync(Guid kindId, DateOnly tag, CancellationToken abbruch = default)
    {
        var sorge = (await BefugteAsync(kindId, Befugnis.Auskunft, tag, abbruch)).Where(b => b.PersonId is { } p && p != kindId)
            .Select(b => (b.PersonId!.Value, b.Grundlage)).ToList();
        var notfall = await db.Gueltig<Bezugsperson>(tag).Where(b => b.KindId == kindId && b.Funktion == Bezugsfunktion.Notfallkontakt)
            .OrderBy(b => b.Reihenfolge).Select(b => b.PersonId).ToListAsync(abbruch);
        return [.. sorge, .. notfall.Select(p => (p, "Notfallkontakt"))];
    }

    /// <summary>Bestätigte Geschwister mit gültiger Zugehörigkeit zur Schule bzw. externer Schulzugehörigkeit (FK-02 Ableitungen, R4).</summary>
    public async Task<IReadOnlyList<Geschwisterangabe>> GeschwisterAsync(Guid kindId, DateOnly tag, Guid? anSchuleId = null, CancellationToken abbruch = default)
    {
        var beziehungen = await db.Gueltig<Geschwisterbeziehung>(tag).Where(g => g.KindAId == kindId || g.KindBId == kindId).ToListAsync(abbruch);
        var ergebnis = new List<Geschwisterangabe>();
        foreach (var g in beziehungen)
        {
            var anderes = g.KindAId == kindId ? g.KindBId : g.KindAId;
            if (anSchuleId is { } schule)
            {
                var anDerSchule = await db.Gueltig<Zugehoerigkeit>(tag)
                    .AnyAsync(z => z.PersonId == anderes && z.SchuleId == schule && z.Art == Zugehoerigkeitsart.Schueler, abbruch);
                if (!anDerSchule)
                {
                    continue;
                }
            }

            var extern_ = g.Herkunft == Geschwisterherkunft.Extern
                ? await db.Gueltig<ExterneSchulzugehoerigkeit>(tag).Where(e => e.PersonId == anderes).SingleOrDefaultAsync(abbruch)
                : null;
            if (g.Herkunft == Geschwisterherkunft.Extern && extern_ is null)
            {
                continue; // Nachweis abgelaufen (R4)
            }

            ergebnis.Add(new Geschwisterangabe(kindId, anderes, g.Art, g.Herkunft,
                extern_ is null ? $"bestätigte Geschwisterbeziehung ({g.Art})" : $"Geschwister an {extern_.Schulname}, Nachweis bis {extern_.GueltigBis:dd.MM.yyyy}"));
        }

        return ergebnis;
    }

    /// <summary>Geschwistervorschläge (R3): gemeinsame sorgeberechtigte Person oder gemeinsamer Haushalt, noch nicht bestätigt.</summary>
    public async Task<IReadOnlyList<(Guid KindA, Guid KindB, string Grund)>> GeschwistervorschlaegeAsync(Guid kindId, DateOnly tag, CancellationToken abbruch = default)
    {
        var eltern = await db.Q<Sorgebeziehung>().Where(s => s.KindId == kindId && s.PersonId != null).Select(s => s.PersonId!.Value).ToListAsync(abbruch);
        var ueberEltern = await db.Q<Sorgebeziehung>().Where(s => s.PersonId != null && eltern.Contains(s.PersonId.Value) && s.KindId != kindId)
            .Select(s => s.KindId).Distinct().ToListAsync(abbruch);
        var haushalte = await db.Gueltig<Haushaltsmitgliedschaft>(tag).Where(h => h.PersonId == kindId).Select(h => h.HaushaltId).ToListAsync(abbruch);
        var ueberHaushalt = await db.Gueltig<Haushaltsmitgliedschaft>(tag)
            .Where(h => haushalte.Contains(h.HaushaltId) && h.PersonId != kindId && h.Rolle == Haushaltsrolle.Kind).Select(h => h.PersonId).ToListAsync(abbruch);
        var bekannt = await db.Gueltig<Geschwisterbeziehung>(tag).Where(g => g.KindAId == kindId || g.KindBId == kindId)
            .Select(g => g.KindAId == kindId ? g.KindBId : g.KindAId).ToListAsync(abbruch);
        return ueberEltern.Select(k => (k, "gemeinsame sorgeberechtigte Person"))
            .Concat(ueberHaushalt.Select(k => (k, "gemeinsamer Haushalt")))
            .Where(x => !bekannt.Contains(x.k))
            .GroupBy(x => x.k)
            .Select(g => (kindId, g.Key, string.Join(", ", g.Select(x => x.Item2).Distinct())))
            .ToList();
    }
}
