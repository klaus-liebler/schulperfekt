using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Organisation;

/// <summary>Belegung einer Stunde in einem Raum: Unterricht laut Plan (mit Vertretung) oder Buchung.</summary>
public sealed record Belegung(Guid RaumId, int Stunde, string Text, bool Buchung, Guid? BuchungId);

public sealed record Raumzeile(Guid RaumId, string Name, Raumart Art, int Plaetze, bool Barrierefrei, IReadOnlyList<string> Merkmale, IReadOnlyList<Belegung> Belegung, bool Gesperrt,
    string? Nutzungszeiten = null);

/// <summary>
/// Räume und Buchungen (Modul 10, Phase 3): Belegung je Tag aus Stundenplan, Vertretung und Buchungen (FA-1001), freie Räume nach Merkmalen und
/// Stunden (FA-1002), Buchung von Räumen und Ressourcen mit Konfliktprüfung (UC-1001, FA-1003). Räume mit offenem Mangel „sofort“ sind gesperrt.
/// </summary>
public sealed class RaumDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan, Personenverzeichnis verzeichnis)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public async Task<IReadOnlyList<Raumzeile>> BelegungAsync(DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Raeume, Schulbereich, abbruch);
        var raeume = await (from r in db.Q<Raum>().Where(r => r.SchuleId == ausfuehrung.Schule)
                            join a in db.Gueltig<Raumangaben>(tag) on r.Id equals a.RaumId
                            select a).ToListAsync(abbruch);
        var merkmale = (await db.Gueltig<Raummerkmal>(tag).ToListAsync(abbruch)).ToLookup(m => m.RaumId, m => m.Merkmal);
        var stunden = (await plan.KalendertagAsync(ausfuehrung.Schule, tag, null, abbruch)).Unterricht ? await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch) : [];
        var buchungen = await db.Q<Buchung>().Where(b => b.SchuleId == ausfuehrung.Schule && b.Tag == tag && b.RaumId != null && b.StorniertUm == null).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(buchungen.Select(b => b.PersonId), tag, abbruch);
        var gesperrt = await GesperrteRaeumeAsync(abbruch);
        var zeiten = (await db.Gueltig<Raumverfuegbarkeit>(tag).ToListAsync(abbruch)).ToLookup(z => z.RaumId);
        var fenster = zeiten.Count > 0 ? await plan.ZeitfensterAsync(ausfuehrung.Schule, tag, abbruch) : [];
        return raeume.OrderBy(r => r.Name, StringComparer.CurrentCulture).Select(r =>
        {
            var belegung = stunden.Where(s => s.RaumId == r.RaumId && !s.Entfaellt)
                .Select(s => new Belegung(r.RaumId, s.Stunde, $"{s.Lerngruppentext} {s.Fach} ({s.VertretungKuerzel ?? s.LehrkraftKuerzel})", false, null))
                .Concat(buchungen.Where(b => b.RaumId == r.RaumId).SelectMany(b => Enumerable.Range(b.VonStunde, b.BisStunde - b.VonStunde + 1)
                    .Select(st => new Belegung(r.RaumId, st, $"gebucht: {b.Zweck} ({namen[b.PersonId].Anzeigename})", true, b.Id))))
                .OrderBy(b => b.Stunde).ToList();
            var z = zeiten[r.RaumId].ToList();
            return new Raumzeile(r.RaumId, r.Name, r.Art, r.Plaetze, r.Barrierefrei, merkmale[r.RaumId].ToList(), belegung, gesperrt.Contains(r.RaumId),
                z.Count == 0 ? null : StundenplanerDienst.Zeitentext(z, fenster));
        }).ToList();
    }

    private async Task<HashSet<Guid>> GesperrteRaeumeAsync(CancellationToken abbruch)
    {
        var offen = await (from m in db.Q<Mangel>().Where(m => m.SchuleId == ausfuehrung.Schule && m.RaumId != null && m.Dringlichkeit == Dringlichkeit.Sofort)
                           select new
                           {
                               m.RaumId,
                               Letzter = db.Q<Mangelstatuswechsel>().Where(s => s.MangelId == m.Id).OrderByDescending(s => s.Zeitpunkt).ThenByDescending(s => s.Id).Select(s => s.Status).FirstOrDefault(),
                           }).ToListAsync(abbruch);
        return offen.Where(o => o.Letzter is not (Mangelstatus.Erledigt or Mangelstatus.Abgelehnt)).Select(o => o.RaumId!.Value).ToHashSet();
    }

    /// <summary>Freie Räume in allen Stunden <paramref name="von"/> bis <paramref name="bis"/> mit Mindestplätzen und Merkmal (FA-1002).</summary>
    public async Task<IReadOnlyList<Raumzeile>> FreiAsync(DateOnly tag, int von, int bis, int plaetze = 0, string? merkmal = null, CancellationToken abbruch = default) =>
        (await BelegungAsync(tag, abbruch)).Where(r => !r.Gesperrt && r.Plaetze >= plaetze
                                                    && (merkmal is null || r.Merkmale.Contains(merkmal, StringComparer.OrdinalIgnoreCase))
                                                    && !r.Belegung.Any(b => b.Stunde >= von && b.Stunde <= bis)).ToList();

    /// <summary>Merkmal eines Raums ab einem Tag setzen oder entfernen (z. B. „Sporthalle“ für die Raumgruppe des Stundenplaners, FA-325).</summary>
    public async Task MerkmalSetzenAsync(Guid raum, string merkmal, bool vorhanden, DateOnly ab, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Raeume, Schulbereich, abbruch);
        merkmal = merkmal.Trim();
        if (merkmal.Length == 0 || !await db.Q<Raum>().AnyAsync(r => r.Id == raum && r.SchuleId == ausfuehrung.Schule, abbruch))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Raum und Merkmal angeben.");
        }

        var v = vorgaenge.Neu(vorhanden ? "Raummerkmal gesetzt" : "Raummerkmal entfernt");
        var alt = await db.Q<Raummerkmal>().Where(m => m.RaumId == raum && m.Merkmal == merkmal).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alt, vorhanden ? new Raummerkmal { RaumId = raum, Merkmal = merkmal } : null, ab, null, v,
            alt.Count == 0 ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        vorgaenge.Bezug(v, nameof(Raum), raum);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>
    /// Nutzungszeiten eines Raums ab einem Tag ersetzen (FA-325), z. B. aus dem Hallenbelegungsplan des Schulträgers; eine leere Liste hebt die
    /// Einschränkung auf (Raum immer nutzbar). Der Stundenplaner hält die Zeiten als harte Bedingung ein.
    /// </summary>
    public async Task NutzungszeitenSetzenAsync(Guid raum, IReadOnlyList<(DayOfWeek Tag, TimeOnly Beginn, TimeOnly Ende)> zeiten, string quelle, DateOnly ab,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Raeume, Schulbereich, abbruch);
        if (!await db.Q<Raum>().AnyAsync(r => r.Id == raum && r.SchuleId == ausfuehrung.Schule, abbruch))
        {
            throw new FachlicherFehler("UNBEKANNT", "Diesen Raum gibt es nicht.");
        }

        if (zeiten.Any(z => z.Ende <= z.Beginn || z.Tag is DayOfWeek.Saturday or DayOfWeek.Sunday))
        {
            throw new FachlicherFehler("ZEITRAUM_UNGUELTIG", "Nutzungszeiten nur Montag bis Freitag, das Ende nach dem Beginn.");
        }

        var v = vorgaenge.Neu(zeiten.Count == 0 ? "Nutzungszeiten aufgehoben" : "Nutzungszeiten gesetzt", grund: quelle);
        var bisher = await db.Q<Raumverfuegbarkeit>().Where(z => z.RaumId == raum).ToListAsync(abbruch);
        foreach (var gruppe in bisher.Where(z => z.IstAktuell && z.Ueberschneidet(ab, null)).GroupBy(z => (z.Wochentag, z.Beginn)))
        {
            db.Anwenden(Zeitachse.Setzen(gruppe, null, ab, null, v, Erfassungsart.AenderungAbDatum));
        }

        foreach (var z in zeiten)
        {
            db.Add(Zeitachse.Erfassen(new Raumverfuegbarkeit { RaumId = raum, Wochentag = z.Tag, Beginn = z.Beginn, Ende = z.Ende, Quelle = quelle.Trim() }, ab, null, v));
        }

        vorgaenge.Bezug(v, nameof(Raum), raum);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Raum bzw. Ressource buchen (UC-1001): kein Konflikt mit Plan, Buchung oder Sperre; höchstens 8 Wochen im Voraus.</summary>
    public async Task<Guid> BuchenAsync(Guid? raum, Guid? ressource, DateOnly tag, int von, int bis, string zweck, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Raeume, Schulbereich, abbruch);
        if ((raum is null) == (ressource is null) || bis < von || von < 1 || string.IsNullOrWhiteSpace(zweck))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Raum oder Ressource, Stunden und einen Zweck angeben.");
        }

        if (tag < ausfuehrung.Heute || tag > ausfuehrung.Heute.AddDays(56))
        {
            throw new FachlicherFehler("ZEITRAUM", "Buchungen sind ab heute bis 8 Wochen im Voraus möglich.");
        }

        if (raum is { } r)
        {
            var zeile = (await BelegungAsync(tag, abbruch)).SingleOrDefault(x => x.RaumId == r) ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Raum gibt es nicht.");
            if (zeile.Gesperrt)
            {
                throw new FachlicherFehler("GESPERRT", $"{zeile.Name} ist wegen eines gemeldeten Mangels gesperrt.");
            }

            if (zeile.Belegung.FirstOrDefault(b => b.Stunde >= von && b.Stunde <= bis) is { } belegt)
            {
                throw new FachlicherFehler("BELEGT", $"{zeile.Name} ist in der {belegt.Stunde}. Stunde belegt: {belegt.Text}.");
            }
        }
        else if (await db.Q<Buchung>().AnyAsync(b => b.RessourceId == ressource && b.Tag == tag && b.StorniertUm == null && b.VonStunde <= bis && b.BisStunde >= von, abbruch))
        {
            throw new FachlicherFehler("BELEGT", "Die Ressource ist in diesen Stunden schon gebucht.");
        }

        var v = vorgaenge.Neu("Buchung");
        var b2 = new Buchung { SchuleId = ausfuehrung.Schule, RaumId = raum, RessourceId = ressource, Tag = tag, VonStunde = von, BisStunde = bis, PersonId = ausfuehrung.Person,
            Zweck = zweck.Trim(), VorgangId = v.Id };
        db.Add(b2);
        await db.SaveChangesAsync(abbruch);
        return b2.Id;
    }

    public async Task StornierenAsync(Guid buchung, CancellationToken abbruch = default)
    {
        var b = await db.Q<Buchung>().SingleOrDefaultAsync(x => x.Id == buchung && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Buchung gibt es nicht.");
        if (b.PersonId != ausfuehrung.PersonId)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Raeume, Schulbereich, abbruch);
        }

        vorgaenge.Neu("Buchung storniert");
        b.StorniertUm = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
    }
}
