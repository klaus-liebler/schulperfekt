using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Gemeinschaft;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Gemeinschaft;

public sealed record Fundzeile(Guid Id, string Beschreibung, string Fundort, DateOnly GefundenAm, bool Foto, DateOnly AussondernAb, string Stand);

public sealed record Mitgliedszeile(Guid Id, string Name, string? Email, decimal Jahresbeitrag, DateOnly Eintritt, DateOnly? Austritt, decimal BezahltImJahr);

public sealed record Zuschusszeile(Guid Id, string Zweck, decimal Betrag, string? Klasse, DateOnly Beschlossen);

public sealed record Vereinsstand(int Mitglieder, decimal BeitraegeSoll, decimal BeitraegeIst, decimal Zuschuesse, IReadOnlyList<Mitgliedszeile> Liste,
    IReadOnlyList<Zuschusszeile> Zuschussliste);

/// <summary>
/// Gemeinschaft (Modul 23, erste Version): Fundbüro mit Foto und Aussonderungsfrist (FA-2304) und Förderverein mit Mitgliedern, Beiträgen und
/// Zuschüssen (FA-2301). Der Förderverein ist ein eigener Bereich: Seine Daten sieht nur die Rolle „Förderverein“, nicht die Schulleitung; er sieht
/// umgekehrt keine Schülerdaten.
/// </summary>
public sealed class GemeinschaftDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte)
{
    /// <summary>Aufbewahrung im Fundbüro, danach Spende bzw. Entsorgung ⚑ Schulregel.</summary>
    public const int Aufbewahrungstage = 60;

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    // ---------- Fundbüro ----------

    public async Task<Guid> FundAsync(string beschreibung, string fundort, byte[]? foto, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Fundbuero, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(beschreibung))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte beschreiben, was gefunden wurde (Farbe, Marke, Größe – ohne Namen).");
        }

        var v = vorgaenge.Neu("Fundstück erfasst");
        var f = new Fundstueck
        {
            SchuleId = ausfuehrung.Schule, Beschreibung = beschreibung.Trim(), Fundort = fundort.Trim(), GefundenAm = ausfuehrung.Heute, Foto = Fotoannahme.Optional(foto),
            ErfasstVonId = ausfuehrung.Person, VorgangId = v.Id,
        };
        db.Add(f);
        vorgaenge.Bezug(v, "Fundstueck", f.Id);
        await db.SaveChangesAsync(abbruch);
        return f.Id;
    }

    /// <summary>Offene Fundstücke (und die der letzten 14 Tage abgeholten), älteste zuerst; „aussondern“ ab Fristende.</summary>
    public async Task<IReadOnlyList<Fundzeile>> FundbueroAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Fundbuero, Schulbereich, abbruch);
        var heute = ausfuehrung.Heute;
        var seit = heute.AddDays(-14);
        var liste = await db.Q<Fundstueck>().Where(f => f.SchuleId == ausfuehrung.Schule && f.StorniertUm == null && f.AusgesondertAm == null && (f.AbgeholtAm == null || f.AbgeholtAm >= seit))
            .OrderBy(f => f.GefundenAm).Select(f => new { f.Id, f.Beschreibung, f.Fundort, f.GefundenAm, Foto = f.Foto != null, f.AbgeholtAm, f.AbgeholtDurch })
            .ToListAsync(abbruch);
        return liste.Select(f =>
        {
            var frist = f.GefundenAm.AddDays(Aufbewahrungstage);
            var stand = f.AbgeholtAm is { } a ? $"abgeholt am {a:dd.MM.} ({f.AbgeholtDurch})" : frist <= heute ? "Frist abgelaufen – aussondern" : $"liegt bis {frist:dd.MM.yyyy}";
            return new Fundzeile(f.Id, f.Beschreibung, f.Fundort, f.GefundenAm, f.Foto, frist, stand);
        }).ToList();
    }

    public async Task<byte[]?> FotoAsync(Guid id, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Fundbuero, Schulbereich, abbruch);
        return await db.Q<Fundstueck>().Where(f => f.Id == id && f.SchuleId == ausfuehrung.Schule).Select(f => f.Foto).SingleOrDefaultAsync(abbruch);
    }

    public async Task AbgeholtAsync(Guid id, string durch, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Fundbuero, Schulbereich, abbruch);
        var f = await OffenAsync(id, abbruch);
        var v = vorgaenge.Neu("Fundstück abgeholt");
        vorgaenge.Bezug(v, "Fundstueck", f.Id);
        f.AbgeholtAm = ausfuehrung.Heute;
        f.AbgeholtDurch = string.IsNullOrWhiteSpace(durch) ? "ohne Angabe" : durch.Trim();
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Aussondern erst nach Ablauf der Frist (gesperrte Aktion erklärt sich).</summary>
    public async Task AussondernAsync(Guid id, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Fundbuero, Schulbereich, abbruch);
        var f = await OffenAsync(id, abbruch);
        var frist = f.GefundenAm.AddDays(Aufbewahrungstage);
        if (ausfuehrung.Heute < frist)
        {
            throw new FachlicherFehler("FRIST_LAEUFT", $"Fundstücke werden {Aufbewahrungstage} Tage aufbewahrt; dieses erst ab {frist:dd.MM.yyyy}.");
        }

        var v = vorgaenge.Neu("Fundstück ausgesondert");
        vorgaenge.Bezug(v, "Fundstueck", f.Id);
        f.AusgesondertAm = ausfuehrung.Heute;
        f.Foto = null; // Datensparsamkeit: das Foto braucht niemand mehr
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<Fundstueck> OffenAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Fundstueck>().SingleOrDefaultAsync(f => f.Id == id && f.SchuleId == ausfuehrung.Schule && f.StorniertUm == null && f.AbgeholtAm == null && f.AusgesondertAm == null, abbruch)
        ?? throw new FachlicherFehler("NICHT_OFFEN", "Dieses Fundstück ist schon abgeholt oder ausgesondert.");

    /// <summary>Fehleingabe zurückziehen (Korrekturregel: 30 Minuten ohne Grund für die eintragende Person, sonst mit Grund).</summary>
    public async Task FundZurueckziehenAsync(Guid id, string? grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Fundbuero, Schulbereich, abbruch);
        var f = await OffenAsync(id, abbruch);
        var (_, um) = await HerkunftAsync(f.VorgangId, abbruch);
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Fundbuero, Schulbereich, abbruch)).Erlaubt;
        Korrekturregel.Pruefen(f.ErfasstVonId == ausfuehrung.Person, um, ausfuehrung.Jetzt, verwaltung, grund);
        vorgaenge.Neu("Fundstück zurückgezogen", Umkehrbarkeit.NurKorrigierbar, grund);
        f.StorniertUm = ausfuehrung.Jetzt;
        f.Stornogrund = Korrekturregel.Grund(grund);
        f.Foto = null;
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Wer hat den Vorgang ausgelöst und wann (für die Korrekturregel).</summary>
    private async Task<(bool Eigener, DateTimeOffset Um)> HerkunftAsync(Guid vorgangId, CancellationToken abbruch)
    {
        var v = await db.Q<Vorgang>().Where(x => x.Id == vorgangId).Select(x => new { x.KontoId, x.Zeitpunkt }).FirstOrDefaultAsync(abbruch);
        return (v is not null && v.KontoId == ausfuehrung.KontoId, v?.Zeitpunkt ?? DateTimeOffset.MinValue);
    }

    // ---------- Förderverein ----------

    public async Task<Guid> MitgliedAsync(string name, string? email, decimal jahresbeitrag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Foerderverein, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(name) || jahresbeitrag < 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Name und Jahresbeitrag (0 oder mehr) angeben.");
        }

        var v = vorgaenge.Neu("Mitglied aufgenommen (Förderverein)");
        var m = new Vereinsmitglied
        {
            SchuleId = ausfuehrung.Schule, Name = name.Trim(), Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(), Jahresbeitrag = jahresbeitrag,
            Eintritt = ausfuehrung.Heute, VorgangId = v.Id,
        };
        db.Add(m);
        await db.SaveChangesAsync(abbruch);
        return m.Id;
    }

    public async Task AustrittAsync(Guid mitglied, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Foerderverein, Schulbereich, abbruch);
        var m = await db.Q<Vereinsmitglied>().SingleOrDefaultAsync(x => x.Id == mitglied && x.SchuleId == ausfuehrung.Schule && x.Austritt == null, abbruch)
                ?? throw new FachlicherFehler("NICHT_MITGLIED", "Diese Person ist nicht (mehr) Mitglied.");
        vorgaenge.Neu("Austritt (Förderverein)");
        m.Austritt = ausfuehrung.Heute;
        await db.SaveChangesAsync(abbruch);
    }

    public async Task BeitragAsync(Guid mitglied, decimal betrag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Foerderverein, Schulbereich, abbruch);
        if (!await db.Q<Vereinsmitglied>().AnyAsync(m => m.Id == mitglied && m.SchuleId == ausfuehrung.Schule, abbruch) || betrag <= 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte ein Mitglied und einen Betrag über 0 angeben.");
        }

        var v = vorgaenge.Neu("Beitrag eingegangen (Förderverein)");
        db.Add(new Vereinsbeitrag { MitgliedId = mitglied, Jahr = ausfuehrung.Heute.Year, Betrag = betrag, Eingang = ausfuehrung.Heute, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Letzten Beitrag des Mitglieds im laufenden Jahr zurückziehen (Fehlbuchung), mit Korrekturregel.</summary>
    public async Task BeitragZurueckziehenAsync(Guid mitglied, string? grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Foerderverein, Schulbereich, abbruch);
        var jahr = ausfuehrung.Heute.Year;
        var b = await db.Q<Vereinsbeitrag>().Where(x => x.MitgliedId == mitglied && x.Jahr == jahr && x.StorniertUm == null).OrderByDescending(x => x.Eingang)
                    .ThenByDescending(x => x.Id).FirstOrDefaultAsync(abbruch)
                ?? throw new FachlicherFehler("KEIN_BEITRAG", "In diesem Jahr ist kein Beitrag dieses Mitglieds verbucht.");
        var (eigener, um) = await HerkunftAsync(b.VorgangId, abbruch);
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Foerderverein, Schulbereich, abbruch)).Erlaubt;
        Korrekturregel.Pruefen(eigener, um, ausfuehrung.Jetzt, verwaltung, grund);
        vorgaenge.Neu("Beitrag zurückgezogen (Förderverein)", Umkehrbarkeit.NurKorrigierbar, grund);
        b.StorniertUm = ausfuehrung.Jetzt;
        b.Stornogrund = Korrekturregel.Grund(grund);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<Guid> ZuschussAsync(string zweck, decimal betrag, Guid? klasse, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Foerderverein, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(zweck) || betrag <= 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Zweck und Betrag angeben.");
        }

        var v = vorgaenge.Neu("Zuschuss beschlossen (Förderverein)");
        var z = new Vereinszuschuss { SchuleId = ausfuehrung.Schule, Zweck = zweck.Trim(), Betrag = betrag, LerngruppeId = klasse, Beschlossen = ausfuehrung.Heute, VorgangId = v.Id };
        db.Add(z);
        await db.SaveChangesAsync(abbruch);
        return z.Id;
    }

    /// <summary>Stand des laufenden Jahres: Soll und Ist der Beiträge, Zuschüsse.</summary>
    public async Task<Vereinsstand> VereinAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Foerderverein, Schulbereich, abbruch);
        var jahr = ausfuehrung.Heute.Year;
        var mitglieder = await db.Q<Vereinsmitglied>().Where(m => m.SchuleId == ausfuehrung.Schule).OrderBy(m => m.Name).ToListAsync(abbruch);
        var ids = mitglieder.Select(m => m.Id).ToList();
        var bezahlt = await db.Q<Vereinsbeitrag>().Where(b => ids.Contains(b.MitgliedId) && b.Jahr == jahr && b.StorniertUm == null).GroupBy(b => b.MitgliedId)
            .Select(g => new { g.Key, Summe = g.Sum(b => b.Betrag) }).ToDictionaryAsync(x => x.Key, x => x.Summe, abbruch);
        var zuschuesse = await (from z in db.Q<Vereinszuschuss>().Where(z => z.SchuleId == ausfuehrung.Schule)
                                join a in db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute) on z.LerngruppeId equals a.LerngruppeId into ga
                                from a in ga.DefaultIfEmpty()
                                orderby z.Beschlossen descending
                                select new Zuschusszeile(z.Id, z.Zweck, z.Betrag, a == null ? null : a.Name, z.Beschlossen)).ToListAsync(abbruch);
        var aktive = mitglieder.Where(m => m.Austritt is null).ToList();
        return new Vereinsstand(aktive.Count, aktive.Sum(m => m.Jahresbeitrag), bezahlt.Values.Sum(), zuschuesse.Where(z => z.Beschlossen.Year == jahr).Sum(z => z.Betrag),
            mitglieder.Select(m => new Mitgliedszeile(m.Id, m.Name, m.Email, m.Jahresbeitrag, m.Eintritt, m.Austritt, bezahlt.GetValueOrDefault(m.Id))).ToList(), zuschuesse);
    }
}
