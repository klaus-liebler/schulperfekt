using System.ComponentModel;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Ganztag;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Application.Ganztag;

public enum Ganztagsstatus
{
    [Description("erwartet")]
    Erwartet,
    [Description("da")]
    Angekommen,
    [Description("abgeholt")]
    Abgeholt,
    [Description("allein gegangen")]
    AlleinGegangen,
    [Description("fehlt heute")]
    Fehlt,
}

public sealed record Abholer(Guid PersonId, string Name, string Grundlage);

/// <summary>Zeile der Tagesliste im Ganztag.</summary>
public sealed record Ganztagszeile(Guid PersonId, string Name, string? Klasse, TimeOnly Ende, Heimweg Heimweg, Ganztagsausnahme? Ausnahme, Ganztagsstatus Status,
    DateTimeOffset? Ankunft, DateTimeOffset? Abgang, string? AbgeholtVon, IReadOnlyList<Abholer> Abholberechtigte, string? Hinweis)
{
    /// <summary>Wie das Kind heute nach Hause kommt, mit Ausnahme.</summary>
    public string Heimwegtext => Ausnahme?.Art switch
    {
        Ganztagsausnahmeart.GehtAllein => "geht heute allein",
        Ganztagsausnahmeart.AndereAbholzeit => $"wird heute um {Ausnahme.Uhrzeit:HH\\:mm} abgeholt",
        Ganztagsausnahmeart.AndererAbholer => $"wird heute von {Ausnahme.Abholer} abgeholt",
        Ganztagsausnahmeart.Fehlt => "fehlt heute",
        _ => Heimweg == Heimweg.Abholung ? $"wird um {Ende:HH\\:mm} abgeholt" : $"{Heimweg.Anzeigetext()} um {Ende:HH\\:mm}",
    };
}

/// <summary>
/// Offene Ganztagsschule (FA-510, UC-509): Wochenbuchungen, Ausnahmen der Eltern für einen Tag, Ankunft und Abgang. Abholen darf nur, wer laut
/// Familienmodell abholberechtigt ist (Sorgeberechtigte ohne Abholverbot, abholberechtigte Bezugspersonen) oder für heute von den Eltern
/// genannt wurde. Ein Abholverbot sperrt immer; sonst geht eine Abweichung nur mit Begründung (z. B. „Mutter telefonisch erreicht“, NFA-21),
/// und die Eltern werden informiert.
/// </summary>
public sealed class GanztagDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    Familienmodell familie, KlassenbuchDienst klassenbuch)
{
    public const string Abweichung = "Ganztag.Abweichung";

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    private async Task<Gegenstandsbereich> KindbereichAsync(Guid kind, CancellationToken abbruch)
    {
        var klasse = (await verzeichnis.KlassenAsync([kind], ausfuehrung.Heute, abbruch)).GetValueOrDefault(kind).Id;
        return new Gegenstandsbereich(ausfuehrung.Schule, klasse == Guid.Empty ? null : [klasse], kind);
    }

    public static int Wochentag(DateOnly tag) => tag.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)tag.DayOfWeek;

    /// <summary>Wochenbuchung setzen bzw. mit <paramref name="ende"/> = null für diesen Wochentag beenden (ab dem Tag).</summary>
    public async Task BuchenAsync(Guid kind, int wochentag, TimeOnly? ende, Heimweg heimweg, DateOnly ab, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Ganztag, Schulbereich, abbruch);
        if (wochentag is < 1 or > 5)
        {
            throw new FachlicherFehler("WOCHENTAG_UNGUELTIG", "Der Ganztag ist montags bis freitags (1 bis 5).");
        }

        var v = vorgaenge.Neu(ende is null ? "Ganztagsbuchung beendet" : "Ganztag gebucht");
        vorgaenge.Bezug(v, "Person", kind);
        var alt = await db.Q<Ganztagsbuchung>().Where(b => b.PersonId == kind && b.Wochentag == wochentag).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alt, ende is { } e ? new Ganztagsbuchung { PersonId = kind, Wochentag = wochentag, Ende = e, Heimweg = heimweg } : null, ab, null, v,
            alt.Count == 0 ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Ausnahme für einen Tag (Eltern in der App oder Ganztag); die jüngste Ausnahme des Tages gilt.</summary>
    public async Task<NaechsteSchritte> AusnahmeAsync(Guid kind, DateOnly tag, Ganztagsausnahmeart art, TimeOnly? uhrzeit, string? abholer, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Ganztag, await KindbereichAsync(kind, abbruch), abbruch);
        if (tag < ausfuehrung.Heute)
        {
            throw new FachlicherFehler("TAG_VERGANGEN", "Ausnahmen gelten für heute oder einen späteren Tag.");
        }

        if (art == Ganztagsausnahmeart.AndereAbholzeit && uhrzeit is null)
        {
            throw new FachlicherFehler("UHRZEIT_FEHLT", "Bitte die Uhrzeit der Abholung angeben.");
        }

        if (art == Ganztagsausnahmeart.AndererAbholer && string.IsNullOrWhiteSpace(abholer))
        {
            throw new FachlicherFehler("ABHOLER_FEHLT", "Bitte angeben, wer das Kind heute abholt (Name, ggf. Ausweis zeigen lassen).");
        }

        if (!await db.Gueltig<Ganztagsbuchung>(tag).AnyAsync(b => b.PersonId == kind && b.Wochentag == Wochentag(tag), abbruch))
        {
            throw new FachlicherFehler("NICHT_GEBUCHT", $"Für {tag:dddd}, {tag:dd.MM.} ist kein Ganztag gebucht – eine Ausnahme ist nicht nötig.");
        }

        var v = vorgaenge.Neu($"Ganztag: {art.Anzeigetext()}");
        vorgaenge.Bezug(v, "Person", kind);
        db.Add(new Ganztagsausnahme { PersonId = kind, Tag = tag, Art = art, Uhrzeit = uhrzeit, Abholer = abholer?.Trim(), VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Der Ganztag weiß Bescheid: {art.Anzeigetext()}.");
    }

    /// <summary>Ganztag eines Kindes an einem Tag (für Eltern in der App): Buchung und jüngste Ausnahme; null = nicht gebucht.</summary>
    public async Task<(Ganztagsbuchung Buchung, Ganztagsausnahme? Ausnahme)?> KindAsync(Guid kind, DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Ganztag, await KindbereichAsync(kind, abbruch), abbruch);
        var b = await db.Gueltig<Ganztagsbuchung>(tag).FirstOrDefaultAsync(x => x.PersonId == kind && x.Wochentag == Wochentag(tag), abbruch);
        if (b is null)
        {
            return null;
        }

        var a = await db.Q<Ganztagsausnahme>().Where(x => x.PersonId == kind && x.Tag == tag).OrderByDescending(x => x.Id).FirstOrDefaultAsync(abbruch);
        return (b, a);
    }

    public async Task<IReadOnlyList<Abholer>> AbholberechtigteAsync(Guid kind, DateOnly tag, CancellationToken abbruch = default)
    {
        var befugte = (await familie.BefugteAsync(kind, Befugnis.Abholung, tag, abbruch)).Where(b => b.PersonId is not null && b.PersonId != kind).ToList();
        var namen = await verzeichnis.KurzAsync(befugte.Select(b => b.PersonId!.Value), tag, abbruch);
        return befugte.Select(b => new Abholer(b.PersonId!.Value, namen[b.PersonId!.Value].Anzeigename, b.Grundlage)).DistinctBy(a => a.PersonId).ToList();
    }

    public async Task<IReadOnlyList<Ganztagszeile>> TageslisteAsync(DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Ganztag, Schulbereich, abbruch);
        var schueler = await db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == ausfuehrung.Schule && z.Art == Zugehoerigkeitsart.Schueler)
            .Select(z => z.PersonId).ToListAsync(abbruch);
        var buchungen = await db.Gueltig<Ganztagsbuchung>(tag).Where(b => b.Wochentag == Wochentag(tag) && schueler.Contains(b.PersonId)).ToListAsync(abbruch);
        var kinder = buchungen.Select(b => b.PersonId).ToList();
        var ausnahmen = (await db.Q<Ganztagsausnahme>().Where(a => a.Tag == tag && kinder.Contains(a.PersonId)).OrderBy(a => a.Id).ToListAsync(abbruch))
            .GroupBy(a => a.PersonId).ToDictionary(g => g.Key, g => g.Last());
        var anwesenheit = (await db.Q<Ganztagsanwesenheit>().Where(a => a.Tag == tag && kinder.Contains(a.PersonId)).OrderBy(a => a.Zeitpunkt).ToListAsync(abbruch))
            .ToLookup(a => a.PersonId);
        var namen = await verzeichnis.KurzAsync(kinder.Concat(anwesenheit.SelectMany(g => g).Where(a => a.AbholendePersonId is not null).Select(a => a.AbholendePersonId!.Value)), tag, abbruch);
        var erklaerungen = await klassenbuch.ErklaerungenAsync(kinder, tag, 1, abbruch);
        var zeilen = new List<Ganztagszeile>();
        foreach (var b in buchungen)
        {
            var a = anwesenheit[b.PersonId].ToList();
            var ankunft = a.LastOrDefault(x => x.Art == Ganztagsereignisart.Ankunft);
            var abgang = a.LastOrDefault(x => x.Art != Ganztagsereignisart.Ankunft && (ankunft is null || x.Zeitpunkt >= ankunft.Zeitpunkt));
            var aus = ausnahmen.GetValueOrDefault(b.PersonId);
            var status = abgang is not null ? (abgang.Art == Ganztagsereignisart.Abholung ? Ganztagsstatus.Abgeholt : Ganztagsstatus.AlleinGegangen)
                : ankunft is not null ? Ganztagsstatus.Angekommen
                : aus?.Art == Ganztagsausnahmeart.Fehlt || erklaerungen[b.PersonId].Count > 0 ? Ganztagsstatus.Fehlt : Ganztagsstatus.Erwartet;
            var hinweis = erklaerungen[b.PersonId].Select(e => e.Text).FirstOrDefault();
            if (status == Ganztagsstatus.Angekommen && hinweis is not null)
            {
                hinweis = $"{hinweis}, ist aber da"; // NFA-21: Beobachtung vor Datenstand
            }

            zeilen.Add(new Ganztagszeile(b.PersonId, namen[b.PersonId].Anzeigename, namen[b.PersonId].Klasse, b.Ende, b.Heimweg, aus, status, ankunft?.Zeitpunkt,
                abgang?.Zeitpunkt, abgang?.AbholendePersonId is { } p ? namen.GetValueOrDefault(p)?.Anzeigename : abgang?.Grund,
                await AbholberechtigteAsync(b.PersonId, tag, abbruch), hinweis));
        }

        return zeilen.OrderBy(z => z.Klasse, StringComparer.CurrentCulture).ThenBy(z => z.Name, StringComparer.CurrentCulture).ToList();
    }

    public async Task AnkunftAsync(Guid kind, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Ganztag, Schulbereich, abbruch);
        var v = vorgaenge.Neu("Ganztag: angekommen");
        vorgaenge.Bezug(v, "Person", kind);
        db.Add(new Ganztagsanwesenheit { PersonId = kind, Tag = ausfuehrung.Heute, Art = Ganztagsereignisart.Ankunft, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Darf das Kind jetzt so gehen? Erklärt, warum nicht, und ob eine Begründung genügt.</summary>
    public async Task<(Freigabe Freigabe, bool MitBegruendungMoeglich)> AbgangPruefenAsync(Guid kind, Guid? abholer, CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var buchung = await db.Gueltig<Ganztagsbuchung>(tag).FirstOrDefaultAsync(b => b.PersonId == kind && b.Wochentag == Wochentag(tag), abbruch);
        var ausnahme = await db.Q<Ganztagsausnahme>().Where(a => a.PersonId == kind && a.Tag == tag).OrderByDescending(a => a.Id).FirstOrDefaultAsync(abbruch);
        if (abholer is null)
        {
            var allein = ausnahme?.Art == Ganztagsausnahmeart.GehtAllein
                         || (buchung?.Heimweg is Heimweg.Allein or Heimweg.Bus && ausnahme?.Art is not (Ganztagsausnahmeart.AndererAbholer or Ganztagsausnahmeart.AndereAbholzeit));
            return allein ? (Freigabe.Ja, false)
                : (Freigabe.Nein("NICHT_ALLEIN", "Dieses Kind wird abgeholt und darf laut Buchung nicht allein gehen. Abweichung nur nach Rücksprache mit den Eltern (Begründung)."), true);
        }

        if (await db.Gueltig<Sperre>(tag).AnyAsync(s => s.KindId == kind && s.GesperrtePersonId == abholer && s.Art == Sperrart.Abholverbot, abbruch))
        {
            return (Freigabe.Nein("ABHOLVERBOT", "Für diese Person besteht ein Abholverbot. Kind nicht mitgeben, Schulleitung informieren, im Zweifel 110."), false);
        }

        var (darf, grund) = await familie.DarfAsync(abholer.Value, kind, Befugnis.Abholung, tag, abbruch);
        return darf ? (Freigabe.Ja, false) : (Freigabe.Nein("NICHT_ABHOLBERECHTIGT", $"Nicht als abholberechtigt eingetragen ({grund}). Nur nach Rücksprache mit den Eltern (Begründung)."), true);
    }

    /// <summary>Abgang: abgeholt (mit abholender Person) oder allein; Abweichungen nur mit Begründung, Eltern werden dann informiert.</summary>
    public async Task<NaechsteSchritte> AbgangAsync(Guid kind, Guid? abholer, string? begruendung, string? abholerName = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Ganztag, Schulbereich, abbruch);
        var tag = ausfuehrung.Heute;
        var ausnahme = await db.Q<Ganztagsausnahme>().Where(a => a.PersonId == kind && a.Tag == tag).OrderByDescending(a => a.Id).FirstOrDefaultAsync(abbruch);
        var genannt = abholer is null && abholerName is { Length: > 0 } && ausnahme?.Art == Ganztagsausnahmeart.AndererAbholer;
        var (freigabe, mitBegruendung) = genannt ? (Freigabe.Ja, false) : await AbgangPruefenAsync(kind, abholer, abbruch);
        var abweichung = !freigabe.Erlaubt;
        if (abweichung && (!mitBegruendung || string.IsNullOrWhiteSpace(begruendung)))
        {
            freigabe.Sicherstellen();
        }

        var art = abholer is null && !genannt ? Ganztagsereignisart.AlleinGegangen : Ganztagsereignisart.Abholung;
        var v = vorgaenge.Neu(art == Ganztagsereignisart.Abholung ? "Ganztag: abgeholt" : "Ganztag: allein gegangen", Umkehrbarkeit.NurKorrigierbar, begruendung);
        vorgaenge.Bezug(v, "Person", kind);
        var grund = genannt ? $"laut Eltern heute: {abholerName}" : abweichung ? begruendung!.Trim() : null;
        db.Add(new Ganztagsanwesenheit
        {
            PersonId = kind, Tag = tag, Art = art, Zeitpunkt = ausfuehrung.Jetzt, AbholendePersonId = abholer, Grund = grund, VorgangId = v.Id,
        });
        if (abweichung)
        {
            vorgaenge.Ereignis(v, Abweichung, "Person", kind, tag);
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(abweichung ? "Abgang mit Begründung vermerkt; die Eltern werden informiert." : "Abgang vermerkt.");
    }
}

/// <summary>Abgang abweichend von der Regel (UC-509 „Eltern bei Abweichung informieren“).</summary>
public sealed class GanztagEmpfaenger(KommunikationDienst kommunikation, Personenverzeichnis verzeichnis, Datenbank db) : IEreignisempfaenger
{
    public string Name => "Eltern bei Abweichung im Ganztag informieren";

    public bool Interessiert(string art) => art == GanztagDienst.Abweichung;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        var tag = ereignis.Datum ?? DateOnly.FromDateTime(ereignis.Zeitpunkt.UtcDateTime);
        var kind = await verzeichnis.KurzAsync(ereignis.GegenstandId, tag, abbruch);
        var a = await db.Q<Ganztagsanwesenheit>().Where(x => x.VorgangId == ereignis.VorgangId).SingleAsync(abbruch);
        var wie = a.Art == Ganztagsereignisart.Abholung
            ? a.AbholendePersonId is { } p ? $"wurde von {(await verzeichnis.KurzAsync(p, tag, abbruch)).Anzeigename} abgeholt" : "wurde abgeholt"
            : "ist allein nach Hause gegangen";
        var nachricht = await kommunikation.EntwurfAsync($"{kind.Vorname} hat den Ganztag verlassen",
            $"{kind.Vorname} {wie} ({Schulzeit.Lokal(a.Zeitpunkt):HH:mm} Uhr). Das weicht von der Buchung bzw. den Abholberechtigten ab; vermerkt ist: „{a.Grund}“. " +
            "Falls das nicht abgesprochen war, melden Sie sich bitte sofort im Ganztag oder im Sekretariat.",
            [new Nachrichtenziel { Art = Zielart.Kind, KindId = ereignis.GegenstandId }], Wichtigkeit.Dringend, Bestaetigungsregel.Keine, Bestaetigungsart.Gelesen, tag, null,
            abbruch: abbruch);
        await kommunikation.VersendenAsync(nachricht, abbruch);
    }
}
