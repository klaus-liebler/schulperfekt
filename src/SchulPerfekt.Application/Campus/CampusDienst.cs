using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Campus;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Application.Campus;

public sealed record Ausweiszeile(Guid Id, Guid PersonId, string Name, string? Klasse, string Kennung, DateOnly AusgestelltAm, DateOnly GueltigBis, DateOnly? GesperrtAm,
    string? Sperrgrund)
{
    public bool Gueltig(DateOnly heute) => GesperrtAm is null && heute <= GueltigBis;
}

/// <summary>Ergebnis eines Lesegeräts: gültig oder mit Grund abgelehnt; Name und Klasse nur bei gültigem Ausweis.</summary>
public sealed record Ausweispruefung(bool Gueltig, string Grund, Guid? PersonId, string? Name, string? Klasse);

public sealed record Besuchszeile(Guid Id, string Name, string Anlass, string? Gastgeber, DateOnly Tag, DateTimeOffset? Ankunft, DateTimeOffset? Abschied, int? Besucherausweis)
{
    public bool ImHaus => Ankunft is not null && Abschied is null;
}

public sealed record Schliessfachzeile(Guid Id, string Nummer, string Ort, string? Schloss, Guid? VergabeId, string? Person, string? Klasse, DateOnly? Seit);

public sealed record Wartezeile(Guid Id, Guid PersonId, string Name, string? Klasse, DateOnly Eingang);

/// <summary>
/// Campus (Modul 25, erste Version): digitaler Ausweis mit Sperre und Prüfung durch Lesegeräte (FA-2501), Besucher mit Voranmeldung, Besucherausweis,
/// Anwesenheit im Notfall-Lagebild und kurzer Löschfrist (FA-2502), Schließfächer mit Warteliste und Rückgabe (FA-2503).
/// </summary>
public sealed class CampusDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis)
{
    /// <summary>Löschfrist für Besuche ⚑ Schulregel.</summary>
    public const int BesuchLoeschfristTage = 14;

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    private Task Recht(Taetigkeit t, CancellationToken abbruch) => rechte.SicherstellenAsync(t, Datenkategorie.Campus, Schulbereich, abbruch);

    // ---------- Ausweis (FA-2501) ----------

    /// <summary>Ausweis ausstellen; ein vorhandener gültiger Ausweis wird dabei gesperrt (Neuausstellung, z. B. bei Verlust). Gültig bis Ende Juli des Schuljahres.</summary>
    public async Task<string> AusweisAusstellenAsync(Guid person, string? grundNeuausstellung = null, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Erfassen, abbruch);
        var heute = ausfuehrung.Heute;
        foreach (var alt in await db.Q<Ausweis>().Where(a => a.SchuleId == ausfuehrung.Schule && a.PersonId == person && a.GesperrtAm == null).ToListAsync(abbruch))
        {
            alt.GesperrtAm = heute;
            alt.Sperrgrund = string.IsNullOrWhiteSpace(grundNeuausstellung) ? "Neuausstellung" : grundNeuausstellung.Trim();
        }

        var ende = new DateOnly(heute.Month >= 8 ? heute.Year + 1 : heute.Year, 7, 31);
        var a = new Ausweis { SchuleId = ausfuehrung.Schule, PersonId = person, Kennung = Kennung(), AusgestelltAm = heute, GueltigBis = ende };
        db.Add(a);
        var v = vorgaenge.Neu("Ausweis ausgestellt");
        vorgaenge.Bezug(v, "Person", person);
        await db.SaveChangesAsync(abbruch);
        return a.Kennung;
    }

    public async Task AusweisSperrenAsync(Guid ausweis, string grund, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Aendern, abbruch);
        if (string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Grund angeben, z. B. „verloren“.");
        }

        var a = await db.Q<Ausweis>().SingleOrDefaultAsync(x => x.Id == ausweis && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Ausweis gibt es nicht.");
        a.GesperrtAm ??= ausfuehrung.Heute;
        a.Sperrgrund = grund.Trim();
        vorgaenge.Neu("Ausweis gesperrt");
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Ausweiszeile>> AusweiseAsync(bool auchGesperrte = false, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Lesen, abbruch);
        var liste = await db.Q<Ausweis>().Where(a => a.SchuleId == ausfuehrung.Schule && (auchGesperrte || a.GesperrtAm == null)).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Select(a => a.PersonId).Distinct(), ausfuehrung.Heute, abbruch);
        return liste.Select(a => new Ausweiszeile(a.Id, a.PersonId, namen.TryGetValue(a.PersonId, out var p) ? p.Anzeigename : "?", p?.Klasse, a.Kennung, a.AusgestelltAm,
                a.GueltigBis, a.GesperrtAm, a.Sperrgrund))
            .OrderBy(z => z.Klasse).ThenBy(z => z.Name, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Lesegerät: Kennung prüfen (gesperrt, abgelaufen, unbekannt); keine Protokollierung des Zwecks.</summary>
    public async Task<Ausweispruefung> PruefenAsync(string kennung, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Lesen, abbruch);
        return await AusweisPruefenOhneRechtAsync(kennung, abbruch);
    }

    /// <summary>Prüfung für andere Dienste, die ihr eigenes Recht schon geprüft haben (Mensaausgabe).</summary>
    internal async Task<Ausweispruefung> AusweisPruefenOhneRechtAsync(string kennung, CancellationToken abbruch)
    {
        var k = Normalisieren(kennung);
        var a = await db.Q<Ausweis>().SingleOrDefaultAsync(x => x.SchuleId == ausfuehrung.Schule && x.Kennung == k, abbruch);
        if (a is null)
        {
            return new(false, "Unbekannter Ausweis.", null, null, null);
        }

        if (a.GesperrtAm is not null)
        {
            return new(false, $"Ausweis gesperrt ({a.Sperrgrund}).", null, null, null);
        }

        if (ausfuehrung.Heute > a.GueltigBis)
        {
            return new(false, "Ausweis abgelaufen.", null, null, null);
        }

        var p = await verzeichnis.KurzAsync(a.PersonId, ausfuehrung.Heute, abbruch);
        return new(true, "gültig", a.PersonId, p.Anzeigename, p.Klasse);
    }

    public static string Normalisieren(string kennung) => new((kennung ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static string Kennung()
    {
        const string zeichen = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(RandomNumberGenerator.GetBytes(12).Select(b => zeichen[b % zeichen.Length]).ToArray());
    }

    // ---------- Besucher (FA-2502) ----------

    /// <summary>Besuch voranmelden (Tag in der Zukunft) oder direkt am Empfang anmelden (heute, mit Ankunft und Besucherausweis).</summary>
    public async Task<Guid> BesuchAsync(string name, string anlass, Guid? gastgeber, DateOnly tag, bool jetztDa, int? besucherausweis = null, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Erfassen, abbruch);
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(anlass))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Name und Anlass angeben.");
        }

        if (tag < ausfuehrung.Heute || jetztDa && tag != ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Anmelden lässt sich nur für heute; voranmelden nur für einen kommenden Tag.");
        }

        var b = new Besuch
        {
            SchuleId = ausfuehrung.Schule, Name = name.Trim(), Anlass = anlass.Trim(), GastgeberId = gastgeber, Tag = tag, LoeschenAb = tag.AddDays(BesuchLoeschfristTage),
        };
        db.Add(b);
        if (jetztDa)
        {
            await AnkunftIntern(b, besucherausweis, abbruch);
        }

        vorgaenge.Neu(jetztDa ? "Besuch angemeldet" : "Besuch vorangemeldet");
        await db.SaveChangesAsync(abbruch);
        return b.Id;
    }

    public async Task AnkunftAsync(Guid besuch, int? besucherausweis = null, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Aendern, abbruch);
        var b = await BesuchLadenAsync(besuch, abbruch);
        if (b.Tag != ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", $"Dieser Besuch ist für den {b.Tag:dd.MM.yyyy} angemeldet.");
        }

        await AnkunftIntern(b, besucherausweis, abbruch);
        vorgaenge.Neu("Besuch eingetroffen");
        await db.SaveChangesAsync(abbruch);
    }

    private async Task AnkunftIntern(Besuch b, int? besucherausweis, CancellationToken abbruch)
    {
        if (besucherausweis is { } nr)
        {
            var heute = ausfuehrung.Heute;
            if (await db.Q<Besuch>().AnyAsync(x => x.SchuleId == ausfuehrung.Schule && x.Tag == heute && x.Besucherausweis == nr && x.Ankunft != null && x.Abschied == null, abbruch))
            {
                throw new FachlicherFehler("AUSWEIS_VERGEBEN", $"Besucherausweis {nr} ist gerade ausgegeben.");
            }
        }

        b.Ankunft ??= ausfuehrung.Jetzt;
        b.Besucherausweis = besucherausweis ?? b.Besucherausweis;
    }

    public async Task AbschiedAsync(Guid besuch, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Aendern, abbruch);
        var b = await BesuchLadenAsync(besuch, abbruch);
        if (b.Ankunft is null)
        {
            throw new FachlicherFehler("NICHT_DA", "Dieser Besuch ist noch nicht eingetroffen.");
        }

        b.Abschied ??= ausfuehrung.Jetzt;
        vorgaenge.Neu("Besuch abgemeldet");
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<Besuch> BesuchLadenAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Besuch>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Besuch gibt es nicht.");

    /// <summary>Besuche heute und angekündigte der nächsten Tage; abgelaufene (Löschfrist) werden dabei entfernt.</summary>
    public async Task<IReadOnlyList<Besuchszeile>> BesucheAsync(CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Lesen, abbruch);
        var heute = ausfuehrung.Heute;
        var abgelaufen = await db.Q<Besuch>().Where(b => b.SchuleId == ausfuehrung.Schule && b.LoeschenAb < heute).ToListAsync(abbruch);
        if (abgelaufen.Count > 0)
        {
            db.RemoveRange(abgelaufen);
            await db.SaveChangesAsync(abbruch);
        }

        var liste = await db.Q<Besuch>().Where(b => b.SchuleId == ausfuehrung.Schule && (b.Tag >= heute || b.Ankunft != null && b.Abschied == null))
            .OrderBy(b => b.Tag).ThenBy(b => b.Ankunft).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Where(b => b.GastgeberId is not null).Select(b => b.GastgeberId!.Value).Distinct(), heute, abbruch);
        return liste.Select(b => new Besuchszeile(b.Id, b.Name, b.Anlass, b.GastgeberId is { } g && namen.TryGetValue(g, out var p) ? p.Anzeigename : null, b.Tag, b.Ankunft,
            b.Abschied, b.Besucherausweis)).ToList();
    }

    /// <summary>Besucher, die gerade im Haus sind – für das Notfall-Lagebild (alle Beschäftigten mit Leserecht).</summary>
    public async Task<IReadOnlyList<Besuchszeile>> ImHausAsync(CancellationToken abbruch = default) =>
        (await BesucheAsync(abbruch)).Where(b => b.ImHaus).ToList();

    // ---------- Schließfächer (FA-2503) ----------

    public async Task<Guid> SchliessfachAsync(string nummer, string ort, string? schloss, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Erfassen, abbruch);
        if (string.IsNullOrWhiteSpace(nummer) || string.IsNullOrWhiteSpace(ort))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Nummer und Ort angeben.");
        }

        var n = nummer.Trim();
        if (await db.Q<Schliessfach>().AnyAsync(f => f.SchuleId == ausfuehrung.Schule && f.Nummer == n, abbruch))
        {
            throw new FachlicherFehler("DOPPELT", $"Fach {n} gibt es schon.");
        }

        var f = new Schliessfach { SchuleId = ausfuehrung.Schule, Nummer = n, Ort = ort.Trim(), Schloss = string.IsNullOrWhiteSpace(schloss) ? null : schloss.Trim() };
        db.Add(f);
        await db.SaveChangesAsync(abbruch);
        return f.Id;
    }

    public async Task<IReadOnlyList<Schliessfachzeile>> SchliessfaecherAsync(CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Lesen, abbruch);
        var faecher = await db.Q<Schliessfach>().Where(f => f.SchuleId == ausfuehrung.Schule).ToListAsync(abbruch);
        var ids = faecher.Select(f => f.Id).ToList();
        var vergaben = await db.Q<Schliessfachvergabe>().Where(v => ids.Contains(v.SchliessfachId) && v.ZurueckAm == null).ToDictionaryAsync(v => v.SchliessfachId, abbruch);
        var namen = await verzeichnis.KurzAsync(vergaben.Values.Select(v => v.PersonId).Distinct(), ausfuehrung.Heute, abbruch);
        return faecher.Select(f =>
            {
                var v = vergaben.GetValueOrDefault(f.Id);
                var p = v is null ? null : namen.GetValueOrDefault(v.PersonId);
                return new Schliessfachzeile(f.Id, f.Nummer, f.Ort, f.Schloss, v?.Id, p?.Anzeigename, p?.Klasse, v?.Von);
            })
            .OrderBy(z => z.Ort).ThenBy(z => z.Nummer.Length).ThenBy(z => z.Nummer, StringComparer.Ordinal).ToList();
    }

    public async Task WunschAsync(Guid person, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Erfassen, abbruch);
        if (await db.Q<Schliessfachwunsch>().AnyAsync(w => w.SchuleId == ausfuehrung.Schule && w.PersonId == person && w.ErledigtAm == null, abbruch))
        {
            throw new FachlicherFehler("DOPPELT", "Diese Person steht schon auf der Warteliste.");
        }

        db.Add(new Schliessfachwunsch { SchuleId = ausfuehrung.Schule, PersonId = person, Eingang = ausfuehrung.Heute });
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Wartezeile>> WartelisteAsync(CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Lesen, abbruch);
        var liste = await db.Q<Schliessfachwunsch>().Where(w => w.SchuleId == ausfuehrung.Schule && w.ErledigtAm == null).OrderBy(w => w.Eingang).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Select(w => w.PersonId), ausfuehrung.Heute, abbruch);
        return liste.Select(w => new Wartezeile(w.Id, w.PersonId, namen.TryGetValue(w.PersonId, out var p) ? p.Anzeigename : "?", p?.Klasse, w.Eingang)).ToList();
    }

    /// <summary>Fach vergeben; ein offener Wunsch der Person auf der Warteliste ist damit erledigt.</summary>
    public async Task VergebenAsync(Guid fach, Guid person, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Aendern, abbruch);
        var f = await db.Q<Schliessfach>().SingleOrDefaultAsync(x => x.Id == fach && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Fach gibt es nicht.");
        if (await db.Q<Schliessfachvergabe>().AnyAsync(v => v.SchliessfachId == fach && v.ZurueckAm == null, abbruch))
        {
            throw new FachlicherFehler("BELEGT", $"Fach {f.Nummer} ist belegt.");
        }

        if (await db.Q<Schliessfachvergabe>().AnyAsync(v => v.PersonId == person && v.ZurueckAm == null
                && db.Q<Schliessfach>().Any(x => x.Id == v.SchliessfachId && x.SchuleId == ausfuehrung.Schule), abbruch))
        {
            throw new FachlicherFehler("SCHON_FACH", "Diese Person hat schon ein Fach.");
        }

        db.Add(new Schliessfachvergabe { SchliessfachId = fach, PersonId = person, Von = ausfuehrung.Heute });
        foreach (var w in await db.Q<Schliessfachwunsch>().Where(w => w.SchuleId == ausfuehrung.Schule && w.PersonId == person && w.ErledigtAm == null).ToListAsync(abbruch))
        {
            w.ErledigtAm = ausfuehrung.Heute;
        }

        var v = vorgaenge.Neu($"Schließfach {f.Nummer} vergeben");
        vorgaenge.Bezug(v, "Person", person);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task RueckgabeAsync(Guid vergabe, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Aendern, abbruch);
        var v = await db.Q<Schliessfachvergabe>().SingleOrDefaultAsync(x => x.Id == vergabe, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Vergabe gibt es nicht.");
        v.ZurueckAm ??= ausfuehrung.Heute;
        vorgaenge.Neu("Schließfach zurückgegeben");
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Offene Rückgaben einer Person (Abgangscheckliste): Schließfach und gültiger Ausweis.</summary>
    public async Task<IReadOnlyList<string>> OffeneRueckgabenAsync(Guid person, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Lesen, abbruch);
        var faecher = await (from v in db.Q<Schliessfachvergabe>()
                             join f in db.Q<Schliessfach>() on v.SchliessfachId equals f.Id
                             where v.PersonId == person && v.ZurueckAm == null && f.SchuleId == ausfuehrung.Schule
                             select f.Nummer).ToListAsync(abbruch);
        var ausweis = await db.Q<Ausweis>().AnyAsync(a => a.SchuleId == ausfuehrung.Schule && a.PersonId == person && a.GesperrtAm == null, abbruch);
        return faecher.Select(n => $"Schließfach {n} zurückgeben").Concat(ausweis ? ["Ausweis sperren bzw. einziehen"] : []).ToList();
    }

    /// <summary>Personen suchen (fehlertolerant) für Ausweis, Gastgeber und Schließfach.</summary>
    public async Task<IReadOnlyList<Personenkurz>> PersonenSuchenAsync(string text, bool nurBeschaeftigte = false, CancellationToken abbruch = default)
    {
        await Recht(Taetigkeit.Lesen, abbruch);
        return nurBeschaeftigte
            ? await verzeichnis.BeschaeftigteSuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, 20, abbruch)
            : await verzeichnis.SuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, [Domain.Personen.Zugehoerigkeitsart.Schueler, Domain.Personen.Zugehoerigkeitsart.Beschaeftigt],
                20, abbruch);
    }
}
