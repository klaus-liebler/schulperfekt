using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Campus;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Application.Campus;

public sealed record Speiseplanzeile(Guid Id, DateOnly Tag, string Gericht, bool Vegetarisch, Allergene Allergene, decimal Preis, int Bestellt, int Abbestellt, int Ausgegeben);

public sealed record Kindessen(Guid EssenId, DateOnly Tag, string Gericht, bool Vegetarisch, Allergene Allergene, decimal Preis, Guid? BestellungId, bool Abbestellt,
    string? Abbestellgrund, bool Ausgegeben, bool Aenderbar);

public sealed record Mensakind(Guid KindId, string Vorname, string? Klasse, decimal Guthaben, IReadOnlyList<Kindessen> Essen, IReadOnlyList<Mensabuchungszeile>? Buchungen = null);

/// <summary>Buchung auf dem Mensakonto (für das Sekretariat); Aufladungen lassen sich per Gegenbuchung stornieren.</summary>
public sealed record Mensabuchungszeile(Guid Id, DateTimeOffset Zeitpunkt, decimal Betrag, string Text, bool Aufladung, bool Storniert, bool IstStorno);

public sealed record Ausgabeergebnis(bool Ok, string Text, string? Name, string? Gericht);

/// <summary>
/// Mensa (Modul 25, FA-2504, schlanke erste Version): Speiseplan mit Allergenkennzeichnung, Bestellung durch Eltern bis zum Bestellschluss
/// (8:00 Uhr am Tag ⚑ Schulregel), Mensakonto mit Guthaben (Aufladung im Sekretariat), Ausgabe per Ausweis und automatische Abbestellung bei
/// Krankmeldung (<see cref="MensaEmpfaenger"/>). Das Guthaben ist die Summe der Buchungen, nie ein gespeicherter Wert.
/// </summary>
public sealed class MensaDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    Familienmodell familie, CampusDienst campus)
{
    /// <summary>Bestellschluss am Tag selbst (Ortszeit) ⚑ Schulregel.</summary>
    public static readonly TimeOnly Bestellschluss = new(8, 0);

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    /// <summary>Ob für einen Tag noch bestellt oder abbestellt werden kann.</summary>
    public static bool Aenderbar(DateOnly tag, DateTimeOffset jetzt)
    {
        var lokal = Schulzeit.Lokal(jetzt);
        var heute = DateOnly.FromDateTime(lokal);
        return tag > heute || tag == heute && TimeOnly.FromDateTime(lokal) < Bestellschluss;
    }

    public async Task<Guid> EssenAsync(DateOnly tag, string gericht, bool vegetarisch, Allergene allergene, decimal preis, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Mensa, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(gericht) || preis < 0)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Gericht und Preis angeben.");
        }

        var e = new Mensaessen { SchuleId = ausfuehrung.Schule, Tag = tag, Gericht = gericht.Trim(), Vegetarisch = vegetarisch, Allergene = allergene, Preis = preis };
        db.Add(e);
        await db.SaveChangesAsync(abbruch);
        return e.Id;
    }

    /// <summary>Speiseplan mit Bestellzahlen (Küche, Sekretariat, Ganztag).</summary>
    public async Task<IReadOnlyList<Speiseplanzeile>> SpeiseplanAsync(DateOnly von, DateOnly bis, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Mensa, Schulbereich, abbruch);
        var essen = await db.Q<Mensaessen>().Where(e => e.SchuleId == ausfuehrung.Schule && e.Tag >= von && e.Tag <= bis).OrderBy(e => e.Tag).ThenBy(e => e.Vegetarisch)
            .ToListAsync(abbruch);
        var ids = essen.Select(e => e.Id).ToList();
        var b = (await db.Q<Essensbestellung>().Where(x => ids.Contains(x.MensaessenId)).ToListAsync(abbruch)).ToLookup(x => x.MensaessenId);
        return essen.Select(e => new Speiseplanzeile(e.Id, e.Tag, e.Gericht, e.Vegetarisch, e.Allergene, e.Preis, b[e.Id].Count(x => x.AbbestelltAm is null),
            b[e.Id].Count(x => x.AbbestelltAm is not null), b[e.Id].Count(x => x.AusgegebenUm is not null))).ToList();
    }

    private async Task<bool> PersonalAsync(CancellationToken abbruch) =>
        (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Mensa, Schulbereich, abbruch)).Erlaubt;

    private async Task KindPruefenAsync(Guid kind, CancellationToken abbruch)
    {
        if (await PersonalAsync(abbruch))
        {
            return;
        }

        var (darf, begruendung) = await familie.DarfAsync(ausfuehrung.Person, kind, Befugnis.Zahlung, ausfuehrung.Heute, abbruch);
        if (!darf)
        {
            throw new FachlicherFehler("KEIN_RECHT", $"Essen bestellen dürfen Sorgeberechtigte mit Zahlungsbefugnis. {begruendung}");
        }
    }

    private async Task<decimal> GuthabenIntern(Guid kind, CancellationToken abbruch) =>
        await db.Q<Mensabuchung>().Where(b => b.SchuleId == ausfuehrung.Schule && b.KindId == kind).SumAsync(b => (decimal?)b.Betrag, abbruch) ?? 0m;

    /// <summary>Essen bestellen (Eltern, bis Bestellschluss, nur mit Guthaben; je Kind und Tag ein Essen).</summary>
    public async Task<Guid> BestellenAsync(Guid essen, Guid kind, CancellationToken abbruch = default)
    {
        await KindPruefenAsync(kind, abbruch);
        var e = await db.Q<Mensaessen>().SingleOrDefaultAsync(x => x.Id == essen && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Essen gibt es nicht.");
        if (!Aenderbar(e.Tag, ausfuehrung.Jetzt))
        {
            throw new FachlicherFehler("BESTELLSCHLUSS", $"Bestellschluss war am {e.Tag:dd.MM.} um {Bestellschluss:HH\\:mm} Uhr.");
        }

        var tag = e.Tag;
        var schon = await (from b in db.Q<Essensbestellung>()
                           join m in db.Q<Mensaessen>() on b.MensaessenId equals m.Id
                           where b.KindId == kind && m.Tag == tag && b.AbbestelltAm == null
                           select b.Id).AnyAsync(abbruch);
        if (schon)
        {
            throw new FachlicherFehler("SCHON_BESTELLT", "Für diesen Tag ist schon ein Essen bestellt; bitte zuerst abbestellen.");
        }

        if (await GuthabenIntern(kind, abbruch) < e.Preis)
        {
            throw new FachlicherFehler("GUTHABEN", "Das Guthaben reicht nicht. Bitte im Sekretariat aufladen (Überweisung oder bar).");
        }

        var bestellung = new Essensbestellung { MensaessenId = e.Id, KindId = kind, BestelltVonId = ausfuehrung.Person };
        db.Add(bestellung);
        db.Add(new Mensabuchung
        {
            SchuleId = ausfuehrung.Schule, KindId = kind, Betrag = -e.Preis, Text = $"Essen {e.Tag:dd.MM.}: {e.Gericht}", Zeitpunkt = ausfuehrung.Jetzt,
            EssensbestellungId = bestellung.Id,
        });
        await db.SaveChangesAsync(abbruch);
        return bestellung.Id;
    }

    public async Task AbbestellenAsync(Guid bestellung, CancellationToken abbruch = default)
    {
        var b = await db.Q<Essensbestellung>().SingleOrDefaultAsync(x => x.Id == bestellung, abbruch) ?? throw new FachlicherFehler("UNBEKANNT", "Diese Bestellung gibt es nicht.");
        await KindPruefenAsync(b.KindId, abbruch);
        var e = await db.Q<Mensaessen>().SingleAsync(x => x.Id == b.MensaessenId, abbruch);
        if (!Aenderbar(e.Tag, ausfuehrung.Jetzt))
        {
            throw new FachlicherFehler("BESTELLSCHLUSS", $"Abbestellen ging bis {e.Tag:dd.MM.}, {Bestellschluss:HH\\:mm} Uhr.");
        }

        Abbestellen(b, e, "abbestellt", ausfuehrung.Heute, ausfuehrung.Jetzt);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Abbestellung mit Gutschrift (auch für den Empfänger der Krankmeldung).</summary>
    internal void Abbestellen(Essensbestellung b, Mensaessen e, string grund, DateOnly heute, DateTimeOffset jetzt)
    {
        if (b.AbbestelltAm is not null || b.AusgegebenUm is not null)
        {
            return;
        }

        b.AbbestelltAm = heute;
        b.Abbestellgrund = grund;
        db.Add(new Mensabuchung { SchuleId = e.SchuleId, KindId = b.KindId, Betrag = e.Preis, Text = $"Gutschrift {e.Tag:dd.MM.} ({grund})", Zeitpunkt = jetzt,
            EssensbestellungId = b.Id });
    }

    /// <summary>Bestellte Essen der Teilnehmenden einer genehmigten Veranstaltung abbestellen (nur, solange der Tag noch änderbar ist).</summary>
    public async Task<int> FuerVeranstaltungAbbestellenAsync(IReadOnlyCollection<Guid> kinder, DateOnly von, DateOnly bis, string anlass, CancellationToken abbruch = default)
    {
        var offen = await (from b in db.Q<Essensbestellung>()
                           join m in db.Q<Mensaessen>() on b.MensaessenId equals m.Id
                           where kinder.Contains(b.KindId) && m.SchuleId == ausfuehrung.Schule && m.Tag >= von && m.Tag <= bis && b.AbbestelltAm == null && b.AusgegebenUm == null
                           select new { b, m }).ToListAsync(abbruch);
        var treffer = offen.Where(x => Aenderbar(x.m.Tag, ausfuehrung.Jetzt)).ToList();
        foreach (var x in treffer)
        {
            Abbestellen(x.b, x.m, anlass, ausfuehrung.Heute, ausfuehrung.Jetzt);
        }

        return treffer.Count;
    }

    /// <summary>Guthaben aufladen (Sekretariat), z. B. nach Überweisung oder Bareinzahlung.</summary>
    public async Task AufladenAsync(Guid kind, decimal betrag, string text, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Finanzen, Schulbereich, abbruch);
        if (betrag is <= 0 or > 500)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Bitte einen Betrag zwischen 0,01 und 500 Euro angeben.");
        }

        var v = vorgaenge.Neu("Mensakonto aufgeladen");
        db.Add(new Mensabuchung { SchuleId = ausfuehrung.Schule, KindId = kind, Betrag = betrag, Text = string.IsNullOrWhiteSpace(text) ? "Aufladung" : text.Trim(),
            Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>
    /// Fehlerhafte Aufladung stornieren (Korrekturregel): Gegenbuchung mit Grund, die Aufladung bleibt sichtbar. Nur Aufladungen; Essen werden über
    /// „Abbestellen“ gutgeschrieben.
    /// </summary>
    public async Task AufladungStornierenAsync(Guid buchung, string? grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Finanzen, Schulbereich, abbruch);
        var b = await db.Q<Mensabuchung>().SingleOrDefaultAsync(x => x.Id == buchung && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Buchung gibt es nicht.");
        if (b.Betrag <= 0 || b.EssensbestellungId is not null || b.StornoVonId is not null)
        {
            throw new FachlicherFehler("KEINE_AUFLADUNG", "Stornieren lassen sich nur Aufladungen.");
        }

        if (await db.Q<Mensabuchung>().AnyAsync(x => x.StornoVonId == b.Id, abbruch))
        {
            throw new FachlicherFehler("SCHON_STORNIERT", "Diese Aufladung ist schon storniert.");
        }

        var v0 = b.VorgangId is { } vid ? await db.Q<Vorgang>().Where(v => v.Id == vid).Select(v => new { v.KontoId }).FirstOrDefaultAsync(abbruch) : null;
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Finanzen, Schulbereich, abbruch)).Erlaubt;
        Korrekturregel.Pruefen(v0 is not null && v0.KontoId == ausfuehrung.KontoId, b.Zeitpunkt, ausfuehrung.Jetzt, verwaltung, grund);
        var v = vorgaenge.Neu("Aufladung storniert (Mensa)", Umkehrbarkeit.NurKorrigierbar, grund);
        db.Add(new Mensabuchung { SchuleId = b.SchuleId, KindId = b.KindId, Betrag = -b.Betrag, Text = $"Storno: {b.Text} ({Korrekturregel.Grund(grund)})",
            Zeitpunkt = ausfuehrung.Jetzt, StornoVonId = b.Id, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Ausgabe per Ausweis: heutiges, nicht abbestelltes Essen des Kindes als ausgegeben markieren.</summary>
    public async Task<Ausgabeergebnis> AusgebenAsync(string kennung, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Mensa, Schulbereich, abbruch);
        var p = await campus.AusweisPruefenOhneRechtAsync(kennung, abbruch);
        if (!p.Gueltig)
        {
            return new(false, p.Grund, null, null);
        }

        var heute = ausfuehrung.Heute;
        var treffer = await (from b in db.Q<Essensbestellung>()
                             join m in db.Q<Mensaessen>() on b.MensaessenId equals m.Id
                             where b.KindId == p.PersonId && m.Tag == heute && m.SchuleId == ausfuehrung.Schule && b.AbbestelltAm == null
                             select new { b, m.Gericht }).FirstOrDefaultAsync(abbruch);
        if (treffer is null)
        {
            return new(false, "Für heute ist kein Essen bestellt.", p.Name, null);
        }

        if (treffer.b.AusgegebenUm is not null)
        {
            return new(false, $"Schon ausgegeben um {Schulzeit.Lokal(treffer.b.AusgegebenUm.Value):HH:mm} Uhr.", p.Name, treffer.Gericht);
        }

        treffer.b.AusgegebenUm = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
        return new(true, "Guten Appetit!", p.Name, treffer.Gericht);
    }

    /// <summary>Sicht der Eltern: je Kind Guthaben und Speiseplan der nächsten 14 Tage mit eigener Bestellung.</summary>
    public async Task<IReadOnlyList<Mensakind>> ElternAsync(CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var kinder = await familie.KinderVonAsync(ausfuehrung.Person, Befugnis.Zahlung, heute, abbruch);
        return await KinderAsync(kinder, abbruch);
    }

    /// <summary>Sicht des Sekretariats auf ein Kind (Aufladen, Bestellen für Eltern ohne App).</summary>
    public async Task<Mensakind?> KindAsync(Guid kind, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Mensa, Schulbereich, abbruch);
        return (await KinderAsync([kind], abbruch)).FirstOrDefault();
    }

    private async Task<IReadOnlyList<Mensakind>> KinderAsync(IReadOnlyList<Guid> kinder, CancellationToken abbruch)
    {
        var heute = ausfuehrung.Heute;
        var bis = heute.AddDays(14);
        var namen = await verzeichnis.KurzAsync(kinder, heute, abbruch);
        var schulen = await db.Gueltig<Zugehoerigkeit>(heute).Where(z => kinder.Contains(z.PersonId) && z.SchuleId == ausfuehrung.Schule).Select(z => z.PersonId).ToListAsync(abbruch);
        var essen = await db.Q<Mensaessen>().Where(e => e.SchuleId == ausfuehrung.Schule && e.Tag >= heute && e.Tag <= bis).OrderBy(e => e.Tag).ThenBy(e => e.Vegetarisch)
            .ToListAsync(abbruch);
        var ids = essen.Select(e => e.Id).ToList();
        var bestellungen = await db.Q<Essensbestellung>().Where(b => ids.Contains(b.MensaessenId) && kinder.Contains(b.KindId)).ToListAsync(abbruch);
        var ergebnis = new List<Mensakind>();
        foreach (var k in kinder.Where(schulen.Contains))
        {
            var guthaben = await GuthabenIntern(k, abbruch);
            var zeilen = essen.Select(e =>
            {
                var b = bestellungen.Where(x => x.KindId == k && x.MensaessenId == e.Id).OrderBy(x => x.AbbestelltAm is null ? 0 : 1).FirstOrDefault();
                return new Kindessen(e.Id, e.Tag, e.Gericht, e.Vegetarisch, e.Allergene, e.Preis, b?.Id, b?.AbbestelltAm is not null, b?.Abbestellgrund, b?.AusgegebenUm is not null,
                    Aenderbar(e.Tag, ausfuehrung.Jetzt));
            }).ToList();
            var p = namen.GetValueOrDefault(k);
            var buchungen = await db.Q<Mensabuchung>().Where(b => b.SchuleId == ausfuehrung.Schule && b.KindId == k).OrderByDescending(b => b.Zeitpunkt).Take(15)
                .ToListAsync(abbruch);
            var storniert = await db.Q<Mensabuchung>().Where(b => b.KindId == k && b.StornoVonId != null).Select(b => b.StornoVonId!.Value).ToListAsync(abbruch);
            ergebnis.Add(new Mensakind(k, p?.Vorname ?? "?", p?.Klasse, guthaben, zeilen,
                buchungen.Select(b => new Mensabuchungszeile(b.Id, b.Zeitpunkt, b.Betrag, b.Text, b.Betrag > 0 && b.EssensbestellungId is null && b.StornoVonId is null,
                    storniert.Contains(b.Id), b.StornoVonId is not null)).ToList()));
        }

        return ergebnis;
    }
}

/// <summary>Bei Krankmeldung eines Kindes bestellte Essen automatisch abbestellen – heute nur vor dem Bestellschluss, danach alle Folgetage (UC-2504).</summary>
public sealed class MensaEmpfaenger(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, MensaDienst mensa) : IEreignisempfaenger
{
    public string Name => "Mensa bei Krankmeldung abbestellen";

    public bool Interessiert(string art) => art is Ereignisarten.SchuelerabwesenheitGemeldet or Ereignisarten.SchuelerabwesenheitGeaendert;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        var meldung = await db.Q<Schuelerabwesenheit>().SingleOrDefaultAsync(m => m.Id == ereignis.GegenstandId, abbruch);
        if (meldung is null)
        {
            return;
        }

        var zeitraeume = await db.Q<Schuelerabwesenheitszeitraum>().Where(z => z.SchuelerabwesenheitId == meldung.Id && z.ErsetztDurchId == null).ToListAsync(abbruch);
        var jetzt = ausfuehrung.Jetzt;
        var heute = DateOnly.FromDateTime(Schulzeit.Lokal(jetzt));
        var offen = await (from b in db.Q<Essensbestellung>()
                           join m in db.Q<Mensaessen>() on b.MensaessenId equals m.Id
                           where b.KindId == meldung.KindId && m.Tag >= heute && b.AbbestelltAm == null && b.AusgegebenUm == null
                           select new { b, m }).ToListAsync(abbruch);
        var treffer = offen.Where(x => zeitraeume.Any(z => z.GueltigVon <= x.m.Tag && (z.GueltigBis is null || x.m.Tag < z.GueltigBis)) && MensaDienst.Aenderbar(x.m.Tag, jetzt))
            .ToList();
        if (treffer.Count == 0)
        {
            return;
        }

        ausfuehrung.SchuleId ??= meldung.SchuleId;
        foreach (var x in treffer)
        {
            mensa.Abbestellen(x.b, x.m, "Krankmeldung", heute, jetzt);
        }

        vorgaenge.Neu($"Mensa: {treffer.Count} Essen wegen Krankmeldung abbestellt", Umkehrbarkeit.NurKorrigierbar, schuleId: meldung.SchuleId);
        await db.SaveChangesAsync(abbruch);
    }
}
