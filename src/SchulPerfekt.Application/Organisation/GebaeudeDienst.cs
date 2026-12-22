using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Organisation;

public sealed record Mangelzeile(Guid Id, string Titel, string Beschreibung, string? Ort, Dringlichkeit Dringlichkeit, string Melder, DateTimeOffset Zeitpunkt, Mangelstatus Status,
    string? Bemerkung, bool Foto);

public sealed record Fristzeile(Guid AnlageId, string Anlage, string? Raum, string Pruefart, DateOnly? Zuletzt, DateOnly Faellig, bool Ueberfaellig, bool Gesperrt);

public sealed record Schluesselzeile(Guid Id, string Nummer, string Schliessbereich, string? BeiPerson, DateTimeOffset? Seit, bool Verloren);

/// <summary>
/// Gebäude (Modul 11, Phase 3): Mängel mit Status und Weitergabe an Träger bzw. Firma (UC-1101, UC-1102, FA-1101), Anlagen mit Prüfpflichten und
/// Fristen (UC-1103, FA-1008, FA-1102; fällige Prüfungen werden Aufgaben der Haustechnik, nicht bestandene sperren die Anlage), Schlüssel und
/// Transponder mit Ausgabe, Rückgabe, Verlust und Rückgabe beim Abgang (UC-1105, FA-1104).
/// </summary>
public sealed class GebaeudeDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    AufgabenDienst aufgaben)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    // ---------- Mängel ----------

    public async Task<Guid> MeldenAsync(Guid? raum, Guid? anlage, string titel, string beschreibung, Dringlichkeit dringlichkeit, byte[]? foto, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(titel) || (raum is null && anlage is null))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte kurz sagen, was defekt ist, und den Raum bzw. die Anlage wählen.");
        }

        if (foto is { Length: > 2_000_000 })
        {
            throw new FachlicherFehler("FOTO_ZU_GROSS", "Das Foto ist größer als 2 MB – bitte verkleinert aufnehmen.");
        }

        var v = vorgaenge.Neu("Mangel gemeldet");
        var m = new Mangel
        {
            SchuleId = ausfuehrung.Schule, RaumId = raum, AnlageId = anlage, Titel = titel.Trim(), Beschreibung = beschreibung.Trim(), Dringlichkeit = dringlichkeit,
            MelderId = ausfuehrung.Person, Zeitpunkt = ausfuehrung.Jetzt, Foto = Fotoannahme.Optional(foto),
        };
        db.Add(m);
        db.Add(new Mangelstatuswechsel { MangelId = m.Id, Status = Mangelstatus.Gemeldet, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        vorgaenge.Bezug(v, "Mangel", m.Id);
        await aufgaben.AnlegenAsync(v, "Mangel", $"Mangel:{m.Id:N}", "Mangel", m.Id, Rolle.Haustechnik, null, $"Mangel: {m.Titel}",
            dringlichkeit == Dringlichkeit.Sofort ? ausfuehrung.Jetzt : ausfuehrung.Jetzt.AddDays(dringlichkeit == Dringlichkeit.Hoch ? 1 : 7), "maengel",
            dringlichkeit == Dringlichkeit.Sofort ? TimeSpan.FromHours(2) : null, abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return m.Id;
    }

    public async Task StatusAsync(Guid mangel, Mangelstatus status, string? bemerkung, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        var m = await db.Q<Mangel>().SingleOrDefaultAsync(x => x.Id == mangel && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Mangel gibt es nicht.");
        if (status is Mangelstatus.Weitergegeben or Mangelstatus.Abgelehnt && string.IsNullOrWhiteSpace(bemerkung))
        {
            throw new FachlicherFehler("BEMERKUNG_FEHLT", status == Mangelstatus.Weitergegeben ? "An wen weitergegeben (Träger, Firma, Ticketnummer)?" : "Warum abgelehnt?");
        }

        var v = vorgaenge.Neu($"Mangel: {status.Anzeigetext()}", Umkehrbarkeit.Umkehrbar, bemerkung);
        vorgaenge.Bezug(v, "Mangel", m.Id);
        db.Add(new Mangelstatuswechsel { MangelId = m.Id, Status = status, Bemerkung = bemerkung?.Trim(), Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        if (status is Mangelstatus.Erledigt or Mangelstatus.Abgelehnt)
        {
            await aufgaben.AutomatischSchliessenAsync(v, "Mangel", m.Id, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Mangelzeile>> MaengelAsync(bool nurOffene = true, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        var maengel = await db.Q<Mangel>().Where(m => m.SchuleId == ausfuehrung.Schule).OrderByDescending(m => m.Zeitpunkt).Take(300)
            .Select(m => new { m.Id, m.Titel, m.Beschreibung, m.RaumId, m.AnlageId, m.Dringlichkeit, m.MelderId, m.Zeitpunkt, Foto = m.Foto != null }).ToListAsync(abbruch);
        var ids = maengel.Select(m => m.Id).ToList();
        var status = (await db.Q<Mangelstatuswechsel>().Where(s => ids.Contains(s.MangelId)).OrderBy(s => s.Zeitpunkt).ThenBy(s => s.Id).ToListAsync(abbruch)).GroupBy(s => s.MangelId)
            .ToDictionary(g => g.Key, g => g.Last());
        var raeume = await db.Gueltig<Raumangaben>(ausfuehrung.Heute).ToDictionaryAsync(r => r.RaumId, r => r.Name, abbruch);
        var anlagen = await db.Q<Anlage>().Where(a => a.SchuleId == ausfuehrung.Schule).ToDictionaryAsync(a => a.Id, a => a.Bezeichnung, abbruch);
        var namen = await verzeichnis.KurzAsync(maengel.Select(m => m.MelderId), ausfuehrung.Heute, abbruch);
        return maengel.Select(m => new Mangelzeile(m.Id, m.Titel, m.Beschreibung,
                m.AnlageId is { } a ? anlagen.GetValueOrDefault(a) : m.RaumId is { } r ? raeume.GetValueOrDefault(r) : null, m.Dringlichkeit, namen[m.MelderId].Anzeigename,
                m.Zeitpunkt, status[m.Id].Status, status[m.Id].Bemerkung, m.Foto))
            .Where(z => !nurOffene || z.Status is not (Mangelstatus.Erledigt or Mangelstatus.Abgelehnt))
            .OrderByDescending(z => z.Dringlichkeit).ThenBy(z => z.Zeitpunkt).ToList();
    }

    // ---------- Anlagen und Prüffristen ----------

    public async Task<Guid> AnlageAsync(string bezeichnung, Anlagenart art, Guid? raum, string? kennung, IReadOnlyList<(string Pruefart, int Monate)> pflichten,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        if (pflichten.Any(p => p.Monate is < 1 or > 120))
        {
            throw new FachlicherFehler("INTERVALL", "Prüfintervalle zwischen 1 und 120 Monaten.");
        }

        var v = vorgaenge.Neu("Anlage erfasst");
        var a = new Anlage { SchuleId = ausfuehrung.Schule, Bezeichnung = bezeichnung.Trim(), Art = art, RaumId = raum, Kennung = kennung };
        db.Add(a);
        foreach (var (pruefart, monate) in pflichten)
        {
            db.Add(Zeitachse.Erfassen(new Pruefpflicht { AnlageId = a.Id, Pruefart = pruefart, IntervallMonate = monate }, ausfuehrung.Heute, null, v));
        }

        await db.SaveChangesAsync(abbruch);
        return a.Id;
    }

    public async Task PruefungAsync(Guid anlage, string pruefart, DateOnly datum, bool bestanden, string nachweis, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        if (datum > ausfuehrung.Heute || string.IsNullOrWhiteSpace(nachweis))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Prüfdatum (nicht in der Zukunft) und Nachweis (wer, Prüfnummer) angeben.");
        }

        var v = vorgaenge.Neu(bestanden ? "Prüfung bestanden" : "Prüfung nicht bestanden – Anlage gesperrt");
        vorgaenge.Bezug(v, "Anlage", anlage);
        db.Add(new Pruefung { AnlageId = anlage, Pruefart = pruefart, Datum = datum, Bestanden = bestanden, Nachweis = nachweis.Trim(), VorgangId = v.Id });
        if (bestanden)
        {
            await aufgaben.AutomatischSchliessenAsync(v, "PruefungFaellig", anlage, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Fristen aller Prüfpflichten: fällig = letzte Prüfung + Intervall bzw. sofort, wenn noch nie geprüft; gesperrt nach nicht bestandener Prüfung.</summary>
    public async Task<IReadOnlyList<Fristzeile>> FristenAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        return await FristenOhneRechteAsync(abbruch);
    }

    private async Task<IReadOnlyList<Fristzeile>> FristenOhneRechteAsync(CancellationToken abbruch)
    {
        var heute = ausfuehrung.Heute;
        var anlagen = await db.Q<Anlage>().Where(a => a.SchuleId == ausfuehrung.Schule).ToListAsync(abbruch);
        var ids = anlagen.Select(a => a.Id).ToList();
        var pflichten = await db.Gueltig<Pruefpflicht>(heute).Where(p => ids.Contains(p.AnlageId)).ToListAsync(abbruch);
        var pruefungen = await db.Q<Pruefung>().Where(p => ids.Contains(p.AnlageId)).OrderBy(p => p.Datum).ThenBy(p => p.Id).ToListAsync(abbruch);
        var raeume = await db.Gueltig<Raumangaben>(heute).ToDictionaryAsync(r => r.RaumId, r => r.Name, abbruch);
        return pflichten.Select(p =>
        {
            var a = anlagen.Single(x => x.Id == p.AnlageId);
            var letzte = pruefungen.LastOrDefault(x => x.AnlageId == p.AnlageId && x.Pruefart == p.Pruefart);
            var letzteBestanden = pruefungen.LastOrDefault(x => x.AnlageId == p.AnlageId && x.Pruefart == p.Pruefart && x.Bestanden);
            var faellig = letzteBestanden is null ? heute : letzteBestanden.Datum.AddMonths(p.IntervallMonate);
            return new Fristzeile(a.Id, a.Bezeichnung, a.RaumId is { } r ? raeume.GetValueOrDefault(r) : null, p.Pruefart, letzte?.Datum, faellig, faellig < heute,
                letzte is { Bestanden: false });
        }).OrderBy(f => f.Faellig).ToList();
    }

    /// <summary>Zeitplaner: Prüfungen, die in 30 Tagen fällig sind, werden Aufgaben der Haustechnik (einmal je Frist).</summary>
    public async Task<int> FristenPruefenAsync(Guid schule, CancellationToken abbruch = default)
    {
        var anzahl = 0;
        foreach (var f in (await FristenOhneRechteAsync(abbruch)).Where(f => f.Faellig <= ausfuehrung.Heute.AddDays(30)))
        {
            var v = vorgaenge.Neu("Prüfung fällig", Umkehrbarkeit.NurKorrigierbar, schuleId: schule);
            if (await aufgaben.AnlegenAsync(v, "PruefungFaellig", $"Pruefung:{f.AnlageId:N}:{f.Pruefart}:{f.Faellig:yyyyMMdd}", "Anlage", f.AnlageId, Rolle.Haustechnik, null,
                    $"{f.Pruefart}: {f.Anlage} fällig am {f.Faellig:dd.MM.yyyy}", Schulzeit.AlsUtc(f.Faellig, new TimeOnly(8, 0)), "pruefungen", abbruch: abbruch) is not null)
            {
                anzahl++;
            }
        }

        return anzahl;
    }

    // ---------- Schlüssel ----------

    public async Task<Guid> SchluesselAnlegenAsync(string nummer, string schliessbereich, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        if (await db.Q<Schluessel>().AnyAsync(s => s.SchuleId == ausfuehrung.Schule && s.Nummer == nummer.Trim(), abbruch))
        {
            throw new FachlicherFehler("DOPPELT", $"Schlüssel {nummer} gibt es schon.");
        }

        var s = new Schluessel { SchuleId = ausfuehrung.Schule, Nummer = nummer.Trim(), Schliessbereich = schliessbereich.Trim() };
        db.Add(s);
        vorgaenge.Neu("Schlüssel erfasst");
        await db.SaveChangesAsync(abbruch);
        return s.Id;
    }

    /// <summary>Wer einen Schlüssel bekommen kann: Beschäftigte der Schule, fehlertolerant gesucht (FA-3227); mit dem Recht der Schlüsselverwaltung.</summary>
    public async Task<IReadOnlyList<Personenkurz>> EmpfaengerSuchenAsync(string text, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        return await verzeichnis.BeschaeftigteSuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, 20, abbruch);
    }

    public async Task AusgebenAsync(Guid schluessel, Guid person, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        if (await db.Q<Schluesselausgabe>().AnyAsync(a => a.SchluesselId == schluessel && a.Verloren, abbruch))
        {
            throw new FachlicherFehler("VERLOREN", "Dieser Schlüssel ist als verloren gemeldet und kann nicht ausgegeben werden.");
        }

        if (await db.Q<Schluesselausgabe>().AnyAsync(a => a.SchluesselId == schluessel && a.RueckgabeUm == null && !a.Verloren, abbruch))
        {
            throw new FachlicherFehler("AUSGEGEBEN", "Dieser Schlüssel ist schon ausgegeben – bitte zuerst die Rückgabe vermerken.");
        }

        var v = vorgaenge.Neu("Schlüssel ausgegeben");
        vorgaenge.Bezug(v, "Person", person);
        db.Add(new Schluesselausgabe { SchluesselId = schluessel, PersonId = person, Ausgabe = ausfuehrung.Jetzt, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
    }

    public async Task ZurueckAsync(Guid schluessel, bool verloren, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        var a = await db.Q<Schluesselausgabe>().SingleOrDefaultAsync(x => x.SchluesselId == schluessel && x.RueckgabeUm == null && !x.Verloren, abbruch)
                ?? throw new FachlicherFehler("NICHT_AUSGEGEBEN", "Dieser Schlüssel ist nicht ausgegeben.");
        var v = vorgaenge.Neu(verloren ? "Schlüssel verloren gemeldet" : "Schlüssel zurück");
        vorgaenge.Bezug(v, "Person", a.PersonId);
        if (verloren)
        {
            a.Verloren = true; // Schließplan prüfen (Zylinder tauschen?) ⚑
        }
        else
        {
            a.RueckgabeUm = ausfuehrung.Jetzt;
        }

        await aufgaben.AutomatischSchliessenAsync(v, "SchluesselRueckgabe", a.PersonId, abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Schluesselzeile>> SchluesselAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Gebaeude, Schulbereich, abbruch);
        var liste = await db.Q<Schluessel>().Where(s => s.SchuleId == ausfuehrung.Schule).OrderBy(s => s.Nummer).ToListAsync(abbruch);
        var ids = liste.Select(s => s.Id).ToList();
        var ausgaben = (await db.Q<Schluesselausgabe>().Where(a => ids.Contains(a.SchluesselId)).OrderBy(a => a.Ausgabe).ToListAsync(abbruch)).GroupBy(a => a.SchluesselId)
            .ToDictionary(g => g.Key, g => g.Last());
        var namen = await verzeichnis.KurzAsync(ausgaben.Values.Select(a => a.PersonId), ausfuehrung.Heute, abbruch);
        return liste.Select(s =>
        {
            var a = ausgaben.GetValueOrDefault(s.Id);
            var offen = a is { RueckgabeUm: null, Verloren: false };
            return new Schluesselzeile(s.Id, s.Nummer, s.Schliessbereich, offen ? namen[a!.PersonId].Anzeigename : null, offen ? a!.Ausgabe : null, a?.Verloren == true);
        }).ToList();
    }
}

/// <summary>Abgang einer beschäftigten Person → ausgegebene Schlüssel zurückfordern (Abgangscheckliste, FA-1104).</summary>
public sealed class SchluesselEmpfaenger(Datenbank db, Vorgaenge vorgaenge, AufgabenDienst aufgaben, Personenverzeichnis verzeichnis, Ausfuehrung ausfuehrung) : IEreignisempfaenger
{
    public string Name => "Schlüssel beim Abgang";

    public bool Interessiert(string art) => art == Ereignisarten.ZugehoerigkeitBeendet;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        var person = ereignis.GegenstandId;
        var offen = await (from a in db.Q<Schluesselausgabe>().Where(a => a.PersonId == person && a.RueckgabeUm == null && !a.Verloren)
                           join s in db.Q<Schluessel>() on a.SchluesselId equals s.Id
                           select s).ToListAsync(abbruch);
        foreach (var schule in offen.Select(s => s.SchuleId).Distinct())
        {
            ausfuehrung.SchuleId = schule;
            var name = await verzeichnis.NameAsync(person, ereignis.Datum ?? ausfuehrung.Heute, abbruch);
            var v = vorgaenge.Neu("Schlüssel zurückfordern", Umkehrbarkeit.NurKorrigierbar, schuleId: schule);
            await aufgaben.AnlegenAsync(v, "SchluesselRueckgabe", $"Schluessel:{person:N}", "Person", person, Rolle.Haustechnik, null,
                $"Schlüssel {string.Join(", ", offen.Where(s => s.SchuleId == schule).Select(s => s.Nummer))} von {name} zurücknehmen (Abgang)", ausfuehrung.Jetzt.AddDays(3),
                "schluessel", abbruch: abbruch);
        }

        await db.SaveChangesAsync(abbruch);
    }
}
