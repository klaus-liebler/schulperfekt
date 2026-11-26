using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personal;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Personal;

public sealed record Deputatszeile(Guid PersonId, string Name, string Kuerzel, decimal Deputat, decimal Anrechnungen, decimal Soll, decimal Ist, IReadOnlyList<string> Gruende)
{
    public decimal Differenz => Ist - Soll;
}

public sealed record Mehrarbeitszeile(Guid PersonId, string Name, int Vertretungen, int Minderstunden, int Saldo, bool Meldepflichtig);

public sealed record Nachweiszeile(Guid PersonId, string Name, Nachweisart Art, DateOnly? Zuletzt, DateOnly? GueltigBis, bool Faellig);

public sealed record Fortbildungszeile(Guid Id, string Name, string Titel, DateOnly Von, DateOnly Bis, bool? Genehmigt, string? Grund);

/// <summary>
/// Personal (Modul 13, Phase 3): Deputat mit Anrechnungen gegen die Unterrichtsverteilung (FA-1301), Mehrarbeits- und Vertretungskonto je Monat aus
/// dem Tagesplan (FA-1302), Fortbildungsanträge mit Genehmigung und Abwesenheit für die Vertretung (FA-1303), Nachweise und Belehrungen mit Fristen
/// (FA-1304). Keine Personalakte (FA-1305): nur Datum und Art eines Nachweises, nie Inhalte.
/// </summary>
public sealed class PersonalDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    StundenplanDienst plan, VertretungDienst vertretung, AufgabenDienst aufgaben)
{
    /// <summary>Gültigkeit je Nachweisart in Monaten ⚑ prüfen (IfSG § 35 alle zwei Jahre, Führungszeugnis fünf Jahre, Erste Hilfe zwei Jahre, Datenschutz jährlich).</summary>
    public static readonly IReadOnlyDictionary<Nachweisart, int> Gueltigkeit = new Dictionary<Nachweisart, int>
    {
        [Nachweisart.Infektionsschutz] = 24, [Nachweisart.Fuehrungszeugnis] = 60, [Nachweisart.ErsteHilfe] = 24, [Nachweisart.Datenschutz] = 12,
    };

    /// <summary>Für alle Beschäftigten verpflichtend; Erste Hilfe nur für eingetragene Ersthelfer (wer schon einen Nachweis hat).</summary>
    public static readonly Nachweisart[] Pflicht = [Nachweisart.Infektionsschutz, Nachweisart.Fuehrungszeugnis, Nachweisart.Datenschutz];

    /// <summary>Mehrarbeit wird gemeldet, wenn der Monatssaldo diese Stundenzahl übersteigt ⚑ Landesrecht prüfen (NRW: mehr als drei Stunden).</summary>
    public const int Meldegrenze = 3;

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    private async Task<Schuljahr> SchuljahrAsync(DateOnly tag, CancellationToken abbruch) =>
        await plan.SchuljahrAsync(ausfuehrung.Schule, tag, abbruch) ?? throw new FachlicherFehler("KEIN_SCHULJAHR", "Kein Schuljahr angelegt.");

    public async Task AnrechnungAsync(Guid person, string grund, decimal stunden, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Personal, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(grund) || stunden is < 0 or > 28)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Grund und Stunden (0 bis 28) angeben; 0 beendet die Anrechnung.");
        }

        var sj = await SchuljahrAsync(ausfuehrung.Heute, abbruch);
        var v = vorgaenge.Neu("Anrechnung gesetzt", Umkehrbarkeit.Umkehrbar, grund);
        vorgaenge.Bezug(v, "Person", person);
        var alt = await db.Q<Anrechnung>().Where(a => a.PersonId == person && a.SchuljahrId == sj.Id && a.Grund == grund.Trim()).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alt, stunden == 0 ? null : new Anrechnung { PersonId = person, SchuleId = ausfuehrung.Schule, SchuljahrId = sj.Id, Grund = grund.Trim(), Stunden = stunden },
            sj.Beginn, sj.Ende.AddDays(1), v, alt.Count == 0 ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Soll (Deputat − Anrechnungen) gegen Ist (Wochenstunden laut Unterrichtsverteilung) je Lehrkraft (FA-1301, FK-04 R6).</summary>
    public async Task<IReadOnlyList<Deputatszeile>> DeputateAsync(DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Personal, Schulbereich, abbruch);
        var sj = await SchuljahrAsync(tag, abbruch);
        var lehrkraefte = await db.Gueltig<Beschaeftigung>(tag).Where(b => b.SchuleId == ausfuehrung.Schule && b.Art == Beschaeftigungsart.Lehrkraft).ToListAsync(abbruch);
        var ids = lehrkraefte.Select(l => l.PersonId).ToList();
        var anrechnungen = await db.Gueltig<Anrechnung>(tag).Where(a => a.SchuljahrId == sj.Id && ids.Contains(a.PersonId)).ToListAsync(abbruch);
        var ist = await (from ul in db.Gueltig<UnterrichtLehrkraft>(tag).Where(u => ids.Contains(u.PersonId))
                         join u in db.Q<Unterricht>().Where(u => u.SchuljahrId == sj.Id) on ul.UnterrichtId equals u.Id
                         join um in db.Gueltig<Unterrichtsumfang>(tag) on u.Id equals um.UnterrichtId
                         select new { ul.PersonId, um.Wochenstunden }).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(ids, tag, abbruch);
        return lehrkraefte.Select(l =>
        {
            var a = anrechnungen.Where(x => x.PersonId == l.PersonId).ToList();
            var summe = a.Sum(x => x.Stunden);
            return new Deputatszeile(l.PersonId, namen[l.PersonId].Anzeigename, l.Kuerzel, l.Wochenstunden, summe, l.Wochenstunden - summe,
                ist.Where(x => x.PersonId == l.PersonId).Sum(x => x.Wochenstunden), a.Select(x => $"{x.Grund} ({x.Stunden:0.#})").ToList());
        }).OrderBy(z => z.Name, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>
    /// Mehrarbeitskonto eines Monats (FA-1302): gehaltene Vertretungen minus eigene Stunden, die ohne eigene Abwesenheit entfallen sind
    /// (Minderstunden, z. B. Klasse auf Fahrt ⚑ Verrechnung prüfen). Aus dem Tagesplan berechnet, nichts gespeichert.
    /// </summary>
    public async Task<IReadOnlyList<Mehrarbeitszeile>> MehrarbeitAsync(int jahr, int monat, Guid? nurPerson = null, CancellationToken abbruch = default)
    {
        if (nurPerson != ausfuehrung.PersonId || nurPerson is null)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Personal, Schulbereich, abbruch);
        }

        var vertretungen = new Dictionary<Guid, int>();
        var minder = new Dictionary<Guid, int>();
        var von = new DateOnly(jahr, monat, 1);
        for (var tag = von; tag.Month == monat; tag = tag.AddDays(1))
        {
            if (!(await plan.KalendertagAsync(ausfuehrung.Schule, tag, null, abbruch)).Unterricht)
            {
                continue;
            }

            var abwesend = (await vertretung.AbwesenheitenAsync(tag, abbruch)).Select(a => a.PersonId).ToHashSet();
            foreach (var s in await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch))
            {
                if (s.VertretungPersonId is { } v && s.Massnahme == Domain.Vertretung.Massnahmenart.Vertretung)
                {
                    vertretungen[v] = vertretungen.GetValueOrDefault(v) + 1;
                }

                if (s.Massnahme == Domain.Vertretung.Massnahmenart.Entfall)
                {
                    foreach (var l in s.Lehrkraefte.Where(l => !abwesend.Contains(l)))
                    {
                        minder[l] = minder.GetValueOrDefault(l) + 1;
                    }
                }
            }
        }

        var personen = vertretungen.Keys.Union(minder.Keys).Where(p => nurPerson is null || p == nurPerson).ToList();
        var namen = await verzeichnis.KurzAsync(personen, von, abbruch);
        return personen.Select(p =>
        {
            var saldo = vertretungen.GetValueOrDefault(p) - minder.GetValueOrDefault(p);
            return new Mehrarbeitszeile(p, namen[p].Anzeigename, vertretungen.GetValueOrDefault(p), minder.GetValueOrDefault(p), saldo, saldo > Meldegrenze);
        }).OrderByDescending(z => z.Saldo).ThenBy(z => z.Name, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Monatsmeldung Mehrarbeit als CSV ⚑ Landesformat prüfen; Export protokolliert über die Rechteprüfung.</summary>
    public async Task<string> MehrarbeitsmeldungAsync(int jahr, int monat, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Exportieren, Datenkategorie.Personal, Schulbereich, abbruch);
        var sb = new StringBuilder("Monat;Kürzel;Name;Vertretungsstunden;Minderstunden;Saldo;meldepflichtig\n");
        var kuerzel = await verzeichnis.KuerzelAsync(ausfuehrung.Schule, new DateOnly(jahr, monat, 1), abbruch);
        foreach (var z in await MehrarbeitAsync(jahr, monat, null, abbruch))
        {
            sb.AppendLine(string.Join(';', $"{monat:D2}/{jahr}", kuerzel.GetValueOrDefault(z.PersonId, ""), z.Name, z.Vertretungen, z.Minderstunden, z.Saldo,
                z.Meldepflichtig ? "ja" : "nein"));
        }

        return sb.ToString();
    }

    // ---------- Fortbildung ----------

    public async Task<Guid> FortbildungBeantragenAsync(string titel, string anbieter, DateOnly von, DateOnly bis, decimal? kosten, CancellationToken abbruch = default)
    {
        if (string.IsNullOrWhiteSpace(titel) || bis < von || von < ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Titel und Zeitraum ab heute angeben.");
        }

        var v = vorgaenge.Neu("Fortbildung beantragt");
        var a = new Fortbildungsantrag { SchuleId = ausfuehrung.Schule, PersonId = ausfuehrung.Person, Titel = titel.Trim(), Anbieter = anbieter.Trim(), Von = von, Bis = bis, Kosten = kosten,
            VorgangId = v.Id };
        db.Add(a);
        vorgaenge.Bezug(v, "Fortbildungsantrag", a.Id);
        var name = await verzeichnis.NameAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch);
        await aufgaben.AnlegenAsync(v, "Fortbildungsantrag", $"Fortbildung:{a.Id:N}", "Fortbildungsantrag", a.Id, Rolle.Schulleitung, null,
            $"Fortbildung „{a.Titel}“ von {name} am {von:dd.MM.} entscheiden", ausfuehrung.Jetzt.AddDays(3), "personal", abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return a.Id;
    }

    /// <summary>Genehmigung meldet die Abwesenheit „Fortbildung“ an die Vertretungsplanung (Vertretung vorplanen, FA-1303).</summary>
    public async Task<NaechsteSchritte> FortbildungEntscheidenAsync(Guid antragId, bool genehmigt, string? grund, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Personal, Schulbereich, abbruch);
        var a = await db.Q<Fortbildungsantrag>().SingleOrDefaultAsync(x => x.Id == antragId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Antrag gibt es nicht.");
        if (await db.Q<Fortbildungsentscheidung>().AnyAsync(e => e.AntragId == antragId, abbruch))
        {
            return NaechsteSchritte.Mit("Bereits entschieden.");
        }

        if (!genehmigt && string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("GRUND_FEHLT", "Eine Ablehnung braucht einen Grund.");
        }

        var v = vorgaenge.Neu(genehmigt ? "Fortbildung genehmigt" : "Fortbildung abgelehnt", Umkehrbarkeit.NurKorrigierbar, grund);
        vorgaenge.Bezug(v, "Fortbildungsantrag", a.Id);
        db.Add(new Fortbildungsentscheidung { AntragId = a.Id, Genehmigt = genehmigt, Grund = grund?.Trim(), Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        await aufgaben.AutomatischSchliessenAsync(v, "Fortbildungsantrag", a.Id, abbruch);
        await db.SaveChangesAsync(abbruch);
        if (genehmigt)
        {
            await vertretung.MeldenAsync(a.PersonId, Domain.Vertretung.Abwesenheitsart.Fortbildung, a.Von, a.Bis, null, a.Titel, abbruch);
            await db.SaveChangesAsync(abbruch);
            return NaechsteSchritte.Mit("Genehmigt; die Abwesenheit steht in der Vertretungsplanung.", new Folgeschritt("Vertretung vorplanen", "vertretung", true));
        }

        return NaechsteSchritte.Mit("Abgelehnt; die Lehrkraft sieht den Grund.");
    }

    public async Task<IReadOnlyList<Fortbildungszeile>> FortbildungenAsync(bool nurEigene, CancellationToken abbruch = default)
    {
        if (!nurEigene)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Personal, Schulbereich, abbruch);
        }

        var antraege = await db.Q<Fortbildungsantrag>().Where(a => a.SchuleId == ausfuehrung.Schule && (!nurEigene || a.PersonId == ausfuehrung.PersonId))
            .OrderByDescending(a => a.Von).Take(200).ToListAsync(abbruch);
        var ids = antraege.Select(a => a.Id).ToList();
        var entscheidungen = await db.Q<Fortbildungsentscheidung>().Where(e => ids.Contains(e.AntragId)).ToDictionaryAsync(e => e.AntragId, abbruch);
        var namen = await verzeichnis.KurzAsync(antraege.Select(a => a.PersonId), ausfuehrung.Heute, abbruch);
        return antraege.Select(a => new Fortbildungszeile(a.Id, namen[a.PersonId].Anzeigename, a.Titel, a.Von, a.Bis, entscheidungen.GetValueOrDefault(a.Id)?.Genehmigt,
            entscheidungen.GetValueOrDefault(a.Id)?.Grund)).ToList();
    }

    // ---------- Nachweise und Belehrungen ----------

    public async Task NachweisAsync(Guid person, Nachweisart art, DateOnly datum, string? bemerkung, CancellationToken abbruch = default)
    {
        if (person != ausfuehrung.PersonId)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Personal, Schulbereich, abbruch);
        }

        if (datum > ausfuehrung.Heute)
        {
            throw new FachlicherFehler("DATUM_ZUKUNFT", "Das Datum des Nachweises liegt in der Zukunft.");
        }

        var v = vorgaenge.Neu($"Nachweis: {art.Anzeigetext()}");
        vorgaenge.Bezug(v, "Person", person);
        db.Add(new Personalnachweis
        {
            SchuleId = ausfuehrung.Schule, PersonId = person, Art = art, Datum = datum, GueltigBis = Gueltigkeit.TryGetValue(art, out var m) ? datum.AddMonths(m) : null,
            Bemerkung = string.IsNullOrWhiteSpace(bemerkung) ? null : bemerkung.Trim(), VorgangId = v.Id,
        });
        await aufgaben.AutomatischSchliessenAsync(v, $"Nachweis{art}", person, abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Stand der Pflichtnachweise je beschäftigter Person; fällig = fehlt oder läuft in 60 Tagen ab.</summary>
    public async Task<IReadOnlyList<Nachweiszeile>> NachweiseAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Personal, Schulbereich, abbruch);
        return await NachweiseOhneRechteAsync(abbruch);
    }

    private async Task<IReadOnlyList<Nachweiszeile>> NachweiseOhneRechteAsync(CancellationToken abbruch)
    {
        var heute = ausfuehrung.Heute;
        var personen = await db.Gueltig<Beschaeftigung>(heute).Where(b => b.SchuleId == ausfuehrung.Schule).Select(b => b.PersonId).ToListAsync(abbruch);
        var nachweise = (await db.Q<Personalnachweis>().Where(n => n.SchuleId == ausfuehrung.Schule && personen.Contains(n.PersonId)).ToListAsync(abbruch))
            .GroupBy(n => (n.PersonId, n.Art)).ToDictionary(g => g.Key, g => g.OrderBy(n => n.Datum).Last());
        var namen = await verzeichnis.KurzAsync(personen, heute, abbruch);
        var zeilen = new List<Nachweiszeile>();
        foreach (var p in personen)
        {
            foreach (var art in Pflicht.Concat(nachweise.ContainsKey((p, Nachweisart.ErsteHilfe)) ? [Nachweisart.ErsteHilfe] : []))
            {
                var n = nachweise.GetValueOrDefault((p, art));
                zeilen.Add(new Nachweiszeile(p, namen[p].Anzeigename, art, n?.Datum, n?.GueltigBis, n?.GueltigBis is not { } g || g <= heute.AddDays(60)));
            }
        }

        return zeilen.OrderByDescending(z => z.Faellig).ThenBy(z => z.Name, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Zeitplaner (FA-1304): fehlende bzw. ablaufende Nachweise → Aufgabe an die Person selbst (einmal je Nachweis und Jahr).</summary>
    public async Task<int> NachweiseErinnernAsync(Guid schule, CancellationToken abbruch = default)
    {
        var anzahl = 0;
        foreach (var z in (await NachweiseOhneRechteAsync(abbruch)).Where(z => z.Faellig))
        {
            var v = vorgaenge.Neu("Nachweis fällig", Umkehrbarkeit.NurKorrigierbar, schuleId: schule);
            var text = z.GueltigBis is { } g ? $"{z.Art.Anzeigetext()} läuft am {g:dd.MM.yyyy} ab" : $"{z.Art.Anzeigetext()} fehlt";
            if (await aufgaben.AnlegenAsync(v, $"Nachweis{z.Art}", $"Nachweis:{z.PersonId:N}:{z.Art}:{z.GueltigBis?.Year ?? ausfuehrung.Heute.Year}", "Person", z.PersonId,
                    Rolle.Schulleitung, null, $"{text} – bitte vorlegen bzw. teilnehmen", ausfuehrung.Jetzt.AddDays(30), "personal", korbPersonId: z.PersonId,
                    abbruch: abbruch) is not null)
            {
                anzahl++;
            }
        }

        return anzahl;
    }
}
