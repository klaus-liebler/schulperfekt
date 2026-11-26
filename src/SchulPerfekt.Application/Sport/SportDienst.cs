using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Sport;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Sport;

/// <summary>Nachweise eines Kindes der Klasse; „schwimmfähig“ abgeleitet aus Seepferdchen und höher bzw. der Feststellung der Lehrkraft.</summary>
public sealed record Sportnachweiszeile(Guid KindId, string Name, IReadOnlyList<(Sportnachweisart Art, DateOnly Datum)> Nachweise, bool Schwimmfaehig,
    IReadOnlyList<Guid>? NachweisIds = null);

public sealed record Sportfestzeile(Guid KindId, string Name, IReadOnlyDictionary<Sportdisziplin, decimal> Werte, Sportfestergebnis Ergebnis);

/// <summary>
/// Schulsport (Modul 27, erste Version): Sport- und Schwimmnachweise mit Datum (FA-2702) und Sportfeste nach dem Muster der Bundesjugendspiele mit
/// Werten je Disziplin, Punkten und Urkunde (FA-2701, Wertung in <see cref="Sportfestwertung"/> ⚑). „Schwimmfähig“ wird nie gespeichert, sondern
/// aus den Nachweisen abgeleitet (FK-00 R3) und von Ausflügen und Schwimmunterricht abgefragt.
/// </summary>
public sealed class SportDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis)
{
    private static readonly Sportnachweisart[] Schwimmnachweise =
        [Sportnachweisart.Seepferdchen, Sportnachweisart.SchwimmBronze, Sportnachweisart.SchwimmSilber, Sportnachweisart.SchwimmGold, Sportnachweisart.Schwimmfaehig];

    private async Task<Gegenstandsbereich> KlassenbereichAsync(Guid klasse, CancellationToken abbruch) =>
        await Task.FromResult(new Gegenstandsbereich(ausfuehrung.Schule, [klasse]));

    public async Task NachweisAsync(Guid kind, Sportnachweisart art, DateOnly datum, CancellationToken abbruch = default)
    {
        var k = await verzeichnis.KurzAsync(kind, ausfuehrung.Heute, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Sport, new Gegenstandsbereich(ausfuehrung.Schule, k.KlasseId is { } kl ? [kl] : null, kind), abbruch);
        if (datum > ausfuehrung.Heute)
        {
            throw new FachlicherFehler("DATUM_ZUKUNFT", "Ein Nachweis kann nicht in der Zukunft liegen.");
        }

        var v = vorgaenge.Neu($"Sportnachweis: {art.Anzeigetext()}");
        vorgaenge.Bezug(v, "Person", kind);
        db.Add(new Sportnachweis { SchuleId = ausfuehrung.Schule, KindId = kind, Art = art, Datum = datum, ErfasstVonId = ausfuehrung.Person, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Fehleingabe zurückziehen (Korrekturregel).</summary>
    public async Task NachweisZurueckziehenAsync(Guid nachweis, string? grund, CancellationToken abbruch = default)
    {
        var n = await db.Q<Sportnachweis>().SingleOrDefaultAsync(x => x.Id == nachweis && x.SchuleId == ausfuehrung.Schule && x.StorniertUm == null, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Nachweis gibt es nicht (mehr).");
        var k = await verzeichnis.KurzAsync(n.KindId, ausfuehrung.Heute, abbruch);
        var bereich = new Gegenstandsbereich(ausfuehrung.Schule, k.KlasseId is { } kl ? [kl] : null, n.KindId);
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Sport, bereich, abbruch);
        var um = await db.Q<Vorgang>().Where(v => v.Id == n.VorgangId).Select(v => v.Zeitpunkt).FirstOrDefaultAsync(abbruch);
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Sport, bereich, abbruch)).Erlaubt;
        Korrekturregel.Pruefen(n.ErfasstVonId == ausfuehrung.Person, um, ausfuehrung.Jetzt, verwaltung, grund);
        vorgaenge.Neu("Sportnachweis zurückgezogen", Umkehrbarkeit.NurKorrigierbar, grund);
        n.StorniertUm = ausfuehrung.Jetzt;
        n.Stornogrund = Korrekturregel.Grund(grund);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Sportnachweiszeile>> KlasseAsync(Guid klasse, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Sport, await KlassenbereichAsync(klasse, abbruch), abbruch);
        var kinder = await db.Gueltig<Lerngruppenmitgliedschaft>(ausfuehrung.Heute).Where(m => m.LerngruppeId == klasse).Select(m => m.PersonId).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, ausfuehrung.Heute, abbruch);
        var nachweise = await db.Q<Sportnachweis>().Where(n => kinder.Contains(n.KindId) && n.StorniertUm == null).OrderBy(n => n.Datum).ToListAsync(abbruch);
        return kinder.Select(k => new Sportnachweiszeile(k, namen[k].Anzeigename,
                nachweise.Where(n => n.KindId == k).Select(n => (n.Art, n.Datum)).ToList(), nachweise.Any(n => n.KindId == k && Schwimmnachweise.Contains(n.Art)),
                nachweise.Where(n => n.KindId == k).Select(n => n.Id).ToList()))
            .OrderBy(z => namen[z.KindId].Nachname, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Kinder der Gruppe ohne Schwimmnachweis (für Ausflüge ans Wasser und Schwimmunterricht).</summary>
    public async Task<IReadOnlyList<string>> OhneSchwimmnachweisAsync(Guid klasse, CancellationToken abbruch = default) =>
        (await KlasseAsync(klasse, abbruch)).Where(z => !z.Schwimmfaehig).Select(z => z.Name).ToList();

    // ---------- Sportfest ----------

    public async Task<Guid> SportfestAsync(string name, DateOnly datum, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Sport, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var v = vorgaenge.Neu("Sportfest angelegt");
        var s = new Sportfest { SchuleId = ausfuehrung.Schule, Name = string.IsNullOrWhiteSpace(name) ? "Sportfest" : name.Trim(), Datum = datum, VorgangId = v.Id };
        db.Add(s);
        await db.SaveChangesAsync(abbruch);
        return s.Id;
    }

    public async Task<IReadOnlyList<Sportfest>> SportfesteAsync(CancellationToken abbruch = default) =>
        await db.Q<Sportfest>().Where(s => s.SchuleId == ausfuehrung.Schule).OrderByDescending(s => s.Datum).ToListAsync(abbruch);

    /// <summary>Wert erfassen (auch mobil am Platz); der letzte Wert je Kind und Disziplin zählt.</summary>
    public async Task WertAsync(Guid sportfest, Guid kind, Sportdisziplin disziplin, decimal wert, CancellationToken abbruch = default)
    {
        var k = await verzeichnis.KurzAsync(kind, ausfuehrung.Heute, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Sport, new Gegenstandsbereich(ausfuehrung.Schule, k.KlasseId is { } kl ? [kl] : null, kind), abbruch);
        if (wert < 0 || wert > 200)
        {
            throw new FachlicherFehler("WERT_UNPLAUSIBEL", "Der Wert ist unplausibel (Sekunden bzw. Meter).");
        }

        db.Add(new Sportfestwert { SportfestId = sportfest, KindId = kind, Disziplin = disziplin, Wert = wert, Erfasst = ausfuehrung.Jetzt, ErfasstVonId = ausfuehrung.Person });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Ergebnisliste einer Klasse mit Punkten und Urkunde.</summary>
    public async Task<IReadOnlyList<Sportfestzeile>> ErgebnisseAsync(Guid sportfest, Guid klasse, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Sport, await KlassenbereichAsync(klasse, abbruch), abbruch);
        var jahrgang = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => a.LerngruppeId == klasse).Select(a => a.Jahrgang).FirstOrDefaultAsync(abbruch) ?? 1;
        var kinder = await db.Gueltig<Lerngruppenmitgliedschaft>(ausfuehrung.Heute).Where(m => m.LerngruppeId == klasse).Select(m => m.PersonId).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, ausfuehrung.Heute, abbruch);
        var werte = (await db.Q<Sportfestwert>().Where(w => w.SportfestId == sportfest && kinder.Contains(w.KindId)).ToListAsync(abbruch))
            .GroupBy(w => (w.KindId, w.Disziplin)).ToDictionary(g => g.Key, g => g.OrderBy(w => w.Erfasst).Last().Wert);
        return kinder.Select(k =>
            {
                var eigene = Enum.GetValues<Sportdisziplin>().Where(d => werte.ContainsKey((k, d))).ToDictionary(d => d, d => werte[(k, d)]);
                var ergebnis = Sportfestwertung.Werten(eigene.ToDictionary(e => (Disziplin)(int)e.Key, e => e.Value), jahrgang);
                return new Sportfestzeile(k, namen[k].Anzeigename, eigene, ergebnis);
            })
            .OrderBy(z => namen[z.KindId].Nachname, StringComparer.CurrentCulture).ToList();
    }
}
