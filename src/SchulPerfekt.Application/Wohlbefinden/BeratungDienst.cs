using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Wohlbefinden;

namespace SchulPerfekt.Application.Wohlbefinden;

public sealed record Beratungsfallzeile(Guid Id, string Bezeichnung, string? Kind, Guid? KindId, string Verantwortlich, Dringlichkeit Dringlichkeit, DateOnly AngelegtAm,
    DateOnly? Wiedervorlage, DateOnly? AbgeschlossenAm, bool AusMeldung, Guid? KinderschutzvorgangId, IReadOnlyList<Protokollzeile> Protokoll)
{
    public bool Faellig(DateOnly heute) => AbgeschlossenAm is null && Wiedervorlage is { } w && w <= heute;
}

public sealed record Protokollzeile(DateTimeOffset Zeitpunkt, string Art, string Autor, string Text);

public sealed record Kinderschutzzeile(Guid Id, Guid KindId, string Kind, string? Klasse, Kinderschutzschritt Schritt, Gefaehrdungsstufe? Einschaetzung, string? Fachkraft,
    DateOnly AngelegtAm, DateOnly? AbgeschlossenAm, IReadOnlyList<Protokollzeile> Protokoll);

/// <summary>
/// Fallbearbeitung im Beratungsteam (Modul 24, FA-2402) und Kinderschutzvorgänge (Modul 7, FA-704). Beide Bereiche sind besonders geschützt:
/// Beratungsfälle sieht nur das Beratungsteam (nicht die Schulleitung); Kinderschutzvorgänge melden dürfen alle Beschäftigten, sehen und fortführen
/// nur Schulleitung und Beratungsteam. Texte sind verschlüsselt, Protokolleinträge nicht änderbar; jeder Lesezugriff wird protokolliert.
/// </summary>
public sealed class BeratungDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    ISchluesseldienst schluessel)
{
    private const int Hoechstlaenge = 4000;

    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    private byte[] Zu(string text) => schluessel.Verschluesseln(Encoding.UTF8.GetBytes(text.Trim()));

    private string Von(byte[] text) => Encoding.UTF8.GetString(schluessel.Entschluesseln(text));

    private static string Pruefen(string? text, string fehlt)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > Hoechstlaenge)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", fehlt);
        }

        return text;
    }

    // ---------- Beratungsfälle (UC-2402) ----------

    /// <summary>Fall anlegen, direkt oder aus einer anonymen Meldung (dann ohne Kind, die Meldung gilt als gelesen).</summary>
    public async Task<Guid> FallAnlegenAsync(string bezeichnung, Dringlichkeit dringlichkeit, Guid? kind = null, Guid? kummermeldung = null, DateOnly? wiedervorlage = null,
        string? ersteNotiz = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Beratung, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(bezeichnung) || bezeichnung.Length > 120)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte eine kurze Bezeichnung angeben (höchstens 120 Zeichen, möglichst ohne Namen).");
        }

        if (kummermeldung is { } km)
        {
            var m = await db.Q<Kummermeldung>().SingleOrDefaultAsync(x => x.Id == km && x.SchuleId == ausfuehrung.Schule, abbruch)
                    ?? throw new FachlicherFehler("UNBEKANNT", "Diese Meldung gibt es nicht.");
            if (await db.Q<Beratungsfall>().AnyAsync(f => f.KummermeldungId == km, abbruch))
            {
                throw new FachlicherFehler("SCHON_UEBERNOMMEN", "Diese Meldung ist schon als Fall übernommen.");
            }

            m.GelesenAm ??= ausfuehrung.Heute;
        }

        var f = new Beratungsfall
        {
            SchuleId = ausfuehrung.Schule, Bezeichnung = bezeichnung.Trim(), KindId = kind, KummermeldungId = kummermeldung, VerantwortlichId = ausfuehrung.Person,
            Dringlichkeit = dringlichkeit, AngelegtAm = ausfuehrung.Heute, Wiedervorlage = wiedervorlage ?? ausfuehrung.Heute.AddDays(dringlichkeit == Dringlichkeit.Hoch ? 2 : 14),
        };
        db.Add(f);
        if (!string.IsNullOrWhiteSpace(ersteNotiz))
        {
            db.Add(new Beratungseintrag { BeratungsfallId = f.Id, Art = Beratungseintragsart.Einschaetzung, Text = Zu(Pruefen(ersteNotiz, "")), AutorId = ausfuehrung.Person,
                Zeitpunkt = ausfuehrung.Jetzt });
        }

        vorgaenge.Neu("Beratungsfall angelegt");
        await db.SaveChangesAsync(abbruch);
        return f.Id;
    }

    public async Task EintragAsync(Guid fall, Beratungseintragsart art, string text, DateOnly? wiedervorlage = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Beratung, Schulbereich, abbruch);
        var f = await FallAsync(fall, abbruch);
        if (f.AbgeschlossenAm is not null)
        {
            throw new FachlicherFehler("ABGESCHLOSSEN", "Der Fall ist abgeschlossen.");
        }

        db.Add(new Beratungseintrag { BeratungsfallId = f.Id, Art = art, Text = Zu(Pruefen(text, "Bitte kurz festhalten, was war.")), AutorId = ausfuehrung.Person,
            Zeitpunkt = ausfuehrung.Jetzt });
        if (art == Beratungseintragsart.Abschluss)
        {
            f.AbgeschlossenAm = ausfuehrung.Heute;
            f.Wiedervorlage = null;
        }
        else if (wiedervorlage is { } w)
        {
            if (w < ausfuehrung.Heute)
            {
                throw new FachlicherFehler("ANGABE_UNGUELTIG", "Die Wiedervorlage liegt in der Vergangenheit.");
            }

            f.Wiedervorlage = w;
        }

        vorgaenge.Neu($"Beratungsfall: {art.Anzeigetext()}");
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<Beratungsfall> FallAsync(Guid fall, CancellationToken abbruch) =>
        await db.Q<Beratungsfall>().SingleOrDefaultAsync(f => f.Id == fall && f.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Fall gibt es nicht.");

    /// <summary>Fälle des Beratungsteams mit Protokoll; offene zuerst, fällige Wiedervorlagen oben.</summary>
    public async Task<IReadOnlyList<Beratungsfallzeile>> FaelleAsync(bool auchAbgeschlossene = false, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Beratung, Schulbereich, abbruch);
        var faelle = await db.Q<Beratungsfall>().Where(f => f.SchuleId == ausfuehrung.Schule && (auchAbgeschlossene || f.AbgeschlossenAm == null))
            .OrderBy(f => f.AbgeschlossenAm != null).ThenBy(f => f.Wiedervorlage).Take(200).ToListAsync(abbruch);
        var ids = faelle.Select(f => f.Id).ToList();
        var eintraege = (await db.Q<Beratungseintrag>().Where(e => ids.Contains(e.BeratungsfallId)).OrderBy(e => e.Zeitpunkt).ToListAsync(abbruch)).ToLookup(e => e.BeratungsfallId);
        var namen = await verzeichnis.KurzAsync(faelle.Select(f => f.VerantwortlichId).Concat(faelle.Where(f => f.KindId is not null).Select(f => f.KindId!.Value))
            .Concat(eintraege.SelectMany(g => g).Select(e => e.AutorId)).Distinct(), ausfuehrung.Heute, abbruch);
        string Name(Guid id) => namen.TryGetValue(id, out var p) ? p.Anzeigename : "?";
        return faelle.Select(f => new Beratungsfallzeile(f.Id, f.Bezeichnung, f.KindId is { } k ? Name(k) : null, f.KindId, Name(f.VerantwortlichId), f.Dringlichkeit,
            f.AngelegtAm, f.Wiedervorlage, f.AbgeschlossenAm, f.KummermeldungId is not null, f.KinderschutzvorgangId,
            eintraege[f.Id].Select(e => new Protokollzeile(e.Zeitpunkt, e.Art.Anzeigetext(), Name(e.AutorId), Von(e.Text))).ToList())).ToList();
    }

    /// <summary>Zahl fälliger Wiedervorlagen (Startseite des Beratungsteams).</summary>
    public async Task<int> FaelligAsync(CancellationToken abbruch = default)
    {
        if (!(await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Beratung, Schulbereich, abbruch)).Erlaubt)
        {
            return 0;
        }

        var heute = ausfuehrung.Heute;
        return await db.Q<Beratungsfall>().CountAsync(f => f.SchuleId == ausfuehrung.Schule && f.AbgeschlossenAm == null && f.Wiedervorlage <= heute, abbruch);
    }

    /// <summary>Übergang in einen Kinderschutzvorgang (FA-2402 → FA-704): nur mit bekanntem Kind; der Fall bleibt offen und verweist auf den Vorgang.</summary>
    public async Task<Guid> InKinderschutzAsync(Guid fall, string anhaltspunkte, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Beratung, Schulbereich, abbruch);
        var f = await FallAsync(fall, abbruch);
        if (f.KindId is not { } kind)
        {
            throw new FachlicherFehler("KIND_FEHLT", "Ein Kinderschutzvorgang braucht das betroffene Kind. Bei anonymen Meldungen bitte zuerst das Gespräch suchen.");
        }

        if (f.KinderschutzvorgangId is not null)
        {
            throw new FachlicherFehler("SCHON_UEBERGEBEN", "Zu diesem Fall gibt es schon einen Kinderschutzvorgang.");
        }

        var id = await KinderschutzMeldenAsync(kind, anhaltspunkte, abbruch);
        f.KinderschutzvorgangId = id;
        db.Add(new Beratungseintrag { BeratungsfallId = f.Id, Art = Beratungseintragsart.Massnahme, Text = Zu("In Kinderschutzvorgang übergeben."), AutorId = ausfuehrung.Person,
            Zeitpunkt = ausfuehrung.Jetzt });
        await db.SaveChangesAsync(abbruch);
        return id;
    }

    // ---------- Kinderschutz (UC-707, FA-704) ----------

    /// <summary>
    /// Anhaltspunkte melden (alle Beschäftigten): legt den Vorgang an und informiert Schulleitung und Beratungsteam über eine Aufgabe ohne Inhalt.
    /// Die meldende Person sieht den Vorgang danach nicht mehr (außer sie gehört selbst zu diesen Kreisen).
    /// </summary>
    public async Task<Guid> KinderschutzMeldenAsync(Guid kind, string anhaltspunkte, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Kinderschutz, new Gegenstandsbereich(ausfuehrung.Schule, PersonId: kind), abbruch);
        var text = Pruefen(anhaltspunkte, "Bitte die wahrgenommenen Anhaltspunkte sachlich beschreiben (was, wann, wer hat es gesehen oder gehört).");
        var k = await db.Q<Kinderschutzvorgang>().FirstOrDefaultAsync(x => x.SchuleId == ausfuehrung.Schule && x.KindId == kind && x.AbgeschlossenAm == null, abbruch);
        if (k is null)
        {
            k = new Kinderschutzvorgang { SchuleId = ausfuehrung.Schule, KindId = kind, AngelegtAm = ausfuehrung.Heute };
            db.Add(k);
        }

        db.Add(new Kinderschutzeintrag { KinderschutzvorgangId = k.Id, Schritt = Kinderschutzschritt.Anhaltspunkte, Text = Zu(text), AutorId = ausfuehrung.Person,
            Zeitpunkt = ausfuehrung.Jetzt });
        vorgaenge.Neu("Kinderschutz: Anhaltspunkte gemeldet");
        await db.SaveChangesAsync(abbruch);
        return k.Id;
    }

    /// <summary>
    /// Nächsten Schritt dokumentieren. Die Reihenfolge ist fest; wer einen Schritt überspringt (etwa das Elterngespräch, weil es das Kind gefährden würde),
    /// muss das begründen. Die Gefährdungseinschätzung verlangt die Stufe und die beteiligte Fachstelle; „Jugendamt“ setzt eine Einschätzung voraus.
    /// </summary>
    public async Task KinderschutzSchrittAsync(Guid vorgang, Kinderschutzschritt schritt, string text, Gefaehrdungsstufe? einschaetzung = null, string? fachkraft = null,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Kinderschutz, Schulbereich, abbruch);
        var k = await db.Q<Kinderschutzvorgang>().SingleOrDefaultAsync(x => x.Id == vorgang && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Vorgang gibt es nicht.");
        var fehler = Kinderschutzregel.Pruefen(k.Schritt, schritt, text, einschaetzung ?? k.Einschaetzung, fachkraft ?? k.Fachkraft, k.AbgeschlossenAm is not null);
        if (fehler is not null)
        {
            throw new FachlicherFehler("ABLAUF", fehler);
        }

        if (einschaetzung is not null)
        {
            k.Einschaetzung = einschaetzung;
        }

        if (!string.IsNullOrWhiteSpace(fachkraft))
        {
            k.Fachkraft = fachkraft.Trim();
        }

        var uebersprungen = Enumerable.Range((int)k.Schritt + 1, Math.Max(0, (int)schritt - (int)k.Schritt - 1)).Select(i => ((Kinderschutzschritt)i).Anzeigetext()).ToList();
        var protokoll = uebersprungen.Count == 0 ? text.Trim() : $"{text.Trim()} (übersprungen: {string.Join(", ", uebersprungen)})";
        if (schritt > k.Schritt)
        {
            k.Schritt = schritt;
        }

        if (schritt == Kinderschutzschritt.Abgeschlossen)
        {
            k.AbgeschlossenAm = ausfuehrung.Heute;
        }

        db.Add(new Kinderschutzeintrag { KinderschutzvorgangId = k.Id, Schritt = schritt, Text = Zu(protokoll), AutorId = ausfuehrung.Person, Zeitpunkt = ausfuehrung.Jetzt });
        vorgaenge.Neu($"Kinderschutz: {schritt.Anzeigetext()}");
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Kinderschutzzeile>> KinderschutzAsync(bool auchAbgeschlossene = false, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Kinderschutz, Schulbereich, abbruch);
        var liste = await db.Q<Kinderschutzvorgang>().Where(k => k.SchuleId == ausfuehrung.Schule && (auchAbgeschlossene || k.AbgeschlossenAm == null))
            .OrderByDescending(k => k.AngelegtAm).Take(100).ToListAsync(abbruch);
        var ids = liste.Select(k => k.Id).ToList();
        var eintraege = (await db.Q<Kinderschutzeintrag>().Where(e => ids.Contains(e.KinderschutzvorgangId)).OrderBy(e => e.Zeitpunkt).ToListAsync(abbruch))
            .ToLookup(e => e.KinderschutzvorgangId);
        var namen = await verzeichnis.KurzAsync(liste.Select(k => k.KindId).Concat(eintraege.SelectMany(g => g).Select(e => e.AutorId)).Distinct(), ausfuehrung.Heute, abbruch);
        string Name(Guid id) => namen.TryGetValue(id, out var p) ? p.Anzeigename : "?";
        return liste.Select(k => new Kinderschutzzeile(k.Id, k.KindId, Name(k.KindId), namen.TryGetValue(k.KindId, out var p) ? p.Klasse : null, k.Schritt, k.Einschaetzung,
            k.Fachkraft, k.AngelegtAm, k.AbgeschlossenAm,
            eintraege[k.Id].Select(e => new Protokollzeile(e.Zeitpunkt, e.Schritt.Anzeigetext(), Name(e.AutorId), Von(e.Text))).ToList())).ToList();
    }

    /// <summary>Kinder für Meldung oder Fall suchen (fehlertolerant); nur, wer melden darf.</summary>
    public async Task<IReadOnlyList<Personenkurz>> KinderSuchenAsync(string text, CancellationToken abbruch = default)
    {
        if (!(await rechte.PruefenAsync(Taetigkeit.Erfassen, Datenkategorie.Kinderschutz, Schulbereich, abbruch)).Erlaubt)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Beratung, Schulbereich, abbruch);
        }

        return await verzeichnis.SuchenAsync(ausfuehrung.Schule, text, ausfuehrung.Heute, [Domain.Personen.Zugehoerigkeitsart.Schueler], 20, abbruch);
    }
}

/// <summary>Ablaufregel des Kinderschutzvorgangs (FA-704) – deterministisch und einzeln prüfbar.</summary>
public static class Kinderschutzregel
{
    public const int MindestlaengeBegruendung = 20;

    /// <summary>Fehlertext oder <c>null</c>, wenn der Schritt zulässig ist.</summary>
    public static string? Pruefen(Kinderschutzschritt aktuell, Kinderschutzschritt neu, string? text, Gefaehrdungsstufe? einschaetzung, string? fachkraft, bool abgeschlossen)
    {
        if (abgeschlossen)
        {
            return "Der Vorgang ist abgeschlossen.";
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return "Bitte festhalten, was in diesem Schritt geschehen ist.";
        }

        if (neu == Kinderschutzschritt.Anhaltspunkte)
        {
            return null;
        }

        if (neu <= aktuell)
        {
            return $"Der Vorgang steht schon bei „{aktuell.Anzeigetext()}“. Weitere Anhaltspunkte lassen sich jederzeit ergänzen.";
        }

        if ((int)neu - (int)aktuell > 1 && text.Trim().Length < MindestlaengeBegruendung)
        {
            return "Wer Schritte überspringt, muss das begründen (zum Beispiel: Ein Elterngespräch würde das Kind gefährden).";
        }

        if (neu == Kinderschutzschritt.Gefaehrdungseinschaetzung && (einschaetzung is null || string.IsNullOrWhiteSpace(fachkraft)))
        {
            return "Zur Gefährdungseinschätzung gehören die Einschätzung und die beteiligte insoweit erfahrene Fachkraft (Stelle).";
        }

        if (neu == Kinderschutzschritt.Jugendamt && aktuell < Kinderschutzschritt.Gefaehrdungseinschaetzung && einschaetzung is not Gefaehrdungsstufe.Akut)
        {
            return "Das Jugendamt wird nach der Gefährdungseinschätzung informiert – ohne sie nur bei akuter Gefährdung.";
        }

        return null;
    }
}
