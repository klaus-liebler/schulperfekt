using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Stundenplan;
using Noten = SchulPerfekt.Fachregeln.Noten;

namespace SchulPerfekt.Application.Leistung;

/// <summary>Gefährdetes Fach eines Kindes laut Notenvorschlag (5 oder 6 ⚑ Versetzungsregel).</summary>
public sealed record Gefaehrdung(Guid KindId, string Kind, Guid FachId, string Fach, int Note);

public sealed record Warnungszeile(Guid Id, Guid KindId, string Kind, DateOnly ErteiltAm, IReadOnlyList<string> Faecher, string Pruefcode, DateOnly? ZugestelltAm);

/// <summary>
/// Warnung bei Versetzungsgefährdung („blauer Brief“, UC-607, FA-607): Kandidaten aus den Notenvorschlägen aller Fächer der Klasse, Warnung je Kind
/// als versiegeltes Schreiben und als Nachricht an die Eltern mit Lesebestätigung; der Zustellnachweis ist die erste Bestätigung (abgeleitet, nicht
/// gespeichert). Die Zeugniskonferenz sieht, ob eine Gefährdung ohne Warnung vorliegt (⚑ Landesrecht: ohne Warnung ggf. keine Nichtversetzung).
/// </summary>
public sealed class WarnungDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, LeistungDienst leistung, Personenverzeichnis verzeichnis,
    Dokumentdienst dokumente, KommunikationDienst kommunikation)
{
    private Gegenstandsbereich Gruppe(Guid klasse) => new(ausfuehrung.Schule, [klasse]);

    public async Task<IReadOnlyList<Gefaehrdung>> KandidatenAsync(Guid klasse, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, Gruppe(klasse), abbruch);
        var heute = ausfuehrung.Heute;
        var ergebnis = new List<Gefaehrdung>();
        foreach (var (fach, _, name) in await leistung.FaecherAsync(klasse, heute, abbruch))
        {
            var buch = await leistung.NotenbuchAsync(klasse, fach, heute, abbruch);
            ergebnis.AddRange(buch.Zeilen.Where(z => z.Vorschlag >= 5).Select(z => new Gefaehrdung(z.PersonId, z.Name, fach, name, z.Vorschlag!.Value)));
        }

        return ergebnis.OrderBy(g => g.Kind, StringComparer.CurrentCulture).ThenBy(g => g.Fach, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Warnung erteilen: versiegeltes Schreiben, Nachricht mit Lesebestätigung an die Sorgeberechtigten.</summary>
    public async Task<Guid> WarnenAsync(Guid klasse, Guid kind, IReadOnlyList<(Guid FachId, int? Note)> faecher, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Leistung, new Gegenstandsbereich(ausfuehrung.Schule, [klasse], kind), abbruch);
        if (faecher.Count == 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte mindestens ein gefährdetes Fach angeben.");
        }

        var heute = ausfuehrung.Heute;
        var (sj, halbjahr) = await leistung.HalbjahrAsync(heute, abbruch);
        if (await db.Q<Leistungswarnung>().AnyAsync(w => w.KindId == kind && w.SchuljahrId == sj.Id && w.Halbjahr == halbjahr, abbruch))
        {
            throw new FachlicherFehler("SCHON_GEWARNT", "Für dieses Halbjahr ist schon eine Warnung erteilt.");
        }

        var ids = faecher.Select(f => f.FachId).ToList();
        var fachnamen = await db.Gueltig<Fachangaben>(heute).Where(f => ids.Contains(f.FachId)).ToDictionaryAsync(f => f.FachId, f => f.Name, abbruch);
        var name = await verzeichnis.KurzAsync(kind, heute, abbruch);
        var liste = string.Join("\n", faecher.Select(f => $"- {fachnamen.GetValueOrDefault(f.FachId, "Fach")}{(f.Note is { } n ? $" (derzeit {Noten.Text(n)})" : "")}"));
        var text = $"""
            Sehr geehrte Eltern von {name.Anzeigename} (Klasse {name.Klasse}),

            die Leistungen Ihres Kindes sind im {halbjahr}. Halbjahr des Schuljahres {sj.Name} in folgenden Fächern nicht ausreichend:
            {liste}

            Wenn sich die Leistungen nicht verbessern, ist die Versetzung gefährdet. Wir bieten Ihnen gern ein Gespräch an.
            """;
        var v = vorgaenge.Neu($"Warnung Versetzungsgefährdung: {name.Anzeigename}", Umkehrbarkeit.NurKorrigierbar);
        vorgaenge.Bezug(v, "Person", kind);
        var w = new Leistungswarnung { SchuleId = ausfuehrung.Schule, KindId = kind, SchuljahrId = sj.Id, Halbjahr = halbjahr, ErteiltAm = heute, VorgangId = v.Id };
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Leistungswarnung, "Leistungswarnung", w.Id, heute, $"Warnung Versetzungsgefährdung – {name.Anzeigename}", text,
            abbruch: abbruch);
        w.DokumentId = d.Id;
        var nachricht = await kommunikation.EntwurfAsync($"Wichtig: Leistungsstand von {name.Vorname}",
            text + $"\n\nDas versiegelte Schreiben: pruefen/{d.Pruefcode}\nBitte bestätigen Sie, dass Sie die Nachricht gelesen haben.",
            [new Nachrichtenziel { Art = Zielart.Kind, KindId = kind }], Wichtigkeit.Dringend, Bestaetigungsregel.MindestensEinSorgeberechtigter, Bestaetigungsart.Gelesen,
            heute.AddDays(7), 3, abbruch: abbruch);
        w.NachrichtId = nachricht;
        db.Add(w);
        foreach (var f in faecher)
        {
            db.Add(new Leistungswarnungsfach { LeistungswarnungId = w.Id, FachId = f.FachId, Note = f.Note });
        }

        await db.SaveChangesAsync(abbruch);
        await kommunikation.VersendenAsync(nachricht, abbruch);
        return w.Id;
    }

    /// <summary>Warnungen der Klasse im laufenden Schuljahr mit Zustellnachweis (erste Bestätigung der Eltern).</summary>
    public async Task<IReadOnlyList<Warnungszeile>> WarnungenAsync(Guid klasse, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, Gruppe(klasse), abbruch);
        var heute = ausfuehrung.Heute;
        var (sj, _) = await leistung.HalbjahrAsync(heute, abbruch);
        var warnungen = await db.Q<Leistungswarnung>().Where(w => w.SchuleId == ausfuehrung.Schule && w.SchuljahrId == sj.Id).ToListAsync(abbruch);
        var klassen = await verzeichnis.KlassenAsync(warnungen.Select(w => w.KindId).Distinct().ToList(), heute, abbruch);
        warnungen = warnungen.Where(w => klassen.GetValueOrDefault(w.KindId).Id == klasse).ToList();
        var ids = warnungen.Select(w => w.Id).ToList();
        var faecher = (await db.Q<Leistungswarnungsfach>().Where(f => ids.Contains(f.LeistungswarnungId)).ToListAsync(abbruch)).ToLookup(f => f.LeistungswarnungId);
        var fachIds = faecher.SelectMany(g => g).Select(f => f.FachId).Distinct().ToList();
        var fachnamen = await db.Gueltig<Fachangaben>(heute).Where(f => fachIds.Contains(f.FachId)).ToDictionaryAsync(f => f.FachId, f => f.Name, abbruch);
        var nachrichten = warnungen.Select(w => w.NachrichtId).ToList();
        var bestaetigt = await (from b in db.Q<Bestaetigung>().Where(b => nachrichten.Contains(b.NachrichtId))
                                join v in db.Q<Vorgang>() on b.VorgangId equals v.Id
                                group v.Zeitpunkt by b.NachrichtId into g
                                select new { Nachricht = g.Key, Erste = g.Min() }).ToDictionaryAsync(x => x.Nachricht, x => x.Erste, abbruch);
        var dokumentIds = warnungen.Select(w => w.DokumentId).ToList();
        var codes = await db.Q<Dokument>().Where(d => dokumentIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Pruefcode, abbruch);
        var namen = await verzeichnis.KurzAsync(warnungen.Select(w => w.KindId).Distinct(), heute, abbruch);
        return warnungen.Select(w => new Warnungszeile(w.Id, w.KindId, namen.GetValueOrDefault(w.KindId)?.Anzeigename ?? "?", w.ErteiltAm,
                faecher[w.Id].Select(f => fachnamen.GetValueOrDefault(f.FachId, "Fach")).ToList(), codes.GetValueOrDefault(w.DokumentId, ""),
                bestaetigt.TryGetValue(w.NachrichtId, out var z) ? DateOnly.FromDateTime(Schulzeit.Lokal(z)) : null))
            .OrderBy(x => x.Kind, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Kinder mit Warnung im angegebenen Schuljahr (für die Zeugniskonferenz).</summary>
    public async Task<HashSet<Guid>> GewarntAsync(Guid schuljahr, CancellationToken abbruch = default) =>
        (await db.Q<Leistungswarnung>().Where(w => w.SchuleId == ausfuehrung.Schule && w.SchuljahrId == schuljahr).Select(w => w.KindId).ToListAsync(abbruch)).ToHashSet();
}
