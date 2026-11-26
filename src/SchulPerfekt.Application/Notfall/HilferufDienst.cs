using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Notfall;

namespace SchulPerfekt.Application.Notfall;

/// <summary>Offener Hilferuf aus Sicht der angemeldeten Person.</summary>
public sealed record Hilferufzeile(Guid Id, Hilferufart Art, string Ort, string? Anlass, DateTimeOffset AusgeloestUm, string AusgeloestVon,
    string? UebernommenVon, bool IchBinEmpfaenger, bool VonMir);

/// <summary>
/// Hilferufe (FK-16, FA-1223 bis FA-1226): Sekretariat oder Schulleitung rufen Hilfe für einen Raum herbei – „Lehrkraft braucht Unterstützung“ oder
/// „medizinischer Notfall“. Empfänger: Schulleitung und Krisenteam, bei Medizin zusätzlich die Ersthelfer (vergebene Rollen). Sie bekommen
/// sofort eine Push-Nachricht und eine rote Leiste in der Verwaltung; wer kommt, übernimmt, und alle sehen es. SchulPerfekt ersetzt keinen Notruf (112).
/// </summary>
public sealed class HilferufDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Postausgang postausgang,
    Personenverzeichnis verzeichnis)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    /// <summary>Wer einen Hilferuf der Art bekommt (vergebene Rollen; FK-16 R2).</summary>
    public static IReadOnlyList<Rolle> EmpfaengerRollen(Hilferufart art) => art == Hilferufart.MedizinischerNotfall
        ? [Rolle.Ersthelfer, Rolle.Schulleitung, Rolle.Krisenteam]
        : [Rolle.Schulleitung, Rolle.Krisenteam];

    public async Task<Guid> AusloesenAsync(Hilferufart art, string ort, string? anlass, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Notfall, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(ort))
        {
            throw new FachlicherFehler("ORT_FEHLT", "Bitte angeben, wo die Hilfe gebraucht wird (Raum oder Ort).");
        }

        var v = vorgaenge.Neu($"Hilferuf: {art.Anzeigetext()}", Umkehrbarkeit.NurKorrigierbar, anlass);
        var ruf = new Hilferuf
        {
            SchuleId = ausfuehrung.Schule, Art = art, Ort = ort.Trim(), Anlass = string.IsNullOrWhiteSpace(anlass) ? null : anlass.Trim(),
            AusgeloestUm = ausfuehrung.Jetzt, AusgeloestVonId = ausfuehrung.Person, VorgangId = v.Id,
        };
        db.Add(ruf);
        vorgaenge.Bezug(v, "Hilferuf", ruf.Id);
        var betreff = art == Hilferufart.MedizinischerNotfall ? $"NOTFALL: medizinische Hilfe – {ruf.Ort}" : $"HILFE: Unterstützung gebraucht – {ruf.Ort}";
        var inhalt = $"{betreff}{(ruf.Anlass is null ? "" : $". {ruf.Anlass}")}. Bitte in SchulPerfekt „Ich komme“ wählen, damit alle wissen, wer hingeht.";
        foreach (var p in await EmpfaengerAsync(art, abbruch))
        {
            if (p != ausfuehrung.Person)
            {
                await postausgang.SendenAsync(v, Ausgangskanal.Push, p, Pseudonym.Person(p), betreff, inhalt, null, null, abbruch);
            }
        }

        await db.SaveChangesAsync(abbruch);
        return ruf.Id;
    }

    /// <summary>Offene Hilferufe, die die Person ausgelöst hat oder bekommt (Leiste in der Verwaltung).</summary>
    public async Task<IReadOnlyList<Hilferufzeile>> OffeneAsync(CancellationToken abbruch = default)
    {
        if (ausfuehrung.PersonId is not { } ich || ausfuehrung.SchuleId is not { } schule)
        {
            return [];
        }

        var seit = ausfuehrung.Jetzt.AddHours(-12);
        var rufe = await db.Q<Hilferuf>().Where(h => h.SchuleId == schule && h.ErledigtUm == null && h.AusgeloestUm >= seit)
            .OrderByDescending(h => h.AusgeloestUm).ToListAsync(abbruch);
        if (rufe.Count == 0)
        {
            return [];
        }

        var meineRollen = await VergebeneRollenAsync(ich, abbruch);
        var sichtbar = rufe.Where(r => r.AusgeloestVonId == ich || EmpfaengerRollen(r.Art).Any(meineRollen.Contains)).ToList();
        var namen = await verzeichnis.KurzAsync(sichtbar.SelectMany(r => new[] { r.AusgeloestVonId, r.UebernommenVonId ?? r.AusgeloestVonId }), ausfuehrung.Heute, abbruch);
        return sichtbar.Select(r => new Hilferufzeile(r.Id, r.Art, r.Ort, r.Anlass, r.AusgeloestUm, namen[r.AusgeloestVonId].Anzeigename,
            r.UebernommenVonId is { } u ? namen[u].Anzeigename : null, EmpfaengerRollen(r.Art).Any(meineRollen.Contains), r.AusgeloestVonId == ich)).ToList();
    }

    /// <summary>„Ich komme“: nur Empfänger; wer zuerst übernimmt, steht für alle sichtbar dran.</summary>
    public async Task UebernehmenAsync(Guid id, CancellationToken abbruch = default)
    {
        var ruf = await OffenAsync(id, abbruch);
        if (!EmpfaengerRollen(ruf.Art).Any((await VergebeneRollenAsync(ausfuehrung.Person, abbruch)).Contains))
        {
            throw new FachlicherFehler("KEIN_EMPFAENGER", "Diesen Hilferuf übernehmen die gerufenen Personen.",
                string.Join(", ", EmpfaengerRollen(ruf.Art).Select(Berechtigungen.Text)));
        }

        if (ruf.UebernommenVonId is not null)
        {
            return;
        }

        var v = vorgaenge.Neu("Hilferuf übernommen");
        vorgaenge.Bezug(v, "Hilferuf", ruf.Id);
        ruf.UebernommenVonId = ausfuehrung.Person;
        ruf.UebernommenUm = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Erledigt: wer ausgelöst oder übernommen hat bzw. die Schulleitung.</summary>
    public async Task ErledigtAsync(Guid id, CancellationToken abbruch = default)
    {
        var ruf = await OffenAsync(id, abbruch);
        var ich = ausfuehrung.Person;
        if (ruf.AusgeloestVonId != ich && ruf.UebernommenVonId != ich && !(await VergebeneRollenAsync(ich, abbruch)).Contains(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("NICHT_ZUSTAENDIG", "Erledigt melden, wer den Hilferuf ausgelöst oder übernommen hat.", "Schulleitung");
        }

        var v = vorgaenge.Neu("Hilferuf erledigt");
        vorgaenge.Bezug(v, "Hilferuf", ruf.Id);
        ruf.ErledigtUm = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<Hilferuf> OffenAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Hilferuf>().SingleOrDefaultAsync(h => h.Id == id && h.SchuleId == ausfuehrung.Schule && h.ErledigtUm == null, abbruch)
        ?? throw new FachlicherFehler("NICHT_OFFEN", "Dieser Hilferuf ist schon erledigt.");

    private async Task<HashSet<Rolle>> VergebeneRollenAsync(Guid person, CancellationToken abbruch) =>
        (await db.Gueltig<Rollenvergabe>(ausfuehrung.Heute).Where(r => r.PersonId == person && r.SchuleId == ausfuehrung.Schule).Select(r => r.Rolle).ToListAsync(abbruch))
        .ToHashSet();

    private async Task<IReadOnlyList<Guid>> EmpfaengerAsync(Hilferufart art, CancellationToken abbruch)
    {
        var rollen = EmpfaengerRollen(art).ToList();
        return await db.Gueltig<Rollenvergabe>(ausfuehrung.Heute).Where(r => r.SchuleId == ausfuehrung.Schule && rollen.Contains(r.Rolle))
            .Select(r => r.PersonId).Distinct().ToListAsync(abbruch);
    }
}
