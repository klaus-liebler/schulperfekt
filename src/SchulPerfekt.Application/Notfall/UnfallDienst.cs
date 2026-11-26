using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Application.Notfall;

/// <summary>Erfassung der Ersten Hilfe durch die Lehrkraft bzw. den Ersthelfer, oft mobil und in Eile.</summary>
public sealed record ErsteHilfe(Guid PersonId, DateTimeOffset Zeitpunkt, string Ort, string Hergang, string Verletzung, string Massnahme,
    bool NotfallmedikamentGegeben, bool RettungsdienstGerufen, bool Arztbesuch);

public sealed record Verbandbuchzeile(Guid Id, DateTimeOffset Zeitpunkt, string Name, string Ort, string Hergang, string Verletzung, string Massnahme,
    string Ersthelfer, bool Medikament, bool Rettungsdienst, bool Arzt, Unfallanzeige? Anzeige, string? Pruefcode, Guid PersonId = default, string? Klasse = null,
    bool Storniert = false, string? Stornogrund = null, bool Berichtigung = false, bool Aenderbar = false, DateTimeOffset? OhneGrundBis = null);

/// <summary>
/// Verbandbuch und Unfallanzeige (UC-1208, UC-1209, UC-1215, FA-1210, FA-1211, FA-1221). Wer Erste Hilfe leistet, erfasst kurz; musste ein Arzt
/// oder der Rettungsdienst kommen, legt SchulPerfekt die Unfallanzeige vorausgefüllt an (versiegeltes PDF), überwacht die Frist über eine Aufgabe
/// für das Sekretariat und informiert die Sorgeberechtigten. Hergang, Verletzung und Maßnahme sind verschlüsselt gespeichert.
/// </summary>
public sealed class UnfallDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, ISchluesseldienst schluessel,
    Personenverzeichnis verzeichnis, Dokumentdienst dokumente, AufgabenDienst aufgaben)
{
    public const string Gemeldet = "Unfall.Gemeldet";

    /// <summary>Frist für die Unfallanzeige in Tagen nach Kenntnis ⚑ prüfen (SGB VII § 193: drei Tage).</summary>
    public const int FristTage = 3;

    /// <summary>Aufbewahrung des Verbandbuchs ⚑ prüfen (DGUV: fünf Jahre).</summary>
    public const int AufbewahrungJahre = 5;

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    private byte[] Zu(string text) => schluessel.Verschluesseln(Encoding.UTF8.GetBytes(text.Trim()));

    private string Von(byte[] b) => b.Length == 0 ? "" : Encoding.UTF8.GetString(schluessel.Entschluesseln(b));

    /// <summary>So lange darf die eintragende Person ohne Begründung berichtigen oder zurückziehen ⚑ Schulregel.</summary>
    public static readonly TimeSpan Korrekturfenster = Korrekturregel.Fenster;

    public static bool Anzeigepflichtig(Verbandbucheintrag e) => e.Arztbesuch || e.RettungsdienstGerufen;

    /// <summary>Verletzte Person suchen (fehlertolerant wie die Alles-Suche): Schülerinnen und Schüler, auf Wunsch Beschäftigte.</summary>
    public async Task<IReadOnlyList<Personenkurz>> PersonenSuchenAsync(string text, bool beschaeftigte = false, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Unfall, Schulbereich, abbruch);
        return beschaeftigte
            ? await verzeichnis.BeschaeftigteSuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, 20, abbruch)
            : await verzeichnis.SuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, [Zugehoerigkeitsart.Schueler], 20, abbruch);
    }

    public async Task<NaechsteSchritte> ErsteHilfeAsync(ErsteHilfe e, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Unfall, Schulbereich, abbruch);
        return (await ErfassenAsync(e, "Erste Hilfe dokumentiert", abbruch)).Folge;
    }

    /// <summary>Darf die angemeldete Person den Eintrag ändern, und braucht sie dafür eine Begründung?</summary>
    private async Task<(bool Darf, bool GrundNoetig)> AenderungsrechtAsync(Verbandbucheintrag e, CancellationToken abbruch)
    {
        var eigener = e.ErsthelferId == ausfuehrung.Person;
        var imFenster = eigener && ausfuehrung.Jetzt <= await EingetragenUmAsync(e, abbruch) + Korrekturfenster;
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Unfall, Schulbereich, abbruch)).Erlaubt;
        return (eigener || verwaltung, !imFenster);
    }

    private async Task<DateTimeOffset> EingetragenUmAsync(Verbandbucheintrag e, CancellationToken abbruch) =>
        await db.Q<Vorgang>().Where(v => v.Id == e.VorgangId).Select(v => v.Zeitpunkt).FirstOrDefaultAsync(abbruch);

    private async Task<Verbandbucheintrag> AenderbarAsync(Guid id, string? grund, CancellationToken abbruch)
    {
        var e = await db.Q<Verbandbucheintrag>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Eintrag gibt es nicht.");
        if (e.StorniertUm is not null)
        {
            throw new FachlicherFehler("STORNIERT", "Dieser Eintrag ist schon berichtigt bzw. zurückgezogen.");
        }

        var (darf, grundNoetig) = await AenderungsrechtAsync(e, abbruch);
        if (!darf)
        {
            throw new FachlicherFehler("KEIN_RECHT", "Berichtigen dürfen die eintragende Person, das Sekretariat und die Schulleitung.", "Sekretariat, Schulleitung");
        }

        if (grundNoetig && string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("GRUND_FEHLT",
                $"Nach {Korrekturfenster.TotalMinutes:0} Minuten braucht eine Berichtigung eine Begründung (der ursprüngliche Eintrag bleibt nachvollziehbar erhalten).");
        }

        return e;
    }

    /// <summary>Unfallanzeige des alten Eintrags aufheben, solange sie nicht übermittelt ist; sonst Hinweis.</summary>
    private async Task<string?> AnzeigeAufhebenAsync(Vorgang v, Verbandbucheintrag alt, CancellationToken abbruch)
    {
        var a = await db.Q<Unfallanzeige>().SingleOrDefaultAsync(x => x.VerbandbucheintragId == alt.Id && x.AufgehobenUm == null, abbruch);
        if (a is null)
        {
            return null;
        }

        if (a.UebermitteltUm is not null)
        {
            return "Die Unfallanzeige war schon übermittelt – bitte die Berichtigung der Unfallkasse nachreichen ⚑.";
        }

        a.AufgehobenUm = ausfuehrung.Jetzt;
        await aufgaben.AutomatischSchliessenAsync(v, "Unfallanzeige", a.Id, abbruch);
        return null;
    }

    /// <summary>
    /// Eintrag berichtigen: Innerhalb von 30 Minuten darf die eintragende Person ohne Begründung korrigieren, danach mit Begründung (auch Sekretariat
    /// und Schulleitung). Der alte Eintrag bleibt als „berichtigt“ erhalten; eine noch nicht übermittelte Unfallanzeige wird aufgehoben und bei Bedarf
    /// neu erzeugt. Eine schon versandte Elterninformation lässt sich nicht zurückholen.
    /// </summary>
    public async Task<NaechsteSchritte> BerichtigenAsync(Guid eintragId, ErsteHilfe neu, string? grund, CancellationToken abbruch = default)
    {
        var alt = await AenderbarAsync(eintragId, grund, abbruch);
        var (eintrag, folge, v) = await ErfassenAsync(neu with { }, "Verbandbucheintrag berichtigt", abbruch, alt.ErsthelferId, grund);
        alt.StorniertUm = ausfuehrung.Jetzt;
        alt.Stornogrund = string.IsNullOrWhiteSpace(grund) ? "Korrektur durch die eintragende Person" : grund.Trim();
        alt.BerichtigtDurchId = eintrag.Id;
        var hinweis = await AnzeigeAufhebenAsync(v, alt, abbruch);
        await db.SaveChangesAsync(abbruch);
        return hinweis is null ? folge : NaechsteSchritte.Mit($"{folge.Meldung} {hinweis}", [.. folge.Schritte]);
    }

    /// <summary>Eintrag zurückziehen (z. B. falsche Person): wie Berichtigen, aber ohne Ersatz.</summary>
    public async Task<NaechsteSchritte> ZurueckziehenAsync(Guid eintragId, string? grund, CancellationToken abbruch = default)
    {
        var e = await AenderbarAsync(eintragId, grund, abbruch);
        var v = vorgaenge.Neu("Verbandbucheintrag zurückgezogen", Umkehrbarkeit.NurKorrigierbar, grund);
        vorgaenge.Bezug(v, "Person", e.PersonId);
        e.StorniertUm = ausfuehrung.Jetzt;
        e.Stornogrund = string.IsNullOrWhiteSpace(grund) ? "von der eintragenden Person zurückgezogen" : grund.Trim();
        var hinweis = await AnzeigeAufhebenAsync(v, e, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(hinweis ?? "Zurückgezogen; der Eintrag bleibt durchgestrichen nachvollziehbar.");
    }

    private async Task<(Verbandbucheintrag Eintrag, NaechsteSchritte Folge, Vorgang Vorgang)> ErfassenAsync(ErsteHilfe e, string art, CancellationToken abbruch,
        Guid? ersthelfer = null, string? grund = null)
    {
        if (string.IsNullOrWhiteSpace(e.Hergang) || string.IsNullOrWhiteSpace(e.Massnahme))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte kurz Hergang und Maßnahme angeben – ein Satz genügt.");
        }

        if (e.Zeitpunkt > ausfuehrung.Jetzt.AddMinutes(5))
        {
            throw new FachlicherFehler("ZEIT_IN_ZUKUNFT", "Der Zeitpunkt liegt in der Zukunft.");
        }

        var v = vorgaenge.Neu(art, Umkehrbarkeit.NurKorrigierbar, grund);
        var eintrag = new Verbandbucheintrag
        {
            SchuleId = ausfuehrung.Schule, PersonId = e.PersonId, ErsthelferId = ersthelfer ?? ausfuehrung.Person, Zeitpunkt = e.Zeitpunkt, Ort = e.Ort.Trim(),
            Hergang = Zu(e.Hergang), Verletzung = Zu(e.Verletzung ?? ""), Massnahme = Zu(e.Massnahme), NotfallmedikamentGegeben = e.NotfallmedikamentGegeben,
            RettungsdienstGerufen = e.RettungsdienstGerufen, Arztbesuch = e.Arztbesuch,
            Aufbewahrungsfrist = DateOnly.FromDateTime(Schulzeit.Lokal(e.Zeitpunkt)).AddYears(AufbewahrungJahre), VorgangId = v.Id,
        };
        db.Add(eintrag);
        vorgaenge.Bezug(v, "Person", e.PersonId);
        var name = await verzeichnis.NameAsync(e.PersonId, ausfuehrung.Heute, abbruch);
        var schritte = new List<Folgeschritt>();
        if (Anzeigepflichtig(eintrag))
        {
            var anzeige = await AnzeigeErzeugenAsync(v, eintrag, e, name, abbruch);
            await aufgaben.AnlegenAsync(v, "Unfallanzeige", $"Unfallanzeige:{anzeige.Id:N}", "Unfallanzeige", anzeige.Id, Rolle.Sekretariat, null,
                $"Unfallanzeige für {name} prüfen und übermitteln (Frist {anzeige.Frist:dd.MM.})", Schulzeit.AlsUtc(anzeige.Frist, new TimeOnly(12, 0)), "verbandbuch",
                abbruch: abbruch);
            schritte.Add(new Folgeschritt("Unfallanzeige ansehen", "verbandbuch", true));
        }

        if (e.NotfallmedikamentGegeben || e.RettungsdienstGerufen)
        {
            // FA-1221: Schulleitung erfährt es sofort
            await aufgaben.AnlegenAsync(v, "NotfallInformiert", $"Notfall:{eintrag.Id:N}", "Person", e.PersonId, Rolle.Schulleitung, null,
                $"Notfall bei {name}: {(e.RettungsdienstGerufen ? "Rettungsdienst gerufen" : "Notfallmedikament gegeben")}", ausfuehrung.Jetzt, "verbandbuch", abbruch: abbruch);
        }

        if (Anzeigepflichtig(eintrag) || e.NotfallmedikamentGegeben)
        {
            vorgaenge.Ereignis(v, Gemeldet, "Verbandbucheintrag", eintrag.Id, ausfuehrung.Heute);
        }

        await db.SaveChangesAsync(abbruch);
        var korrektur = $" Berichtigen ohne Begründung bis {Schulzeit.Lokal(ausfuehrung.Jetzt + Korrekturfenster):HH:mm} Uhr.";
        return (eintrag, NaechsteSchritte.Mit((Anzeigepflichtig(eintrag)
            ? "Im Verbandbuch eingetragen. Die Unfallanzeige ist vorausgefüllt, das Sekretariat übermittelt sie; die Eltern werden informiert."
            : e.NotfallmedikamentGegeben ? "Im Verbandbuch eingetragen; Eltern und Schulleitung werden informiert." : "Im Verbandbuch eingetragen.") + korrektur, [.. schritte]), v);
    }

    private async Task<Unfallanzeige> AnzeigeErzeugenAsync(Vorgang v, Verbandbucheintrag eintrag, ErsteHilfe e, string name, CancellationToken abbruch)
    {
        var heute = ausfuehrung.Heute;
        var kern = await db.Gueltig<Personenkern>(heute).SingleAsync(k => k.PersonId == e.PersonId, abbruch);
        var klasse = (await verzeichnis.KlassenAsync([e.PersonId], heute, abbruch)).GetValueOrDefault(e.PersonId).Name;
        var anschrift = await (from h in db.Gueltig<Haushaltsmitgliedschaft>(heute).Where(h => h.PersonId == e.PersonId).OrderByDescending(h => h.Hauptwohnung)
                               join a in db.Gueltig<Anschrift>(heute) on h.HaushaltId equals a.HaushaltId
                               select a).FirstOrDefaultAsync(abbruch);
        var schule = await db.Gueltig<Schulangaben>(heute).SingleAsync(s => s.SchuleId == ausfuehrung.Schule, abbruch);
        var schulnummer = await db.Q<Schule>().Where(s => s.Id == ausfuehrung.Schule).Select(s => s.Schulnummer).SingleAsync(abbruch);
        var helfer = await verzeichnis.NameAsync(ausfuehrung.Person, heute, abbruch);
        var lokal = Schulzeit.Lokal(e.Zeitpunkt);
        var text = $"""
            Unfallversicherungsträger: Unfallkasse (Landesprofil) ⚑ Formular und Übermittlungsweg prüfen
            Einrichtung: {schule.Name}, Schulnummer {schulnummer}, {schule.Strasse}, {schule.Postleitzahl} {schule.Ort}

            Versicherte Person: {name}, geboren am {kern.Geburtsdatum:dd.MM.yyyy}, Klasse {klasse ?? "–"}
            Anschrift: {anschrift?.Einzeilig ?? "nicht hinterlegt"}

            Unfallzeitpunkt: {lokal:dd.MM.yyyy, HH:mm} Uhr
            Unfallort: {e.Ort}
            Hergang: {e.Hergang.Trim()}
            Verletzung: {(string.IsNullOrWhiteSpace(e.Verletzung) ? "–" : e.Verletzung.Trim())}
            Erstversorgung: {e.Massnahme.Trim()} (durch {helfer})
            Rettungsdienst gerufen: {(e.RettungsdienstGerufen ? "ja" : "nein")} · ärztliche Behandlung: {(e.Arztbesuch ? "ja" : "nein")} · Notfallmedikament gegeben: {(e.NotfallmedikamentGegeben ? "ja" : "nein")}

            Erstellt aus dem Verbandbuch; vor dem Übermitteln prüfen und ergänzen (behandelnde Ärztin bzw. Arzt, Zeugen).
            """;
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Unfallanzeige, "Verbandbucheintrag", eintrag.Id, heute, $"Unfallanzeige {name} vom {lokal:dd.MM.yyyy}", text,
            abbruch: abbruch);
        var anzeige = new Unfallanzeige
        {
            SchuleId = ausfuehrung.Schule, VerbandbucheintragId = eintrag.Id, DokumentId = d.Id, Frist = DateOnly.FromDateTime(lokal).AddDays(FristTage), VorgangId = v.Id,
        };
        db.Add(anzeige);
        return anzeige;
    }

    /// <summary>Übermittlung vermerken (Weg ⚑ prüfen: Online-Portal der Unfallkasse); erledigt die Fristaufgabe.</summary>
    public async Task<NaechsteSchritte> UebermittelnAsync(Guid anzeigeId, string weg, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Unfall, Schulbereich, abbruch);
        var a = await db.Q<Unfallanzeige>().SingleOrDefaultAsync(x => x.Id == anzeigeId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Unfallanzeige gibt es nicht.");
        if (a.AufgehobenUm is not null)
        {
            throw new FachlicherFehler("AUFGEHOBEN", "Diese Unfallanzeige ist aufgehoben, weil der Eintrag berichtigt bzw. zurückgezogen wurde.");
        }

        if (a.UebermitteltUm is { } schon)
        {
            return NaechsteSchritte.Mit($"Bereits am {Schulzeit.Lokal(schon):dd.MM.yyyy} übermittelt ({a.Uebermittlungsweg}).");
        }

        if (string.IsNullOrWhiteSpace(weg))
        {
            throw new FachlicherFehler("WEG_FEHLT", "Bitte angeben, wie die Anzeige übermittelt wurde (z. B. Online-Portal der Unfallkasse).");
        }

        var v = vorgaenge.Neu("Unfallanzeige übermittelt", Umkehrbarkeit.NurKorrigierbar, weg);
        vorgaenge.Bezug(v, "Unfallanzeige", a.Id);
        a.UebermitteltUm = ausfuehrung.Jetzt;
        a.Uebermittlungsweg = weg.Trim();
        await aufgaben.AutomatischSchliessenAsync(v, "Unfallanzeige", a.Id, abbruch);

        await db.SaveChangesAsync(abbruch);
        var spaet = DateOnly.FromDateTime(Schulzeit.Lokal(a.UebermitteltUm.Value)) > a.Frist;
        return NaechsteSchritte.Mit(spaet ? $"Übermittlung vermerkt – nach der Frist ({a.Frist:dd.MM.}); bitte den Grund in der Anzeige nennen." : "Übermittlung vermerkt.");
    }

    public async Task<IReadOnlyList<Verbandbuchzeile>> VerbandbuchAsync(int tage = 90, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Unfall, Schulbereich, abbruch);
        var ab = ausfuehrung.Jetzt.AddDays(-tage);
        var eintraege = await db.Q<Verbandbucheintrag>().Where(e => e.SchuleId == ausfuehrung.Schule && e.Zeitpunkt >= ab).OrderByDescending(e => e.Zeitpunkt).ToListAsync(abbruch);
        var ids = eintraege.Select(e => e.Id).ToList();
        var anzeigen = await db.Q<Unfallanzeige>().Where(a => ids.Contains(a.VerbandbucheintragId) && a.AufgehobenUm == null).ToListAsync(abbruch);
        var vorgangIds = eintraege.Select(e => e.VorgangId).ToList();
        var eingetragen = await db.Q<Vorgang>().Where(v => vorgangIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, v => v.Zeitpunkt, abbruch);
        var verwaltung = (await rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Unfall, Schulbereich, abbruch)).Erlaubt;
        var berichtigungen = eintraege.Where(e => e.BerichtigtDurchId is not null).Select(e => e.BerichtigtDurchId!.Value).ToHashSet();
        var dokIds = anzeigen.Select(a => a.DokumentId).ToList();
        var codes = await db.Q<Dokument>().Where(d => dokIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.Pruefcode, abbruch);
        var namen = await verzeichnis.KurzAsync(eintraege.SelectMany(e => new[] { e.PersonId, e.ErsthelferId }), ausfuehrung.Heute, abbruch);
        return eintraege.Select(e =>
        {
            var a = anzeigen.FirstOrDefault(x => x.VerbandbucheintragId == e.Id);
            var eigener = e.ErsthelferId == ausfuehrung.Person;
            var bis = eigener ? eingetragen.GetValueOrDefault(e.VorgangId) + Korrekturfenster : (DateTimeOffset?)null;
            return new Verbandbuchzeile(e.Id, e.Zeitpunkt, namen[e.PersonId].Anzeigename, e.Ort, Von(e.Hergang), Von(e.Verletzung), Von(e.Massnahme),
                namen[e.ErsthelferId].Anzeigename, e.NotfallmedikamentGegeben, e.RettungsdienstGerufen, e.Arztbesuch, a, a is null ? null : codes.GetValueOrDefault(a.DokumentId),
                e.PersonId, namen[e.PersonId].Klasse, e.StorniertUm is not null, e.Stornogrund, berichtigungen.Contains(e.Id), e.StorniertUm is null && (eigener || verwaltung),
                bis > ausfuehrung.Jetzt ? bis : null);
        }).ToList();
    }
}

/// <summary>Unfall mit Arzt, Rettungsdienst oder Notfallmedikament → Sorgeberechtigte informieren (FA-1221), ohne Einzelheiten zum Befund.</summary>
public sealed class UnfallEmpfaenger(KommunikationDienst kommunikation, Personenverzeichnis verzeichnis, Datenbank db) : IEreignisempfaenger
{
    public string Name => "Eltern bei Unfall informieren";

    public bool Interessiert(string art) => art == UnfallDienst.Gemeldet;

    public async Task VerarbeitenAsync(AusgehendesEreignis ereignis, CancellationToken abbruch)
    {
        var e = await db.Q<Verbandbucheintrag>().SingleAsync(x => x.Id == ereignis.GegenstandId, abbruch);
        var tag = ereignis.Datum ?? DateOnly.FromDateTime(ereignis.Zeitpunkt.UtcDateTime);
        var kind = await verzeichnis.KurzAsync(e.PersonId, tag, abbruch);
        var was = e.RettungsdienstGerufen ? "Der Rettungsdienst wurde gerufen." : e.Arztbesuch ? "Eine ärztliche Behandlung ist nötig." : "Das Notfallmedikament wurde gegeben.";
        var nachricht = await kommunikation.EntwurfAsync($"{kind.Vorname} hatte heute einen Unfall bzw. Notfall",
            $"Um {Schulzeit.Lokal(e.Zeitpunkt):HH:mm} Uhr wurde {kind.Vorname} in der Schule erstversorgt. {was} " +
            "Bitte melden Sie sich im Sekretariat; dort erfahren Sie alles Weitere. Wenn Sie schon telefonisch informiert wurden, ist diese Nachricht nur die Bestätigung.",
            [new Nachrichtenziel { Art = Zielart.Kind, KindId = e.PersonId }], Wichtigkeit.Dringend, Bestaetigungsregel.Keine, Bestaetigungsart.Gelesen, tag, null,
            abbruch: abbruch);
        await kommunikation.VersendenAsync(nachricht, abbruch);
    }
}
