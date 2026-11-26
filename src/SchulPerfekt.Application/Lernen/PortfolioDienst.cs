using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Lernen;

namespace SchulPerfekt.Application.Lernen;

public sealed record Portfoliozeile(Guid Id, Portfolioart Art, string Titel, string? Inhalt, DateOnly Datum, string Von, bool Freigegeben, bool VomKind);

public sealed record Wettbewerbszeile(Guid Id, string Name, DateOnly Datum, IReadOnlyList<(Guid Kind, string Name, string? Ergebnis)> Teilnehmende);

/// <summary>
/// ePortfolio und Wettbewerbe (Modul 26, erste Version; FA-2601, FA-2605). Das Portfolio gehört dem Kind (FK: Eigentum der Schüler/innen):
/// Arbeiten und Reflexionen legt es selbst an, gibt Einträge für Bewerbungen frei und exportiert alles als offene JSON-Datei. Lehrkräfte
/// mit Bezug zum Kind tragen Zertifikate, Bescheinigungen und Wettbewerbsergebnisse ein; Eltern lesen mit.
/// </summary>
public sealed class PortfolioDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis)
{
    private static readonly Portfolioart[] VomKind = [Portfolioart.Arbeit, Portfolioart.Reflexion];

    private async Task<Gegenstandsbereich> BereichAsync(Guid kind, CancellationToken abbruch)
    {
        var k = await verzeichnis.KurzAsync(kind, ausfuehrung.Heute, abbruch);
        return new Gegenstandsbereich(ausfuehrung.Schule, k.KlasseId is { } klasse ? [klasse] : null, kind);
    }

    public async Task<IReadOnlyList<Portfoliozeile>> PortfolioAsync(Guid kind, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Portfolio, await BereichAsync(kind, abbruch), abbruch);
        var liste = await db.Q<Portfolioeintrag>().Where(e => e.KindId == kind && !e.Entfernt).OrderByDescending(e => e.Datum).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Select(e => e.ErstelltVonId), ausfuehrung.Heute, abbruch);
        return liste.Select(e => new Portfoliozeile(e.Id, e.Art, e.Titel, e.Inhalt, e.Datum, e.ErstelltVonId == kind ? "selbst" : namen[e.ErstelltVonId].Anzeigename,
            e.Freigegeben, e.ErstelltVonId == kind)).ToList();
    }

    /// <summary>Eintrag anlegen: das Kind selbst (Arbeit, Reflexion) oder eine Lehrkraft mit Bezug (Zertifikat, Bescheinigung).</summary>
    public async Task<Guid> EintragAsync(Guid kind, Portfolioart art, string titel, string? inhalt, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Portfolio, await BereichAsync(kind, abbruch), abbruch);
        var selbst = ausfuehrung.PersonId == kind;
        if (selbst != VomKind.Contains(art))
        {
            throw new FachlicherFehler("ART_UNPASSEND", selbst
                ? "Zertifikate und Bescheinigungen trägt eine Lehrkraft ein – du kannst Arbeiten und Reflexionen anlegen."
                : "Arbeiten und Reflexionen legt das Kind selbst an; Lehrkräfte tragen Zertifikate, Bescheinigungen und Wettbewerbe ein.");
        }

        if (string.IsNullOrWhiteSpace(titel))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Titel eintragen.");
        }

        var v = vorgaenge.Neu("Portfolioeintrag angelegt");
        var e = new Portfolioeintrag
        {
            SchuleId = ausfuehrung.Schule, KindId = kind, Art = art, Titel = titel.Trim(), Inhalt = string.IsNullOrWhiteSpace(inhalt) ? null : inhalt.Trim(),
            Datum = ausfuehrung.Heute, ErstelltVonId = ausfuehrung.Person, VorgangId = v.Id,
        };
        db.Add(e);
        vorgaenge.Bezug(v, "Person", kind);
        await db.SaveChangesAsync(abbruch);
        return e.Id;
    }

    /// <summary>Für Bewerbungen freigeben oder zurücknehmen – nur das Kind selbst.</summary>
    public async Task FreigebenAsync(Guid id, bool frei, CancellationToken abbruch = default)
    {
        var e = await EigenerAsync(id, abbruch);
        vorgaenge.Neu(frei ? "Portfolioeintrag freigegeben" : "Freigabe zurückgenommen");
        e.Freigegeben = frei;
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Eigene Arbeit oder Reflexion entfernen – Zertifikate der Schule bleiben.</summary>
    public async Task EntfernenAsync(Guid id, CancellationToken abbruch = default)
    {
        var e = await EigenerAsync(id, abbruch);
        if (!VomKind.Contains(e.Art) || e.ErstelltVonId != e.KindId)
        {
            throw new FachlicherFehler("NICHT_EIGEN", "Zertifikate und Bescheinigungen der Schule bleiben im Portfolio.");
        }

        vorgaenge.Neu("Portfolioeintrag entfernt");
        e.Entfernt = true;
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<Portfolioeintrag> EigenerAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Portfolioeintrag>().SingleOrDefaultAsync(e => e.Id == id && e.KindId == ausfuehrung.Person && !e.Entfernt, abbruch)
        ?? throw new FachlicherFehler("NICHT_EIGEN", "Das kann nur das Kind selbst in seinem Portfolio.");

    /// <summary>Export als offene JSON-Datei (FA-2601): alles oder nur die für Bewerbungen freigegebenen Einträge.</summary>
    public async Task<string> ExportAsync(Guid kind, bool nurFreigegeben, CancellationToken abbruch = default)
    {
        var liste = (await PortfolioAsync(kind, abbruch)).Where(e => !nurFreigegeben || e.Freigegeben).ToList();
        var name = await verzeichnis.NameAsync(kind, ausfuehrung.Heute, abbruch);
        return JsonSerializer.Serialize(new
        {
            format = "SchulPerfekt-Portfolio 1",
            name,
            erstellt = ausfuehrung.Heute,
            eintraege = liste.Select(e => new { art = e.Art.Anzeigetext(), e.Titel, inhalt = e.Inhalt, datum = e.Datum, von = e.Von }),
        }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    // ---------- Wettbewerbe ----------

    public async Task<Guid> WettbewerbAsync(string name, DateOnly datum, IReadOnlyCollection<Guid> kinder, CancellationToken abbruch = default)
    {
        foreach (var k in kinder)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Portfolio, await BereichAsync(k, abbruch), abbruch);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte den Namen des Wettbewerbs eintragen.");
        }

        var v = vorgaenge.Neu("Wettbewerb angelegt");
        var w = new Wettbewerb { SchuleId = ausfuehrung.Schule, Name = name.Trim(), Datum = datum, VerantwortlichId = ausfuehrung.Person, VorgangId = v.Id };
        db.Add(w);
        db.AddRange(kinder.Distinct().Select(k => new Wettbewerbsteilnahme { WettbewerbId = w.Id, KindId = k }));
        await db.SaveChangesAsync(abbruch);
        return w.Id;
    }

    public async Task<IReadOnlyList<Wettbewerbszeile>> WettbewerbeAsync(CancellationToken abbruch = default)
    {
        var liste = await db.Q<Wettbewerb>().Where(w => w.SchuleId == ausfuehrung.Schule).OrderByDescending(w => w.Datum).Take(30).ToListAsync(abbruch);
        var ids = liste.Select(w => w.Id).ToList();
        var teilnahmen = await db.Q<Wettbewerbsteilnahme>().Where(t => ids.Contains(t.WettbewerbId)).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(teilnahmen.Select(t => t.KindId), ausfuehrung.Heute, abbruch);
        var lesen = await rechte.LeserechtAsync(Datenkategorie.Stammdaten, abbruch);
        var ergebnis = new List<Wettbewerbszeile>();
        foreach (var w in liste)
        {
            var sichtbar = teilnahmen.Where(t => t.WettbewerbId == w.Id && lesen(new Gegenstandsbereich(ausfuehrung.Schule,
                namen[t.KindId].KlasseId is { } k ? [k] : null, t.KindId))).Select(t => (t.KindId, namen[t.KindId].Anzeigename, t.Ergebnis)).ToList();
            if (sichtbar.Count > 0 || w.VerantwortlichId == ausfuehrung.PersonId)
            {
                ergebnis.Add(new Wettbewerbszeile(w.Id, w.Name, w.Datum, sichtbar));
            }
        }

        return ergebnis;
    }

    /// <summary>Ergebnis eintragen; es erscheint als Eintrag „Wettbewerb“ im Portfolio des Kindes.</summary>
    public async Task ErgebnisAsync(Guid wettbewerb, Guid kind, string ergebnis, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Portfolio, await BereichAsync(kind, abbruch), abbruch);
        var t = await db.Q<Wettbewerbsteilnahme>().SingleOrDefaultAsync(x => x.WettbewerbId == wettbewerb && x.KindId == kind, abbruch)
                ?? throw new FachlicherFehler("NICHT_ANGEMELDET", "Das Kind ist für diesen Wettbewerb nicht angemeldet.");
        var w = await db.Q<Wettbewerb>().SingleAsync(x => x.Id == wettbewerb, abbruch);
        var v = vorgaenge.Neu("Wettbewerbsergebnis eingetragen");
        t.Ergebnis = ergebnis.Trim();
        if (t.PortfolioeintragId is { } vorhanden)
        {
            var alt = await db.Q<Portfolioeintrag>().SingleAsync(e => e.Id == vorhanden, abbruch);
            alt.Inhalt = t.Ergebnis;
        }
        else
        {
            var e = new Portfolioeintrag
            {
                SchuleId = ausfuehrung.Schule, KindId = kind, Art = Portfolioart.Wettbewerb, Titel = $"{w.Name} ({w.Datum:dd.MM.yyyy})", Inhalt = t.Ergebnis,
                Datum = ausfuehrung.Heute, ErstelltVonId = ausfuehrung.Person, VorgangId = v.Id,
            };
            db.Add(e);
            t.PortfolioeintragId = e.Id;
        }

        await db.SaveChangesAsync(abbruch);
    }
}
