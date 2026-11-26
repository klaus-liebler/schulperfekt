using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Application.Traeger;
using SchulPerfekt.Domain.Aufsicht;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Application.Aufsicht;

public sealed record Meldungszeile(Guid Id, Guid SchuleId, string Schule, Meldungsart Art, string Betreff, string Pruefcode, DateTimeOffset GemeldetUm, DateTimeOffset? EingangBestaetigtUm,
    string? Rueckfrage, string? AntwortPruefcode = null, DateTimeOffset? BeantwortetUm = null)
{
    public bool RueckfrageOffen => Rueckfrage is not null && BeantwortetUm is null;
}

public sealed record Aufsichtskennzahlen(Guid SchuleId, string Schule, int Schueler, IReadOnlyList<Ausfallzeile> Ausfall, int OffeneMeldungen);

/// <summary>
/// Schulaufsicht (Modul 19, FA-1901, FA-1902, UC-1901, UC-1902). Die Schule meldet (Schulleitung, als versiegeltes Dokument mit Schulsiegel);
/// die Aufsicht sieht die Meldungen ihrer Schulen, bestätigt den Eingang oder stellt eine Rückfrage, und sieht Kennzahlen ohne Einzeldaten
/// (Schülerzahl, Unterrichtsausfall je Monat). Einen direkten Zugriff auf Einzeldaten gibt es nicht.
/// </summary>
public sealed class AufsichtDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Dokumentdienst dokumente, StatistikDienst statistik,
    Aufgaben.AufgabenDienst aufgaben)
{
    // ---------- Schule ----------

    public async Task<NaechsteSchritte> MeldenAsync(Meldungsart art, string betreff, string text, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Meldungen an die Schulaufsicht gibt die Schulleitung ab.", "Schulleitung");
        }

        if (string.IsNullOrWhiteSpace(betreff) || string.IsNullOrWhiteSpace(text))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Betreff und Text angeben (ohne Namen von Kindern, soweit nicht nötig).");
        }

        var v = vorgaenge.Neu("Meldung an die Schulaufsicht", Umkehrbarkeit.NachAussenWirksam);
        var m = new Aufsichtsmeldung { SchuleId = ausfuehrung.Schule, Art = art, Betreff = betreff.Trim(), GemeldetUm = v.Zeitpunkt, VorgangId = v.Id };
        // eingefrorenes, versiegeltes Dokument mit Prüfadresse (FA-2103, FA-2111)
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Aufsichtsmeldung, nameof(Aufsichtsmeldung), m.Id, ausfuehrung.Heute, $"{art.Anzeigetext()}: {m.Betreff}", text.Trim(),
            abbruch: abbruch);

        m.DokumentId = d.Id;
        db.Add(m);
        vorgaenge.Bezug(v, nameof(Aufsichtsmeldung), m.Id);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Gemeldet; die Schulaufsicht bestätigt den Eingang.", new Folgeschritt("Meldung ansehen", $"pruefen/{d.Pruefcode}", true));
    }

    /// <summary>
    /// Amtliche Schulstatistik zum Stichtag als signierter Export (FA-1901): die Kontrollzahlen (nur Zahlen, keine Personendaten) als versiegeltes
    /// Dokument an die Schulaufsicht bzw. das Landessystem. Bei offenen Plausibilitätsbefunden nur ausdrücklich „trotzdem“.
    /// </summary>
    public async Task<NaechsteSchritte> StatistikMeldenAsync(DateOnly stichtag, bool trotzBefunden = false, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Die amtliche Statistik meldet die Schulleitung.", "Schulleitung");
        }

        var amtlich = await statistik.AmtlichAsync(stichtag, abbruch);
        if (amtlich.Befunde.Count > 0 && !trotzBefunden)
        {
            throw new FachlicherFehler("PLAUSIBILITAET",
                $"Vor dem Export bitte prüfen: {string.Join(", ", amtlich.Befunde.Select(b => $"{b.Text} ({b.Anzahl})"))}. Danach erneut exportieren oder ausdrücklich trotzdem melden.");
        }

        var csv = await statistik.ExportAsync(stichtag, abbruch);
        var v = vorgaenge.Neu("Amtliche Statistik gemeldet", Umkehrbarkeit.NachAussenWirksam);
        var m = new Aufsichtsmeldung { SchuleId = ausfuehrung.Schule, Art = Meldungsart.AmtlicheStatistik, Betreff = $"Amtliche Schulstatistik, Stichtag {stichtag:dd.MM.yyyy}",
            GemeldetUm = v.Zeitpunkt, VorgangId = v.Id };
        var hinweis = amtlich.Befunde.Count == 0 ? "" : $"\n\nHinweis der Schule: gemeldet trotz offener Befunde ({string.Join(", ", amtlich.Befunde.Select(b => b.Text))}).";
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Aufsichtsmeldung, nameof(Aufsichtsmeldung), m.Id, stichtag, m.Betreff, csv + hinweis, abbruch: abbruch);
        m.DokumentId = d.Id;
        db.Add(m);
        vorgaenge.Bezug(v, nameof(Aufsichtsmeldung), m.Id);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Statistik als signiertes Dokument gemeldet; die Schulaufsicht bestätigt den Eingang.",
            new Folgeschritt("Export ansehen", $"pruefen/{d.Pruefcode}", true));
    }

    /// <summary>Rückfrage der Aufsicht beantworten (Schulleitung): Antwort als versiegeltes Dokument, die Aufgabe dazu schließt sich.</summary>
    public async Task<NaechsteSchritte> RueckfrageBeantwortenAsync(Guid meldung, string antwort, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Rückfragen der Schulaufsicht beantwortet die Schulleitung.", "Schulleitung");
        }

        var m = await db.Q<Aufsichtsmeldung>().SingleOrDefaultAsync(x => x.Id == meldung && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Meldung gibt es nicht.");
        if (m.Rueckfrage is null || m.BeantwortetUm is not null)
        {
            throw new FachlicherFehler("KEINE_RUECKFRAGE", "Zu dieser Meldung ist keine Rückfrage offen.");
        }

        if (string.IsNullOrWhiteSpace(antwort))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte die Antwort eintragen.");
        }

        var v = vorgaenge.Neu("Rückfrage der Schulaufsicht beantwortet", Umkehrbarkeit.NachAussenWirksam);
        vorgaenge.Bezug(v, nameof(Aufsichtsmeldung), m.Id);
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Aufsichtsmeldung, nameof(Aufsichtsmeldung), m.Id, ausfuehrung.Heute, $"Antwort auf Rückfrage: {m.Betreff}",
            $"Rückfrage: {m.Rueckfrage}\n\nAntwort der Schule:\n{antwort.Trim()}", abbruch: abbruch);
        m.AntwortDokumentId = d.Id;
        m.BeantwortetUm = v.Zeitpunkt;
        await aufgaben.AutomatischSchliessenAsync(v, "AufsichtRueckfrage", m.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Antwort versiegelt und an die Schulaufsicht übermittelt.", new Folgeschritt("Antwort ansehen", $"pruefen/{d.Pruefcode}", true));
    }

    /// <summary>Meldungen der eigenen Schule mit Eingangsstand (Schulleitung).</summary>
    public async Task<IReadOnlyList<Meldungszeile>> EigeneAsync(CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Meldungen an die Schulaufsicht sieht die Schulleitung.", "Schulleitung");
        }

        return await ZeilenAsync(ausfuehrung.Schule, "", abbruch);
    }

    private async Task<IReadOnlyList<Meldungszeile>> ZeilenAsync(Guid schule, string name, CancellationToken abbruch) =>
        await (from m in db.Q<Aufsichtsmeldung>().Where(m => m.SchuleId == schule)
               join d in db.Q<Dokument>() on m.DokumentId equals d.Id
               join a in db.Q<Dokument>() on m.AntwortDokumentId equals a.Id into antworten
               from a in antworten.DefaultIfEmpty()
               orderby m.GemeldetUm descending
               select new Meldungszeile(m.Id, m.SchuleId, name, m.Art, m.Betreff, d.Pruefcode, m.GemeldetUm, m.EingangBestaetigtUm, m.Rueckfrage,
                   a == null ? null : a.Pruefcode, m.BeantwortetUm)).ToListAsync(abbruch);

    // ---------- Schulaufsicht ----------

    private async Task<IReadOnlyList<(Guid Id, string Name)>> SchulenAsync(CancellationToken abbruch)
    {
        var schulen = await Schulbezug.SchulenAsync(db, ausfuehrung, Rolle.Schulaufsicht, abbruch);
        return schulen.Count == 0
            ? throw new FachlicherFehler("KEIN_RECHT", "Das Portal der Schulaufsicht sehen Personen mit der Rolle „Schulaufsicht“ für mindestens eine Schule.")
            : schulen;
    }

    public async Task<IReadOnlyList<Meldungszeile>> EingangAsync(CancellationToken abbruch = default)
    {
        var liste = new List<Meldungszeile>();
        foreach (var (id, name) in await SchulenAsync(abbruch))
        {
            liste.AddRange(await Schulbezug.InSchuleAsync(ausfuehrung, id, () => ZeilenAsync(id, name, abbruch)));
        }

        return liste.OrderBy(m => m.EingangBestaetigtUm is not null).ThenByDescending(m => m.GemeldetUm).ToList();
    }

    /// <summary>Eingang bestätigen, optional mit Rückfrage an die Schule (UC-1902).</summary>
    public async Task BestaetigenAsync(Guid schule, Guid meldung, string? rueckfrage, CancellationToken abbruch = default)
    {
        if ((await SchulenAsync(abbruch)).All(s => s.Id != schule))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Diese Schule gehört nicht zu Ihrem Aufsichtsbereich.");
        }

        await Schulbezug.InSchuleAsync(ausfuehrung, schule, async () =>
        {
            var m = await db.Q<Aufsichtsmeldung>().SingleOrDefaultAsync(x => x.Id == meldung && x.SchuleId == schule, abbruch)
                    ?? throw new FachlicherFehler("UNBEKANNT", "Diese Meldung gibt es nicht.");
            if (m.EingangBestaetigtUm is not null)
            {
                return true;
            }

            var v = vorgaenge.Neu("Eingang der Meldung bestätigt", Umkehrbarkeit.NachAussenWirksam, rueckfrage);
            vorgaenge.Bezug(v, nameof(Aufsichtsmeldung), m.Id);
            m.EingangBestaetigtUm = v.Zeitpunkt;
            m.BestaetigtVonId = ausfuehrung.Person;
            m.Rueckfrage = string.IsNullOrWhiteSpace(rueckfrage) ? null : rueckfrage.Trim();
            if (m.Rueckfrage is not null)
            {
                // Rückfrage wird in der Schule ein Vorgang mit Aufgabe für die Schulleitung (Modul 19)
                await aufgaben.AnlegenAsync(v, "AufsichtRueckfrage", $"AufsichtRueckfrage:{m.Id:N}", nameof(Aufsichtsmeldung), m.Id, Rolle.Schulleitung, null,
                    $"Rückfrage der Schulaufsicht beantworten: {m.Betreff}", ausfuehrung.Jetzt.AddDays(7), "aufsicht", abbruch: abbruch);
            }

            await db.SaveChangesAsync(abbruch);
            return true;
        });
    }

    /// <summary>Kennzahlen ohne Einzeldaten (FA-1902): Schülerzahl, Unterrichtsausfall der letzten Monate, unbestätigte Meldungen.</summary>
    public async Task<IReadOnlyList<Aufsichtskennzahlen>> KennzahlenAsync(int monate = 3, CancellationToken abbruch = default)
    {
        var liste = new List<Aufsichtskennzahlen>();
        var bis = ausfuehrung.Heute;
        var von = new DateOnly(bis.Year, bis.Month, 1).AddMonths(-(Math.Clamp(monate, 1, 12) - 1));
        foreach (var (id, name) in await SchulenAsync(abbruch))
        {
            liste.Add(await Schulbezug.InSchuleAsync(ausfuehrung, id, async () => new Aufsichtskennzahlen(id, name,
                (await statistik.AmtlichAsync(bis, abbruch)).Zeilen.Sum(z => z.Gesamt), await statistik.AusfallAsync(von, bis, abbruch),
                await db.Q<Aufsichtsmeldung>().CountAsync(m => m.SchuleId == id && m.EingangBestaetigtUm == null, abbruch))));
        }

        return liste;
    }
}
