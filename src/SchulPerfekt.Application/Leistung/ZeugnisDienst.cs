using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Leistung;

public sealed record Zeugnisabschnittszeile(Zeugnisabschnitt Abschnitt, Guid? FachId, string Titel, int? Note, string Text, int? Vorschlag, string? Textvorschlag);

public sealed record Zeugnisansicht(Zeugnis Zeugnis, string Name, string Klasse, Zeugnisstatus Status, IReadOnlyList<Zeugnisabschnittszeile> Abschnitte,
    int Fehltage, int Unentschuldigt, IReadOnlyList<string> Fehlt, string? Pruefcode);

public sealed record Zeugnisuebersichtszeile(Guid ZeugnisId, Guid PersonId, string Name, Zeugnisstatus Status, int Fehlt, bool Gefaehrdung, string? Pruefcode,
    bool Gewarnt = false)
{
    /// <summary>Gefährdung ohne Warnung im Schuljahr (FA-607): Nichtversetzung wegen dieser Leistungen ggf. ausgeschlossen ⚑ Landesrecht.</summary>
    public bool OhneWarnung => Gefaehrdung && !Gewarnt;
}

/// <summary>
/// Zeugnisse (UC-608, UC-609, FA-605, FA-606, FA-610; Fahrplan I8): Art je Jahrgang und Halbjahr aus dem Landesprofil (Bericht in der
/// Schuleingangsphase, Noten ab Klasse 3, Empfehlung in Klasse 4 ⚑ prüfen). Vorbereiten legt je Kind einen Entwurf an; Notenvorschläge kommen
/// aus dem Notenbuch, Textvorschläge aus dem Kompetenzraster (Bausteine, deterministisch) – die Lehrkraft entscheidet. Klassenleitung meldet
/// „fertig“, die Schulleitung gibt frei (zweiter Faktor): dann entsteht das versiegelte PDF mit Fehltagen aus dem Klassenbuch.
/// </summary>
public sealed class ZeugnisDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Schulregeln regeln, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, LeistungDienst leistung, KlassenbuchDienst klassenbuch, Dokumentdienst dokumente)
{
    private readonly Dictionary<(Guid Klasse, Guid Fach, DateOnly Tag), Notenbuch> notenbuecher = [];

    private Gegenstandsbereich Klasse(Guid klasse, Guid? person = null) => new(ausfuehrung.Schule, [klasse], person);

    /// <summary>Notenbuch je Klasse, Fach und Stichtag einmal je Bereich laden (Übersicht über alle Kinder).</summary>
    private async Task<Notenbuch> NotenbuchAsync(Guid klasse, Guid fach, DateOnly tag, CancellationToken abbruch)
    {
        if (!notenbuecher.TryGetValue((klasse, fach, tag), out var buch))
        {
            notenbuecher[(klasse, fach, tag)] = buch = await leistung.NotenbuchAsync(klasse, fach, tag, abbruch);
        }

        return buch;
    }

    private async Task<(Schuljahr Sj, int Halbjahr, int Jahrgang, string KlassenName, Zeugnisregel? Regel)> RahmenAsync(Guid klasse, DateOnly tag, CancellationToken abbruch)
    {
        var (sj, halbjahr) = await leistung.HalbjahrAsync(tag, abbruch);
        var angaben = await db.Gueltig<Lerngruppenangaben>(tag).SingleAsync(a => a.LerngruppeId == klasse, abbruch);
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        return (sj, halbjahr, angaben.Jahrgang ?? 0, angaben.Name, profil.Zeugnisse.FirstOrDefault(z => z.Jahrgang == angaben.Jahrgang && z.Halbjahr == halbjahr));
    }

    /// <summary>Entwürfe für alle Kinder der Klasse anlegen (fehlende ergänzen, vorhandene bleiben).</summary>
    public async Task<NaechsteSchritte> VorbereitenAsync(Guid klasse, DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Leistung, Klasse(klasse), abbruch);
        var (sj, halbjahr, jahrgang, name, regel) = await RahmenAsync(klasse, tag, abbruch);
        if (regel is null)
        {
            throw new FachlicherFehler("KEIN_ZEUGNIS", $"Für Jahrgang {jahrgang} gibt es im {halbjahr}. Halbjahr laut Landesprofil kein Zeugnis ⚑ prüfen.");
        }

        var kinder = await plan.MitgliederAsync(klasse, tag, abbruch);
        var vorhanden = await db.Q<Zeugnis>().Where(z => z.SchuljahrId == sj.Id && z.Halbjahr == halbjahr && kinder.Contains(z.PersonId)).Select(z => z.PersonId).ToListAsync(abbruch);
        var v = vorgaenge.Neu($"Zeugnisse vorbereitet: {name}, {halbjahr}. Halbjahr");
        vorgaenge.Bezug(v, "Lerngruppe", klasse);
        var neu = 0;
        foreach (var k in kinder.Except(vorhanden))
        {
            var z = new Zeugnis
            {
                SchuleId = ausfuehrung.Schule, PersonId = k, SchuljahrId = sj.Id, Halbjahr = halbjahr, KlasseId = klasse, Art = Enum.Parse<Zeugnisart>(regel.Art),
                ArbeitsSozialverhalten = regel.ArbeitsSozialverhalten, Empfehlung = regel.Empfehlung,
            };
            db.Add(z);
            db.Add(new Zeugnisstatuswechsel { ZeugnisId = z.Id, Status = Zeugnisstatus.Entwurf, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
            neu++;
        }

        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"{neu} Zeugnisentwürfe angelegt ({Enum.Parse<Zeugnisart>(regel.Art).Anzeigetext()}{(regel.Hinweis is { } h ? $"; {h}" : "")}).",
            new Folgeschritt("Zeugnisse bearbeiten", $"zeugnisse?klasse={klasse}", true));
    }

    private async Task<Zeugnis> ZeugnisAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Zeugnis>().SingleOrDefaultAsync(z => z.Id == id && z.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Zeugnis gibt es nicht.");

    private async Task<Zeugnisstatus> StatusAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Zeugnisstatuswechsel>().Where(s => s.ZeugnisId == id).OrderByDescending(s => s.Zeitpunkt).ThenByDescending(s => s.Id).Select(s => s.Status).FirstAsync(abbruch);

    /// <summary>Textbausteine aus dem Kompetenzraster (deterministisch, keine KI): je Bereich ein Satz, Beobachtungen werden angehängt.</summary>
    public static string Baustein(string vorname, string bereich, Kompetenzstufe stufe, string? beobachtung)
    {
        var satz = stufe switch
        {
            Kompetenzstufe.Sicher => $"Im Bereich „{bereich}“ zeigt {vorname} sichere Fähigkeiten.",
            Kompetenzstufe.Ueberwiegend => $"Im Bereich „{bereich}“ zeigt {vorname} überwiegend sichere Fähigkeiten.",
            Kompetenzstufe.Teilweise => $"Im Bereich „{bereich}“ gelingen {vorname} die Anforderungen teilweise.",
            _ => $"Im Bereich „{bereich}“ braucht {vorname} noch Unterstützung.",
        };
        return beobachtung is { Length: > 0 } b ? $"{satz} {b.TrimEnd('.')}." : satz;
    }

    public async Task<Zeugnisansicht> AnsichtAsync(Guid zeugnisId, CancellationToken abbruch = default) => await AnsichtAsync(zeugnisId, true, abbruch);

    private async Task<Zeugnisansicht> AnsichtAsync(Guid zeugnisId, bool mitFehltagen, CancellationToken abbruch)
    {
        var z = await ZeugnisAsync(zeugnisId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, Klasse(z.KlasseId, z.PersonId), abbruch);
        var sj = await db.Q<Schuljahr>().SingleAsync(s => s.Id == z.SchuljahrId, abbruch);
        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        var stichtag = Stichtag(sj, z.Halbjahr, profil);
        var kind = await verzeichnis.KurzAsync(z.PersonId, stichtag, abbruch);
        var klasse = await db.Gueltig<Lerngruppenangaben>(stichtag).Where(a => a.LerngruppeId == z.KlasseId).Select(a => a.Name).FirstOrDefaultAsync(abbruch) ?? "";
        var eintraege = await db.Q<Zeugniseintrag>().Where(e => e.ZeugnisId == z.Id && e.ErsetztDurchId == null).ToListAsync(abbruch);
        var faecher = await leistung.FaecherAsync(z.KlasseId, stichtag, abbruch);
        var kompetenzen = await db.Q<Kompetenzeinschaetzung>().Where(k => k.PersonId == z.PersonId && k.SchuljahrId == z.SchuljahrId && k.Halbjahr == z.Halbjahr
                                                                          && k.ErsetztDurchId == null && k.GueltigBis == null).ToListAsync(abbruch);
        var abschnitte = new List<Zeugnisabschnittszeile>();
        foreach (var f in faecher)
        {
            var e = eintraege.FirstOrDefault(x => x.Abschnitt == Zeugnisabschnitt.Fach && x.FachId == f.Id);
            int? vorschlag = null;
            if (z.Art != Zeugnisart.Bericht)
            {
                var buch = await NotenbuchAsync(z.KlasseId, f.Id, stichtag, abbruch);
                vorschlag = buch.Zeilen.FirstOrDefault(r => r.PersonId == z.PersonId)?.Vorschlag;
            }

            var bausteine = kompetenzen.Where(k => k.FachId == f.Id).OrderBy(k => k.Bereich, StringComparer.CurrentCulture)
                .Select(k => Baustein(kind.Vorname, k.Bereich, k.Stufe, k.Beobachtung)).ToList();
            abschnitte.Add(new Zeugnisabschnittszeile(Zeugnisabschnitt.Fach, f.Id, f.Name, e?.Note, e?.Text ?? "", vorschlag, bausteine.Count > 0 ? string.Join(" ", bausteine) : null));
        }

        if (z.ArbeitsSozialverhalten)
        {
            foreach (var (abschnitt, bereich) in new[] { (Zeugnisabschnitt.Arbeitsverhalten, "Arbeitsverhalten"), (Zeugnisabschnitt.Sozialverhalten, "Sozialverhalten") })
            {
                var e = eintraege.FirstOrDefault(x => x.Abschnitt == abschnitt);
                var k = kompetenzen.FirstOrDefault(x => x.FachId == null && x.Bereich == bereich);
                abschnitte.Add(new Zeugnisabschnittszeile(abschnitt, null, bereich, null, e?.Text ?? "", null, k is null ? null : Baustein(kind.Vorname, bereich, k.Stufe, k.Beobachtung)));
            }
        }

        if (z.Empfehlung)
        {
            var e = eintraege.FirstOrDefault(x => x.Abschnitt == Zeugnisabschnitt.Empfehlung);
            abschnitte.Add(new Zeugnisabschnittszeile(Zeugnisabschnitt.Empfehlung, null, "Begründete Empfehlung für die weiterführende Schule", null, e?.Text ?? "", null, null));
        }

        var bem = eintraege.FirstOrDefault(x => x.Abschnitt == Zeugnisabschnitt.Bemerkung);
        abschnitte.Add(new Zeugnisabschnittszeile(Zeugnisabschnitt.Bemerkung, null, "Bemerkungen", null, bem?.Text ?? "", null, null));

        var (fehltage, unentschuldigt) = mitFehltagen ? await FehltageAsync(z, sj, profil, abbruch) : (0, 0);
        var fehlt = Fehlend(z, abschnitte);
        var status = await StatusAsync(z.Id, abbruch);
        var dok = await db.Q<Zeugnisstatuswechsel>().Where(s => s.ZeugnisId == z.Id && s.DokumentId != null).OrderByDescending(s => s.Zeitpunkt).ThenByDescending(s => s.Id).Select(s => s.DokumentId).FirstOrDefaultAsync(abbruch);
        var code = dok is null ? null : await db.Q<Dokument>().Where(d => d.Id == dok).Select(d => d.Pruefcode).FirstOrDefaultAsync(abbruch);
        return new Zeugnisansicht(z, kind.Anzeigename, klasse, status, abschnitte, fehltage, unentschuldigt, fehlt, code);
    }

    private static DateOnly Stichtag(Schuljahr sj, int halbjahr, Landesprofil profil)
    {
        var teile = profil.HalbjahrBeginn.Split('-');
        var grenze = new DateOnly(sj.Beginn.Year + 1, int.Parse(teile[0], CultureInfo.InvariantCulture), int.Parse(teile[1], CultureInfo.InvariantCulture));
        return halbjahr == 1 ? grenze.AddDays(-1) : sj.Ende;
    }

    private static IReadOnlyList<string> Fehlend(Zeugnis z, IReadOnlyList<Zeugnisabschnittszeile> abschnitte) =>
        abschnitte.Where(a => a.Abschnitt != Zeugnisabschnitt.Bemerkung)
            .Where(a => a.Abschnitt == Zeugnisabschnitt.Fach
                ? (z.Art != Zeugnisart.Bericht && a.Note is null) || (z.Art != Zeugnisart.Noten && string.IsNullOrWhiteSpace(a.Text))
                : string.IsNullOrWhiteSpace(a.Text))
            .Select(a => a.Titel).ToList();

    /// <summary>Fehltage im Halbjahr bis zum Stichtag (bzw. heute), aus dem Klassenbuch berechnet (FA-606 „Fehlzeiten automatisch“).</summary>
    private async Task<(int Tage, int Unentschuldigt)> FehltageAsync(Zeugnis z, Schuljahr sj, Landesprofil profil, CancellationToken abbruch)
    {
        var teile = profil.HalbjahrBeginn.Split('-');
        var grenze = new DateOnly(sj.Beginn.Year + 1, int.Parse(teile[0], CultureInfo.InvariantCulture), int.Parse(teile[1], CultureInfo.InvariantCulture));
        var von = z.Halbjahr == 1 ? sj.Beginn : grenze;
        var bis = new[] { z.Halbjahr == 1 ? grenze.AddDays(-1) : sj.Ende, ausfuehrung.Heute }.Min();
        if (bis < von)
        {
            return (0, 0);
        }

        var zeilen = await klassenbuch.FehlzeitenAsync(z.PersonId, von, bis, abbruch);
        var tage = zeilen.Where(f => f.Ergebnis.IstFehlzeit).GroupBy(f => f.Datum).ToList();
        return (tage.Count, tage.Count(t => t.Any(f => f.Ergebnis.Bewertung == Fehlzeitbewertung.Unentschuldigt)));
    }

    /// <summary>Abschnitt setzen. Fachlehrkräfte nur für ihr Fach, die Klassenleitung alles; nach der Freigabe nicht mehr (Neuausstellung nötig).</summary>
    public async Task SetzenAsync(Guid zeugnisId, Zeugnisabschnitt abschnitt, Guid? fach, int? note, string text, CancellationToken abbruch = default)
    {
        var z = await ZeugnisAsync(zeugnisId, abbruch);
        var status = await StatusAsync(z.Id, abbruch);
        if (status is Zeugnisstatus.Freigegeben or Zeugnisstatus.Ausgegeben)
        {
            throw new FachlicherFehler("ZEUGNIS_FREIGEGEBEN", "Das Zeugnis ist freigegeben. Änderungen nur über eine Neuausstellung durch die Schulleitung.");
        }

        if (note is < 1 or > 6 || (note is not null && z.Art == Zeugnisart.Bericht))
        {
            throw new FachlicherFehler("NOTE_UNGUELTIG", z.Art == Zeugnisart.Bericht ? "Dieses Zeugnis ist ein Berichtszeugnis ohne Noten." : "Noten von 1 bis 6.");
        }

        var istKlassenleitung = (await rechte.EigeneRollenAsync(abbruch)).Any(r => r.Rolle is Domain.Identitaet.Rolle.Klassenleitung && r.Bereich.Contains(z.KlasseId)
                                                                                 || r.Rolle == Domain.Identitaet.Rolle.Schulleitung);
        if (!istKlassenleitung)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Leistung, Klasse(z.KlasseId, z.PersonId), abbruch);
            var unterrichtet = fach is { } f && await (from ul in db.Gueltig<UnterrichtLehrkraft>(ausfuehrung.Heute).Where(u => u.PersonId == ausfuehrung.Person)
                                                       join u in db.Q<Unterricht>().Where(u => u.FachId == f) on ul.UnterrichtId equals u.Id
                                                       join lg in db.Gueltig<UnterrichtLerngruppe>(ausfuehrung.Heute).Where(l => l.LerngruppeId == z.KlasseId) on u.Id equals lg.UnterrichtId
                                                       select ul).AnyAsync(abbruch);
            if (abschnitt != Zeugnisabschnitt.Fach || !unterrichtet)
            {
                throw new FachlicherFehler("NUR_EIGENES_FACH", "Fachlehrkräfte schreiben die Abschnitte ihres Fachs; alles andere die Klassenleitung.", "Klassenleitung");
            }
        }

        var bisher = await db.Q<Zeugniseintrag>().Where(e => e.ZeugnisId == z.Id && e.Abschnitt == abschnitt && e.FachId == fach).ToListAsync(abbruch);
        var aktuell = bisher.FirstOrDefault(e => e.IstAktuell);
        if (aktuell is not null && aktuell.Note == note && aktuell.Text == text.Trim())
        {
            return;
        }

        var v = vorgaenge.Neu("Zeugnis bearbeitet");
        vorgaenge.Bezug(v, "Zeugnis", z.Id);
        db.Anwenden(Zeitachse.Setzen(bisher, new Zeugniseintrag { ZeugnisId = z.Id, Abschnitt = abschnitt, FachId = fach, Note = note, Text = text.Trim() },
            aktuell?.GueltigVon ?? ausfuehrung.Heute, null, v, aktuell is null ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        if (status == Zeugnisstatus.Fertig)
        {
            db.Add(new Zeugnisstatuswechsel { ZeugnisId = z.Id, Status = Zeugnisstatus.Entwurf, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id }); // wieder offen
        }

        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Klassenleitung meldet das Zeugnis fertig zur Konferenz; fehlt etwas, wird es genannt.</summary>
    public async Task<NaechsteSchritte> FertigAsync(Guid zeugnisId, CancellationToken abbruch = default)
    {
        var ansicht = await AnsichtAsync(zeugnisId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Leistung, Klasse(ansicht.Zeugnis.KlasseId, ansicht.Zeugnis.PersonId), abbruch);
        if (ansicht.Fehlt.Count > 0)
        {
            throw new FachlicherFehler("UNVOLLSTAENDIG", $"Es fehlt noch: {string.Join(", ", ansicht.Fehlt)}.");
        }

        if (ansicht.Status != Zeugnisstatus.Entwurf)
        {
            return NaechsteSchritte.Mit($"Das Zeugnis ist bereits „{ansicht.Status.Anzeigetext()}“.");
        }

        var v = vorgaenge.Neu("Zeugnis fertig zur Konferenz");
        vorgaenge.Bezug(v, "Zeugnis", zeugnisId);
        db.Add(new Zeugnisstatuswechsel { ZeugnisId = zeugnisId, Status = Zeugnisstatus.Fertig, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Fertig zur Konferenz gemeldet.");
    }

    /// <summary>Konferenzübersicht der Klasse (FA-605): Status, Fehlendes, Gefährdung (Note 5 oder 6 ⚑ Versetzungsregel prüfen).</summary>
    public async Task<IReadOnlyList<Zeugnisuebersichtszeile>> UebersichtAsync(Guid klasse, DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, Klasse(klasse), abbruch);
        var (sj, halbjahr, _, _, _) = await RahmenAsync(klasse, tag, abbruch);
        var ids = await db.Q<Zeugnis>().Where(z => z.KlasseId == klasse && z.SchuljahrId == sj.Id && z.Halbjahr == halbjahr).Select(z => z.Id).ToListAsync(abbruch);
        var zeilen = new List<Zeugnisuebersichtszeile>();
        var gewarnt = (await db.Q<Leistungswarnung>().Where(w => w.SchuleId == ausfuehrung.Schule && w.SchuljahrId == sj.Id).Select(w => w.KindId).ToListAsync(abbruch)).ToHashSet();
        foreach (var id in ids)
        {
            var a = await AnsichtAsync(id, false, abbruch);
            zeilen.Add(new Zeugnisuebersichtszeile(id, a.Zeugnis.PersonId, a.Name, a.Status, a.Fehlt.Count, a.Abschnitte.Any(x => x.Note >= 5), a.Pruefcode,
                gewarnt.Contains(a.Zeugnis.PersonId)));
        }

        return zeilen.OrderBy(z => z.Name, StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), true)).ToList();
    }

    /// <summary>Schulleitung gibt alle fertigen Zeugnisse der Klasse frei (zweiter Faktor): je Kind ein versiegeltes PDF.</summary>
    public async Task<NaechsteSchritte> FreigebenAsync(Guid klasse, DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Leistung, Klasse(klasse), abbruch);
        var uebersicht = await UebersichtAsync(klasse, tag, abbruch);
        var fertig = uebersicht.Where(z => z.Status == Zeugnisstatus.Fertig).ToList();
        if (fertig.Count == 0)
        {
            throw new FachlicherFehler("NICHTS_FERTIG", $"Kein Zeugnis ist fertig gemeldet ({uebersicht.Count(z => z.Status == Zeugnisstatus.Entwurf)} Entwürfe).");
        }

        foreach (var zeile in fertig)
        {
            var a = await AnsichtAsync(zeile.ZeugnisId, abbruch);
            var v = vorgaenge.Neu("Zeugnis freigegeben", Umkehrbarkeit.NurKorrigierbar);
            vorgaenge.Bezug(v, "Zeugnis", a.Zeugnis.Id);
            var titel = $"{a.Zeugnis.Art.Anzeigetext()} {a.Zeugnis.Halbjahr}. Halbjahr – {a.Name}";
            var d = await dokumente.ErzeugenAsync(v, Dokumentart.Zeugnis, "Zeugnis", a.Zeugnis.Id, tag, titel, Text(a), abbruch: abbruch);
            db.Add(new Zeugnisstatuswechsel { ZeugnisId = a.Zeugnis.Id, Status = Zeugnisstatus.Freigegeben, Zeitpunkt = ausfuehrung.Jetzt, DokumentId = d.Id, VorgangId = v.Id });
            await db.SaveChangesAsync(abbruch);
        }

        var offen = uebersicht.Count - fertig.Count;
        return NaechsteSchritte.Mit($"{fertig.Count} Zeugnisse freigegeben und versiegelt{(offen > 0 ? $"; {offen} noch nicht fertig" : "")}.",
            new Folgeschritt("Zeugnisse drucken und ausgeben", $"zeugnisse?klasse={klasse}", true));
    }

    /// <summary>
    /// Neuausstellung eines freigegebenen Zeugnisses (z. B. Namensänderung, Verlust): neues versiegeltes Dokument mit Verweis auf das alte und Grund im
    /// Signaturvermerk; das alte bleibt im Archiv nachprüfbar. Nur Schulleitung mit zweitem Faktor.
    /// </summary>
    public async Task<NaechsteSchritte> NeuausstellenAsync(Guid zeugnisId, string grund, DateOnly tag, CancellationToken abbruch = default)
    {
        var a = await AnsichtAsync(zeugnisId, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Freigeben, Datenkategorie.Leistung, Klasse(a.Zeugnis.KlasseId), abbruch);
        if (string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte den Grund der Neuausstellung angeben (z. B. Verlust, Namensänderung).");
        }

        var letzte = await db.Q<Zeugnisstatuswechsel>().Where(w => w.ZeugnisId == zeugnisId && w.DokumentId != null).OrderByDescending(w => w.Zeitpunkt).ThenByDescending(w => w.Id).FirstOrDefaultAsync(abbruch)
                     ?? throw new FachlicherFehler("NICHT_FREIGEGEBEN", "Neu ausstellen lässt sich nur ein freigegebenes Zeugnis.");
        var v = vorgaenge.Neu("Zeugnis neu ausgestellt", Umkehrbarkeit.NurKorrigierbar, grund.Trim());
        vorgaenge.Bezug(v, "Zeugnis", zeugnisId);
        var titel = $"{a.Zeugnis.Art.Anzeigetext()} {a.Zeugnis.Halbjahr}. Halbjahr – {a.Name} (Neuausstellung)";
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Zeugnis, "Zeugnis", zeugnisId, tag, titel, Text(a), $"Neuausstellung am {tag:dd.MM.yyyy}: {grund.Trim()}",
            letzte.DokumentId, abbruch);
        db.Add(new Zeugnisstatuswechsel { ZeugnisId = zeugnisId, Status = a.Status, Zeitpunkt = ausfuehrung.Jetzt, DokumentId = d.Id, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Neu ausgestellt und versiegelt; das bisherige Dokument bleibt im Archiv.", new Folgeschritt("Neuausstellung ansehen", $"pruefen/{d.Pruefcode}", true));
    }

    public static string Text(Zeugnisansicht a)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{a.Name}, Klasse {a.Klasse}");
        sb.AppendLine();
        foreach (var x in a.Abschnitte.Where(x => x.Abschnitt == Zeugnisabschnitt.Fach))
        {
            sb.AppendLine(x.Note is { } n ? $"{x.Titel}: {Noten.Text(n)}" : $"{x.Titel}");
            if (!string.IsNullOrWhiteSpace(x.Text))
            {
                sb.AppendLine(x.Text);
            }

            sb.AppendLine();
        }

        foreach (var x in a.Abschnitte.Where(x => x.Abschnitt != Zeugnisabschnitt.Fach && !string.IsNullOrWhiteSpace(x.Text)))
        {
            sb.AppendLine($"{x.Titel}: {x.Text}");
            sb.AppendLine();
        }

        sb.AppendLine($"Fehltage: {a.Fehltage}, davon unentschuldigt: {a.Unentschuldigt}");
        return sb.ToString();
    }

    public async Task<int> AusgebenAsync(Guid klasse, DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Leistung, Klasse(klasse), abbruch);
        var freigegeben = (await UebersichtAsync(klasse, tag, abbruch)).Where(z => z.Status == Zeugnisstatus.Freigegeben).ToList();
        var v = vorgaenge.Neu("Zeugnisse ausgegeben");
        vorgaenge.Bezug(v, "Lerngruppe", klasse);
        foreach (var z in freigegeben)
        {
            db.Add(new Zeugnisstatuswechsel { ZeugnisId = z.ZeugnisId, Status = Zeugnisstatus.Ausgegeben, Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id });
        }

        await db.SaveChangesAsync(abbruch);
        return freigegeben.Count;
    }

    /// <summary>Ausgegebene Zeugnisse eines Kindes für die Eltern (Prüfcode für das PDF).</summary>
    public async Task<IReadOnlyList<(string Titel, string Pruefcode)>> FuerKindAsync(Guid kind, CancellationToken abbruch = default)
    {
        var klasse = (await verzeichnis.KlassenAsync([kind], ausfuehrung.Heute, abbruch)).GetValueOrDefault(kind).Id;
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, new Gegenstandsbereich(ausfuehrung.Schule, klasse == Guid.Empty ? null : [klasse], kind), abbruch);
        var ausgegeben = await (from z in db.Q<Zeugnis>().Where(z => z.PersonId == kind)
                                join s in db.Q<Zeugnisstatuswechsel>().Where(s => s.Status == Zeugnisstatus.Ausgegeben) on z.Id equals s.ZeugnisId
                                select z.Id).Distinct().ToListAsync(abbruch);
        var liste = await (from s in db.Q<Zeugnisstatuswechsel>().Where(s => ausgegeben.Contains(s.ZeugnisId) && s.DokumentId != null)
                           join d in db.Q<Dokument>() on s.DokumentId equals d.Id
                           select new { s.ZeugnisId, s.Zeitpunkt, s.Id, d.Titel, d.Pruefcode }).ToListAsync(abbruch);
        // je Zeugnis nur das aktuelle Dokument (nach einer Neuausstellung das neue)
        return liste.GroupBy(x => x.ZeugnisId).Select(g => g.OrderByDescending(x => x.Zeitpunkt).ThenByDescending(x => x.Id).First())
            .OrderByDescending(x => x.Zeitpunkt).Select(x => (x.Titel, x.Pruefcode)).ToList();
    }
}
