using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Personal;

namespace SchulPerfekt.Application.Organisation;

public sealed record Konzeptzeile(Guid Id, Konzeptart Art, string Titel, DateOnly Wiedervorlage, bool Faellig, int Fassungen, int? BeschlosseneFassung,
    string? BeschlossenDurch, DateOnly? BeschlossenAm, bool EntwurfOffen);

public sealed record Fassungszeile(Guid Id, int Nummer, string Inhalt, DateTimeOffset Erstellt, string Von, string? BeschlossenDurch, DateOnly? BeschlossenAm);

public sealed record Fortbildungsplanzeile(Guid Id, string Thema, int Prioritaet, decimal Budget, int Antraege, int Genehmigt, decimal Kosten);

/// <summary>
/// Schulprogramm und Fortbildungsplanung (Modul 29, erste Version): Konzepte mit Fassungen – Entwurf, Beschluss durch ein Gremium, danach
/// unveränderlich; eine Änderung ist eine neue Fassung (FA-2901) – und Wiedervorlage. Fortbildungsbedarf der Schule mit Priorität und Budget;
/// Anträge und Kosten werden aus den Fortbildungsanträgen (Modul 13) zugeordnet, wenn ihr Titel zum Thema passt (FA-2903).
/// </summary>
public sealed class SchulprogrammDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public async Task<Guid> KonzeptAsync(Konzeptart art, string titel, string inhalt, int wiedervorlageMonate, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Schulprogramm, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(titel))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Titel eintragen.");
        }

        var v = vorgaenge.Neu($"Konzept angelegt: {art.Anzeigetext()}");
        var k = new Konzept
        {
            SchuleId = ausfuehrung.Schule, Art = art, Titel = titel.Trim(), Wiedervorlage = ausfuehrung.Heute.AddMonths(Math.Clamp(wiedervorlageMonate, 1, 60)), VorgangId = v.Id,
        };
        db.Add(k);
        db.Add(new Konzeptfassung { KonzeptId = k.Id, Nummer = 1, Inhalt = inhalt ?? "", Erstellt = ausfuehrung.Jetzt, ErstelltVonId = ausfuehrung.Person });
        await db.SaveChangesAsync(abbruch);
        return k.Id;
    }

    /// <summary>Überarbeiten: Ein offener Entwurf wird ersetzt, nach einem Beschluss entsteht eine neue Fassung.</summary>
    public async Task UeberarbeitenAsync(Guid konzept, string inhalt, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Schulprogramm, Schulbereich, abbruch);
        var letzte = await LetzteAsync(konzept, abbruch);
        vorgaenge.Neu("Konzept überarbeitet");
        if (letzte.BeschlossenAm is null)
        {
            letzte.Inhalt = inhalt;
            letzte.Erstellt = ausfuehrung.Jetzt;
            letzte.ErstelltVonId = ausfuehrung.Person;
        }
        else
        {
            db.Add(new Konzeptfassung { KonzeptId = konzept, Nummer = letzte.Nummer + 1, Inhalt = inhalt, Erstellt = ausfuehrung.Jetzt, ErstelltVonId = ausfuehrung.Person });
        }

        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Den aktuellen Entwurf als beschlossen vermerken (Gremium und Datum); setzt die nächste Wiedervorlage.</summary>
    public async Task BeschliessenAsync(Guid konzept, string gremium, DateOnly am, int wiedervorlageMonate, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Schulprogramm, Schulbereich, abbruch);
        var letzte = await LetzteAsync(konzept, abbruch);
        if (letzte.BeschlossenAm is not null)
        {
            throw new FachlicherFehler("SCHON_BESCHLOSSEN", "Diese Fassung ist schon beschlossen – für Änderungen bitte erst überarbeiten (neue Fassung).");
        }

        if (string.IsNullOrWhiteSpace(gremium) || am > ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Gremium und ein Beschlussdatum (nicht in der Zukunft) angeben.");
        }

        var v = vorgaenge.Neu($"Konzept beschlossen ({gremium})");
        vorgaenge.Bezug(v, "Konzept", konzept);
        letzte.BeschlossenDurch = gremium.Trim();
        letzte.BeschlossenAm = am;
        var k = await db.Q<Konzept>().SingleAsync(x => x.Id == konzept, abbruch);
        k.Wiedervorlage = am.AddMonths(Math.Clamp(wiedervorlageMonate, 1, 60));
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<Konzeptfassung> LetzteAsync(Guid konzept, CancellationToken abbruch)
    {
        if (!await db.Q<Konzept>().AnyAsync(k => k.Id == konzept && k.SchuleId == ausfuehrung.Schule, abbruch))
        {
            throw new FachlicherFehler("NICHT_GEFUNDEN", "Konzept nicht gefunden.");
        }

        return await db.Q<Konzeptfassung>().Where(f => f.KonzeptId == konzept).OrderByDescending(f => f.Nummer).FirstAsync(abbruch);
    }

    public async Task<IReadOnlyList<Konzeptzeile>> KonzepteAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Schulprogramm, Schulbereich, abbruch);
        var konzepte = await db.Q<Konzept>().Where(k => k.SchuleId == ausfuehrung.Schule).OrderBy(k => k.Art).ThenBy(k => k.Titel).ToListAsync(abbruch);
        var ids = konzepte.Select(k => k.Id).ToList();
        var fassungen = await db.Q<Konzeptfassung>().Where(f => ids.Contains(f.KonzeptId)).ToListAsync(abbruch);
        return konzepte.Select(k =>
        {
            var eigene = fassungen.Where(f => f.KonzeptId == k.Id).OrderBy(f => f.Nummer).ToList();
            var beschlossen = eigene.LastOrDefault(f => f.BeschlossenAm is not null);
            return new Konzeptzeile(k.Id, k.Art, k.Titel, k.Wiedervorlage, k.Wiedervorlage <= ausfuehrung.Heute.AddDays(30), eigene.Count, beschlossen?.Nummer,
                beschlossen?.BeschlossenDurch, beschlossen?.BeschlossenAm, eigene.Last().BeschlossenAm is null);
        }).ToList();
    }

    public async Task<IReadOnlyList<Fassungszeile>> FassungenAsync(Guid konzept, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Schulprogramm, Schulbereich, abbruch);
        var liste = await db.Q<Konzeptfassung>().Where(f => f.KonzeptId == konzept).OrderByDescending(f => f.Nummer).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(liste.Select(f => f.ErstelltVonId), ausfuehrung.Heute, abbruch);
        return liste.Select(f => new Fassungszeile(f.Id, f.Nummer, f.Inhalt, f.Erstellt, namen[f.ErstelltVonId].Anzeigename, f.BeschlossenDurch, f.BeschlossenAm)).ToList();
    }

    // ---------- Fortbildungsplan ----------

    public async Task<Guid> BedarfAsync(string thema, int prioritaet, decimal budget, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Schulprogramm, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(thema) || budget < 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Thema und Budget (0 oder mehr) angeben.");
        }

        var v = vorgaenge.Neu("Fortbildungsbedarf erfasst");
        var b = new Fortbildungsbedarf
        {
            SchuleId = ausfuehrung.Schule, Schuljahr = Schuljahr(ausfuehrung.Heute), Thema = thema.Trim(), Prioritaet = Math.Clamp(prioritaet, 1, 3), Budget = budget, VorgangId = v.Id,
        };
        db.Add(b);
        await db.SaveChangesAsync(abbruch);
        return b.Id;
    }

    /// <summary>Bedarf zurückziehen (Fehleingabe oder erledigt), mit Korrekturregel.</summary>
    public async Task BedarfZurueckziehenAsync(Guid bedarf, string? grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Schulprogramm, Schulbereich, abbruch);
        var b = await db.Q<Fortbildungsbedarf>().SingleOrDefaultAsync(x => x.Id == bedarf && x.SchuleId == ausfuehrung.Schule && x.StorniertUm == null, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Bedarf gibt es nicht (mehr).");
        var v0 = await db.Q<Vorgang>().Where(v => v.Id == b.VorgangId).Select(v => new { v.KontoId, v.Zeitpunkt }).FirstAsync(abbruch);
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Schulprogramm, Schulbereich, abbruch)).Erlaubt;
        Korrekturregel.Pruefen(v0.KontoId == ausfuehrung.KontoId, v0.Zeitpunkt, ausfuehrung.Jetzt, verwaltung, grund);
        vorgaenge.Neu("Fortbildungsbedarf zurückgezogen", Umkehrbarkeit.NurKorrigierbar, grund);
        b.StorniertUm = ausfuehrung.Jetzt;
        b.Stornogrund = Korrekturregel.Grund(grund);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Fortbildungsplan des laufenden Schuljahrs: Bedarf mit Budget, zugeordnete Anträge (Titel passt fehlertolerant zum Thema) und Kosten.</summary>
    public async Task<IReadOnlyList<Fortbildungsplanzeile>> FortbildungsplanAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Schulprogramm, Schulbereich, abbruch);
        var jahr = Schuljahr(ausfuehrung.Heute);
        var beginn = new DateOnly(jahr, 8, 1);
        var bedarf = await db.Q<Fortbildungsbedarf>().Where(b => b.SchuleId == ausfuehrung.Schule && b.Schuljahr == jahr && b.StorniertUm == null).OrderBy(b => b.Prioritaet)
            .ThenBy(b => b.Thema)
            .ToListAsync(abbruch);
        var antraege = await db.Q<Fortbildungsantrag>().Where(a => a.SchuleId == ausfuehrung.Schule && a.Von >= beginn).ToListAsync(abbruch);
        var ids = antraege.Select(a => a.Id).ToList();
        var genehmigt = (await db.Q<Fortbildungsentscheidung>().Where(e => ids.Contains(e.AntragId)).ToListAsync(abbruch))
            .GroupBy(e => e.AntragId).ToDictionary(g => g.Key, g => g.OrderBy(e => e.Zeitpunkt).Last().Genehmigt);
        return bedarf.Select(b =>
        {
            var passend = antraege.Where(a => Fachregeln.Unscharf.Passt(b.Thema, a.Titel) || Fachregeln.Unscharf.Passt(a.Titel, b.Thema)).ToList();
            var ja = passend.Where(a => genehmigt.GetValueOrDefault(a.Id)).ToList();
            return new Fortbildungsplanzeile(b.Id, b.Thema, b.Prioritaet, b.Budget, passend.Count, ja.Count, ja.Sum(a => a.Kosten ?? 0));
        }).ToList();
    }

    /// <summary>Schuljahr beginnt am 1. August (NRW; ⚑ Landesprofil).</summary>
    private static int Schuljahr(DateOnly tag) => tag.Month >= 8 ? tag.Year : tag.Year - 1;
}
