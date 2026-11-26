using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Ganztag;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Vertretung;

namespace SchulPerfekt.Application.Notfall;

/// <summary>Person im Lagebild; <see cref="Hinweis"/> erklärt, warum sie vielleicht nicht da ist („krank gemeldet“, „in Stunde 1 fehlend erfasst“).</summary>
public sealed record Lageperson(Guid Id, string Name, string? Hinweis);

/// <summary>Eine Gruppe des Lagebilds: Lerngruppe der laufenden Stunde oder Sondergruppe, mit Erwartung und letzter Rückmeldung.</summary>
public sealed record Lagegruppe(Guid? LerngruppeId, Lagesondergruppe? Sondergruppe, string Bezeichnung, string Raum, string Verantwortlich,
    IReadOnlyList<Lageperson> Erwartet, IReadOnlyList<Lageperson> VielleichtDa, Lagerueckmeldung? Letzte, IReadOnlyList<Lageperson> Vermisste)
{
    public string Schluessel => LerngruppeId is { } g ? g.ToString("N") : Sondergruppe!.Value.ToString();

    /// <summary>Abweichung zwischen gemeldeter Anzahl und Erwartung (NFA-21: wird angezeigt, nicht abgelehnt).</summary>
    public int? Differenz => Letzte is null ? null : Letzte.AnzahlPersonen - Erwartet.Count;
}

public sealed record Lagebild(Notfalllage Lage, IReadOnlyList<Lagegruppe> Gruppen, string Anweisung)
{
    public int Erwartet => Gruppen.Sum(g => g.Erwartet.Count);

    public int Gemeldet => Gruppen.Sum(g => g.Letzte?.AnzahlPersonen ?? 0);

    public int OhneRueckmeldung => Gruppen.Count(g => g.Letzte is null && (g.Erwartet.Count > 0 || g.VielleichtDa.Count > 0));

    public IReadOnlyList<Lageperson> Vermisste => Gruppen.SelectMany(g => g.Vermisste).ToList();

    public int Verletzte => Gruppen.Sum(g => g.Letzte?.Verletzte ?? 0);

    public bool HilfeNoetig => Gruppen.Any(g => g.Letzte?.Status == Lagestatus.HilfeNoetig);

    public bool Vollzaehlig => OhneRueckmeldung == 0 && Vermisste.Count == 0 && !HilfeNoetig;
}

/// <summary>
/// Notfall-Lagebild (UC-1202 bis UC-1205, UC-1212, FA-1203 bis FA-1206, FA-1213): Lage auslösen (von Hand oder über die Alarmschnittstelle),
/// Gruppen aus dem Plan der Uhrzeit mit tagesaktueller Anwesenheit, Rückmeldungen am Sammelplatz bzw. aus dem Raum, Ende mit Bericht.
/// Nach NFA-21 geht niemand verloren: Kinder mit Krankmeldung oder Fehlvermerk stehen als „vielleicht da“ in ihrer Gruppe, Kinder ohne laufende
/// Stunde und der Ganztag bilden eigene Gruppen. SchulPerfekt ersetzt keine Alarmanlage (FA-1206).
/// </summary>
public sealed class NotfallDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    KlassenbuchDienst klassenbuch, Personenverzeichnis verzeichnis, Dokumentdienst dokumente)
{
    public const string Ausgeloest = "Notfall.Ausgeloest";

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public static string Anweisung(Lageart art) => art switch
    {
        Lageart.Raeumung => "Gebäude sofort über den Fluchtweg verlassen, Lerngruppe mitnehmen, am Sammelplatz Vollzähligkeit melden. Nicht in das Gebäude zurück.",
        _ => "Tür schließen und verriegeln, vom Fenster und von der Tür weg, Licht aus, still sein. Raum nicht verlassen, bis die Polizei kommt. Raumstatus melden.",
    };

    /// <summary>Aktive Lage der Schule (höchstens eine).</summary>
    public async Task<Notfalllage?> AktiveAsync(CancellationToken abbruch = default) =>
        await db.Q<Notfalllage>().Where(l => l.SchuleId == ausfuehrung.Schule && l.BeendetUm == null).OrderByDescending(l => l.Beginn).FirstOrDefaultAsync(abbruch);

    /// <summary>Lage auslösen. Ist schon eine aktiv, wird sie übernommen (zwei Personen lösen gleichzeitig aus → eine Lage).</summary>
    public async Task<Notfalllage> AusloesenAsync(Lageart art, bool uebung, string? quelle = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Notfall, Schulbereich, abbruch);
        if (await AktiveAsync(abbruch) is { } aktiv)
        {
            return aktiv;
        }

        var v = vorgaenge.Neu(uebung ? $"Übung ausgelöst: {art.Anzeigetext()}" : $"Notfall ausgelöst: {art.Anzeigetext()}", Umkehrbarkeit.NurKorrigierbar, quelle);
        var lage = new Notfalllage
        {
            SchuleId = ausfuehrung.Schule, Art = art, Uebung = uebung, Beginn = ausfuehrung.Jetzt, Quelle = quelle ?? "von Hand", VorgangId = v.Id,
        };
        db.Add(lage);
        vorgaenge.Bezug(v, "Notfalllage", lage.Id);
        vorgaenge.Ereignis(v, Ausgeloest, "Notfalllage", lage.Id, ausfuehrung.Heute);
        await db.SaveChangesAsync(abbruch);
        return lage;
    }

    public async Task<Lagebild> LagebildAsync(Guid lageId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Notfall, Schulbereich, abbruch);
        var lage = await db.Q<Notfalllage>().SingleOrDefaultAsync(l => l.Id == lageId && l.SchuleId == ausfuehrung.Schule, abbruch)
                   ?? throw new FachlicherFehler("LAGE_UNBEKANNT", "Diese Lage gibt es nicht.");
        var lokal = Schulzeit.Lokal(lage.Beginn);
        var tag = DateOnly.FromDateTime(lokal);
        var uhrzeit = TimeOnly.FromDateTime(lokal);
        var stunden = (await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch))
            .Where(s => !s.Entfaellt && s.Beginn.AddMinutes(-5) <= uhrzeit && uhrzeit < s.Ende).ToList();

        // alle Kinder der Schule am Tag; wer in keiner laufenden Stunde ist, kommt in den Ganztag bzw. „ohne laufende Stunde“
        var schueler = await db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == ausfuehrung.Schule && z.Art == Zugehoerigkeitsart.Schueler)
            .Select(z => z.PersonId).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(schueler, tag, abbruch);
        var gruppenKinder = new Dictionary<Guid, List<Guid>>();
        foreach (var s in stunden)
        {
            foreach (var g in s.Lerngruppen.Where(g => !gruppenKinder.ContainsKey(g)))
            {
                gruppenKinder[g] = (await plan.MitgliederAsync(g, tag, abbruch)).Where(namen.ContainsKey).ToList();
            }
        }

        var zugeordnet = gruppenKinder.Values.SelectMany(x => x).ToHashSet();
        var ganztag = await GanztagJetztAsync(schueler, tag, lage.Beginn, abbruch);
        var ohne = schueler.Where(k => !zugeordnet.Contains(k) && !ganztag.Contains(k)).ToList();

        // Erklärungen (Krankmeldung, Beurlaubung …) und Fehlvermerke des Tages bis zur Lage
        var erklaerungen = await klassenbuch.ErklaerungenAsync(schueler, tag, stunden.Select(s => s.Stunde).DefaultIfEmpty(1).Max(), abbruch);
        var fehlend = await FehlvermerkeAsync(schueler, tag, lage.Beginn, abbruch);
        string? Hinweis(Guid k) => fehlend.TryGetValue(k, out var f) ? f : erklaerungen.GetValueOrDefault(k)?.Select(e => e.Text).FirstOrDefault();

        var rueckmeldungen = await db.Q<Lagerueckmeldung>().Where(r => r.NotfalllageId == lageId).OrderBy(r => r.Zeitpunkt).ToListAsync(abbruch);
        var vermisste = await db.Q<Lagevermisste>().Where(v => rueckmeldungen.Select(r => r.Id).Contains(v.LagerueckmeldungId)).ToListAsync(abbruch);
        var weitereNamen = await verzeichnis.KurzAsync(vermisste.Select(v => v.PersonId).Where(p => !namen.ContainsKey(p)), tag, abbruch);
        string Name(Guid p) => namen.TryGetValue(p, out var n) ? n.Anzeigename : weitereNamen.TryGetValue(p, out var w) ? w.Anzeigename : "unbekannt";

        Lagegruppe Gruppe(Guid? lg, Lagesondergruppe? sonder, string bez, string raum, string verantwortlich, IEnumerable<Guid> kinder)
        {
            var liste = kinder.Distinct().Select(k => new Lageperson(k, Name(k), Hinweis(k))).OrderBy(p => p.Name, StringComparer.CurrentCulture).ToList();
            var letzte = rueckmeldungen.LastOrDefault(r => r.LerngruppeId == lg && r.Sondergruppe == sonder);
            var fehlt = letzte is null ? [] : vermisste.Where(v => v.LagerueckmeldungId == letzte.Id).Select(v => new Lageperson(v.PersonId, Name(v.PersonId), bez)).ToList();
            return new Lagegruppe(lg, sonder, bez, raum, verantwortlich, liste.Where(p => p.Hinweis is null).ToList(), liste.Where(p => p.Hinweis is not null).ToList(), letzte, fehlt);
        }

        var kuerzel = await verzeichnis.KuerzelAsync(ausfuehrung.Schule, tag, abbruch);
        var gruppen = new List<Lagegruppe>();
        foreach (var s in stunden.OrderBy(s => s.Lerngruppentext, StringComparer.CurrentCulture))
        {
            var verantwortlich = string.Join(", ", s.HaltendePersonen.Select(p => kuerzel.GetValueOrDefault(p, "?")));
            foreach (var g in s.Lerngruppen.Where(g => gruppen.All(x => x.LerngruppeId != g)))
            {
                gruppen.Add(Gruppe(g, null, s.Lerngruppen.Count == 1 ? s.Lerngruppentext : $"{s.Lerngruppentext} ({s.Fach})", s.Raum,
                    verantwortlich, gruppenKinder[g]));
            }
        }

        gruppen.Add(Gruppe(null, Lagesondergruppe.Ganztag, "Ganztag", "Ganztagsräume", "Ganztag", ganztag));
        gruppen.Add(Gruppe(null, Lagesondergruppe.OhneStunde, "ohne laufende Stunde (Pause, Freistunde, früher Schluss)", "–", "Aufsicht bzw. Klassenleitung", ohne));

        var beschaeftigte = await BeschaeftigteAsync(tag, abbruch);
        var bNamen = await verzeichnis.KurzAsync(beschaeftigte, tag, abbruch);
        var letzteB = rueckmeldungen.LastOrDefault(r => r.Sondergruppe == Lagesondergruppe.Beschaeftigte);
        gruppen.Add(new Lagegruppe(null, Lagesondergruppe.Beschaeftigte, "Beschäftigte", "–", "Schulleitung",
            beschaeftigte.Select(p => new Lageperson(p, bNamen[p].Anzeigename, null)).OrderBy(p => p.Name, StringComparer.CurrentCulture).ToList(), [], letzteB,
            letzteB is null ? [] : vermisste.Where(v => v.LagerueckmeldungId == letzteB.Id).Select(v => new Lageperson(v.PersonId, Name(v.PersonId), "Beschäftigte")).ToList()));
        return new Lagebild(lage, gruppen, Anweisung(lage.Art));
    }

    /// <summary>Kinder, die im Ganztag angekommen und noch nicht gegangen sind.</summary>
    private async Task<HashSet<Guid>> GanztagJetztAsync(IReadOnlyCollection<Guid> schueler, DateOnly tag, DateTimeOffset bis, CancellationToken abbruch)
    {
        var ereignisse = await db.Q<Ganztagsanwesenheit>().Where(a => a.Tag == tag && a.Zeitpunkt <= bis && schueler.Contains(a.PersonId))
            .OrderBy(a => a.Zeitpunkt).ToListAsync(abbruch);
        return ereignisse.GroupBy(e => e.PersonId).Where(g => g.Last().Art == Ganztagsereignisart.Ankunft).Select(g => g.Key).ToHashSet();
    }

    /// <summary>Wer heute bis zur Lage zuletzt als fehlend bzw. vorzeitig gegangen erfasst wurde.</summary>
    private async Task<Dictionary<Guid, string>> FehlvermerkeAsync(IReadOnlyCollection<Guid> schueler, DateOnly tag, DateTimeOffset bis, CancellationToken abbruch)
    {
        var zeilen = await (from e in db.Q<Anwesenheitserfassung>().Where(e => e.Geraetezeit <= bis)
                            join i in db.Q<Domain.Stundenplan.Stundeninstanz>().Where(i => i.Datum == tag) on e.StundeninstanzId equals i.Id
                            join b in db.Q<Beobachtung>() on e.Id equals b.ErfassungId
                            where schueler.Contains(b.PersonId)
                            select new { b.PersonId, b.Art, e.Geraetezeit, i.Stunde }).ToListAsync(abbruch);
        return zeilen.GroupBy(z => z.PersonId).Select(g => g.OrderBy(z => z.Geraetezeit).Last())
            .Where(z => z.Art is Beobachtungsart.Abwesend or Beobachtungsart.VorzeitigGegangen)
            .ToDictionary(z => z.PersonId, z => $"in der {z.Stunde}. Stunde {(z.Art == Beobachtungsart.Abwesend ? "fehlend" : "vorzeitig gegangen")} erfasst");
    }

    private async Task<List<Guid>> BeschaeftigteAsync(DateOnly tag, CancellationToken abbruch)
    {
        var alle = await db.Gueltig<Zugehoerigkeit>(tag).Where(z => z.SchuleId == ausfuehrung.Schule && z.Art == Zugehoerigkeitsart.Beschaeftigt)
            .Select(z => z.PersonId).ToListAsync(abbruch);
        var abwesend = await (from a in db.Q<Abwesenheit>().Where(a => a.SchuleId == ausfuehrung.Schule && a.PersonId != null && alle.Contains(a.PersonId!.Value))
                              join z in db.Gueltig<Abwesenheitszeitraum>(tag) on a.Id equals z.AbwesenheitId
                              select a.PersonId!.Value).ToListAsync(abbruch);
        return alle.Except(abwesend).ToList();
    }

    /// <summary>Rückmeldung einer Gruppe (UC-1203, FA-1205). Abweichungen zur Erwartung werden angezeigt, nicht abgelehnt (NFA-21).</summary>
    public async Task<Lagerueckmeldung> MeldenAsync(Guid lageId, Guid? lerngruppeId, Lagesondergruppe? sondergruppe, Lagestatus status, int anzahl, int verletzte,
        IReadOnlyCollection<Guid> vermisste, string? bemerkung, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Notfall, Schulbereich, abbruch);
        var lage = await db.Q<Notfalllage>().SingleOrDefaultAsync(l => l.Id == lageId && l.SchuleId == ausfuehrung.Schule, abbruch)
                   ?? throw new FachlicherFehler("LAGE_UNBEKANNT", "Diese Lage gibt es nicht.");
        if (lage.BeendetUm is not null)
        {
            throw new FachlicherFehler("LAGE_BEENDET", $"Die Lage wurde um {Schulzeit.Lokal(lage.BeendetUm.Value):HH:mm} Uhr beendet; Rückmeldungen sind nicht mehr nötig.");
        }

        if ((lerngruppeId is null) == (sondergruppe is null))
        {
            throw new FachlicherFehler("GRUPPE_FEHLT", "Bitte genau eine Gruppe wählen: Lerngruppe oder Sondergruppe.");
        }

        if (anzahl < 0 || verletzte < 0)
        {
            throw new FachlicherFehler("ANZAHL_UNGUELTIG", "Anzahlen können nicht negativ sein.");
        }

        if (status == Lagestatus.Vollzaehlig && vermisste.Count > 0)
        {
            status = Lagestatus.Fehlend; // wer jemanden als fehlend nennt, meldet nicht „vollzählig“
        }

        var v = vorgaenge.Neu($"Rückmeldung: {status.Anzeigetext()}", Umkehrbarkeit.NurKorrigierbar, bemerkung);
        var r = new Lagerueckmeldung
        {
            NotfalllageId = lageId, LerngruppeId = lerngruppeId, Sondergruppe = sondergruppe, Status = status, AnzahlPersonen = anzahl, Verletzte = verletzte,
            Bemerkung = string.IsNullOrWhiteSpace(bemerkung) ? null : bemerkung.Trim(), Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id,
        };
        db.Add(r);
        foreach (var p in vermisste.Distinct())
        {
            db.Add(new Lagevermisste { LagerueckmeldungId = r.Id, PersonId = p });
        }

        vorgaenge.Bezug(v, "Notfalllage", lageId);
        await db.SaveChangesAsync(abbruch);
        return r;
    }

    /// <summary>Entwarnung bzw. Ende der Übung: Lage schließen, Bericht mit Zahlen (ohne Namen) als versiegeltes Dokument (UC-1212).</summary>
    public async Task<NaechsteSchritte> BeendenAsync(Guid lageId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Notfall, Schulbereich, abbruch);
        var bild = await LagebildAsync(lageId, abbruch);
        var lage = await db.Q<Notfalllage>().SingleAsync(l => l.Id == lageId, abbruch);
        if (lage.BeendetUm is not null)
        {
            var code = await db.Q<Dokument>().Where(x => x.Id == lage.BerichtId).Select(x => x.Pruefcode).FirstOrDefaultAsync(abbruch);
            return NaechsteSchritte.Mit("Die Lage ist bereits beendet.", new Folgeschritt("Bericht ansehen", $"pruefen/{code}", true));
        }

        lage.BeendetUm = ausfuehrung.Jetzt;
        var v = vorgaenge.Neu(lage.Uebung ? "Übung beendet" : "Entwarnung", Umkehrbarkeit.NurKorrigierbar);
        vorgaenge.Bezug(v, "Notfalllage", lage.Id);
        var rueck = await db.Q<Lagerueckmeldung>().Where(r => r.NotfalllageId == lageId).OrderBy(r => r.Zeitpunkt).ToListAsync(abbruch);
        var gruppenMitPersonen = bild.Gruppen.Where(g => g.Erwartet.Count > 0 || g.VielleichtDa.Count > 0).ToList();
        DateTimeOffset? alleGemeldet = null;
        var gemeldet = new HashSet<(Guid?, Lagesondergruppe?)>();
        foreach (var r in rueck)
        {
            gemeldet.Add((r.LerngruppeId, r.Sondergruppe));
            if (alleGemeldet is null && gruppenMitPersonen.All(g => gemeldet.Contains((g.LerngruppeId, g.Sondergruppe))))
            {
                alleGemeldet = r.Zeitpunkt;
            }
        }

        var dauer = lage.BeendetUm.Value - lage.Beginn;
        var text = $"""
            {(lage.Uebung ? "Übung" : "Einsatz")}: {lage.Art.Anzeigetext()}, ausgelöst {Schulzeit.Lokal(lage.Beginn):dd.MM.yyyy HH:mm} Uhr ({lage.Quelle}), beendet {Schulzeit.Lokal(lage.BeendetUm.Value):HH:mm} Uhr, Dauer {(int)dauer.TotalMinutes} min {dauer.Seconds} s.

            Gruppen mit Personen: {gruppenMitPersonen.Count}; Rückmeldungen: {rueck.Count}; ohne Rückmeldung bis zum Ende: {bild.OhneRueckmeldung}.
            Alle Gruppen gemeldet: {(alleGemeldet is { } a ? $"nach {(int)(a - lage.Beginn).TotalMinutes} min {(a - lage.Beginn).Seconds} s" : "nicht erreicht")}.
            Erwartet (laut Plan und Anwesenheit): {bild.Erwartet}; gemeldet: {bild.Gemeldet}; zuletzt als fehlend gemeldet: {bild.Vermisste.Count}; Verletzte: {bild.Verletzte}.

            Der Bericht enthält keine Namen. Einzelheiten stehen im Lagebild der Schule.
            """;
        var titel = $"{(lage.Uebung ? "Übungsbericht" : "Bericht")} {lage.Art.Anzeigetext()} vom {Schulzeit.Lokal(lage.Beginn):dd.MM.yyyy}";
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Notfallbericht, "Notfalllage", lage.Id, ausfuehrung.Heute, titel, text, abbruch: abbruch);
        lage.BerichtId = d.Id;
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(lage.Uebung ? "Übung beendet, Bericht erstellt." : "Entwarnung gegeben, Bericht erstellt.",
            new Folgeschritt("Bericht ansehen", $"pruefen/{d.Pruefcode}", true));
    }

    /// <summary>Frühere Lagen mit Prüfcode des Berichts (Link auf die Prüfseite).</summary>
    public async Task<IReadOnlyList<(Notfalllage Lage, string? Bericht)>> VerlaufAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Notfall, Schulbereich, abbruch);
        var lagen = await db.Q<Notfalllage>().Where(l => l.SchuleId == ausfuehrung.Schule).OrderByDescending(l => l.Beginn).Take(30).ToListAsync(abbruch);
        var berichte = lagen.Where(l => l.BerichtId != null).Select(l => l.BerichtId!.Value).ToList();
        var codes = await db.Q<Dokument>().Where(d => berichte.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Pruefcode, abbruch);
        return lagen.Select(l => (l, l.BerichtId is { } b ? codes.GetValueOrDefault(b) : null)).ToList();
    }
}
