using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Application.Aufgaben;

/// <summary>Aufgabe mit berechnetem Status für die Anzeige.</summary>
public sealed record Aufgabenzeile(Aufgabe Aufgabe, Aufgabenstatus Status, bool Eskaliert, Guid? BearbeitendePersonId);

/// <summary>Automatik des Tages, gruppiert nach Regel (FA-2002 „Heute automatisch erledigt“).</summary>
public sealed record Automatikgruppe(string Regel, int Anzahl, IReadOnlyList<Vorgang> Vorgaenge);

/// <summary>Bekannte Aufgabenregeln in Phase 0–1 (FK-09 Tabelle „Aufgabenregeln“).</summary>
public static class Aufgabenregeln
{
    public const string UnerklaertesFehlen = "UnerklaertesFehlen";
    public const string Zugangsbrief = "Zugangsbrief";
    public const string Pflichtmerkmal = "Pflichtmerkmal";
    public const string RuecklaufOffen = "RuecklaufOffen";
    public const string EntschuldigungPruefen = "EntschuldigungPruefen";
    public const string BeurlaubungEntscheiden = "BeurlaubungEntscheiden";
    public const string WuenschePruefen = "WuenschePruefen";
    public const string VertretungOhneKenntnisnahme = "VertretungOhneKenntnisnahme";
    public const string KontaktaenderungUebernehmen = "KontaktaenderungUebernehmen";
    public const string EreignisGescheitert = "EreignisGescheitert";
    public const string KrankmeldungPruefen = "KrankmeldungPruefen";
    public const string BildschirmOhnePlan = "BildschirmOhnePlan";
    public const string Pruefauftrag = "Pruefauftrag";
    public const string Zurueckstellung = "Zurueckstellung";
}

/// <summary>
/// Aufgaben (FK-09): einmal je Anlass (Schlüssel), Korb aus Rolle und Bereich, automatisch schließen, Eskalation nach Frist.
/// </summary>
public sealed class AufgabenDienst(Datenbank db, Vorgaenge vorgaenge, Ausfuehrung ausfuehrung, Rechtepruefer rechte)
{
    /// <summary>Legt die Aufgabe an, wenn es für den Schlüssel noch keine gibt (Schlüssel gegen Doppelanlage).</summary>
    public async Task<Aufgabe?> AnlegenAsync(Vorgang vorgang, string regel, string schluessel, string bezugsart, Guid bezugId, Rolle korbRolle,
        Guid? korbBereichId, string titel, DateTimeOffset faelligkeit, string sprungziel, TimeSpan? eskalationNach = null, Guid? korbPersonId = null,
        CancellationToken abbruch = default)
    {
        var schule = vorgang.SchuleId ?? ausfuehrung.Schule;
        if (await db.Q<Aufgabe>().AnyAsync(a => a.SchuleId == schule && a.Schluessel == schluessel, abbruch)
            || db.ChangeTracker.Entries<Aufgabe>().Any(e => e.Entity.SchuleId == schule && e.Entity.Schluessel == schluessel))
        {
            return null;
        }

        var a = new Aufgabe
        {
            SchuleId = schule,
            Regel = regel,
            Schluessel = schluessel,
            Bezugsart = bezugsart,
            BezugId = bezugId,
            KorbRolle = korbRolle,
            KorbBereichId = korbBereichId,
            KorbPersonId = korbPersonId,
            Titel = titel,
            Faelligkeit = faelligkeit,
            EskalationAb = eskalationNach is { } e ? faelligkeit + e : null,
            Sprungziel = sprungziel,
            VorgangId = vorgang.Id,
        };
        db.Add(a);
        db.Add(new Aufgabenstatuswechsel { AufgabeId = a.Id, Status = Aufgabenstatus.Offen, VorgangId = vorgang.Id, Zeitpunkt = vorgang.Zeitpunkt });
        return a;
    }

    /// <summary>Schließt offene Aufgaben zu Regel und Bezug automatisch (R2, Automatikeintrag).</summary>
    public async Task<int> AutomatischSchliessenAsync(Vorgang vorgang, string regel, Guid bezugId, CancellationToken abbruch = default)
    {
        var offene = await OffeneAsync(db.Q<Aufgabe>().Where(a => a.Regel == regel && a.BezugId == bezugId), abbruch);
        foreach (var a in offene)
        {
            db.Add(new Aufgabenstatuswechsel { AufgabeId = a.Aufgabe.Id, Status = Aufgabenstatus.AutomatischGeschlossen, VorgangId = vorgang.Id, Zeitpunkt = vorgang.Zeitpunkt });
        }

        return offene.Count;
    }

    public async Task<NaechsteSchritte> ErledigenAsync(Guid aufgabeId, CancellationToken abbruch = default)
    {
        var a = await db.Q<Aufgabe>().SingleAsync(x => x.Id == aufgabeId, abbruch);
        (await DarfSehenAsync(a, abbruch)).Sicherstellen();
        var v = vorgaenge.Neu("Aufgabe erledigt", Umkehrbarkeit.Umkehrbar);
        vorgaenge.Bezug(v, "Aufgabe", a.Id);
        db.Add(new Aufgabenstatuswechsel { AufgabeId = a.Id, Status = Aufgabenstatus.Erledigt, BearbeitendePersonId = ausfuehrung.PersonId, VorgangId = v.Id, Zeitpunkt = v.Zeitpunkt });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Aufgabe erledigt.", new Folgeschritt("Nächste Aufgabe", "aufgaben", true));
    }

    public async Task UebernehmenAsync(Guid aufgabeId, CancellationToken abbruch = default)
    {
        var a = await db.Q<Aufgabe>().SingleAsync(x => x.Id == aufgabeId, abbruch);
        (await DarfSehenAsync(a, abbruch)).Sicherstellen();
        var v = vorgaenge.Neu("Aufgabe übernommen", Umkehrbarkeit.Umkehrbar);
        db.Add(new Aufgabenstatuswechsel { AufgabeId = a.Id, Status = Aufgabenstatus.InBearbeitung, BearbeitendePersonId = ausfuehrung.PersonId, VorgangId = v.Id, Zeitpunkt = v.Zeitpunkt });
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<List<Aufgabenzeile>> OffeneAsync(IQueryable<Aufgabe> menge, CancellationToken abbruch)
    {
        var aufgaben = await menge.ToListAsync(abbruch);
        var ids = aufgaben.Select(a => a.Id).ToList();
        var wechsel = await db.Q<Aufgabenstatuswechsel>().Where(w => ids.Contains(w.AufgabeId)).ToListAsync(abbruch);
        var jetzt = ausfuehrung.Jetzt;
        return aufgaben.Select(a =>
            {
                var letzter = wechsel.Where(w => w.AufgabeId == a.Id).OrderBy(w => w.Zeitpunkt).ThenBy(w => w.Id).LastOrDefault();
                var status = letzter?.Status ?? Aufgabenstatus.Offen;
                return new Aufgabenzeile(a, status, a.EskalationAb is { } e && e <= jetzt, letzter?.BearbeitendePersonId);
            })
            .Where(z => z.Status is Aufgabenstatus.Offen or Aufgabenstatus.InBearbeitung or Aufgabenstatus.Eskaliert)
            .ToList();
    }

    /// <summary>Darf die angemeldete Person die Aufgabe sehen? (R1: Rolle und Bereich des Korbs; Eskalation zusätzlich Schulleitung)</summary>
    public async Task<Freigabe> DarfSehenAsync(Aufgabe a, CancellationToken abbruch = default)
    {
        if (a.KorbPersonId is { } p)
        {
            return p == ausfuehrung.PersonId || await VertrittAsync(p, abbruch) ? Freigabe.Ja : Freigabe.Nein("NICHT_IM_KORB", "Diese Aufgabe gehört in einen persönlichen Korb.");
        }

        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var passt = rollen.Any(r => r.Rolle == a.KorbRolle && (a.KorbBereichId is null || r.Bereich.Contains(a.KorbBereichId.Value) || r.Bereichsart == Bereichsart.Schule))
                    || (a.EskalationAb is { } e && e <= ausfuehrung.Jetzt && rollen.Any(r => r.Rolle == Rolle.Schulleitung));
        return passt ? Freigabe.Ja : Freigabe.Nein("NICHT_IM_KORB", $"Diese Aufgabe liegt im Korb „{Berechtigungen.Text(a.KorbRolle)}“.", Berechtigungen.Text(a.KorbRolle));
    }

    private async Task<bool> VertrittAsync(Guid personId, CancellationToken abbruch) =>
        ausfuehrung.PersonId is { } ich && await db.Gueltig<Abwesenheitsvertretung>(ausfuehrung.Heute)
            .AnyAsync(v => v.PersonId == personId && v.VertretungPersonId == ich, abbruch);

    /// <summary>Alle offenen Aufgaben, die die angemeldete Person sehen darf (Körbe mit Zählern).</summary>
    public async Task<IReadOnlyList<Aufgabenzeile>> MeineAsync(CancellationToken abbruch = default)
    {
        var offene = await OffeneAsync(db.Q<Aufgabe>().Where(a => a.SchuleId == ausfuehrung.Schule), abbruch);
        var sichtbar = new List<Aufgabenzeile>();
        foreach (var z in offene)
        {
            if ((await DarfSehenAsync(z.Aufgabe, abbruch)).Erlaubt)
            {
                sichtbar.Add(z);
            }
        }

        return sichtbar.OrderByDescending(z => z.Eskaliert).ThenBy(z => z.Aufgabe.Faelligkeit).ToList();
    }

    /// <summary>„Heute automatisch erledigt“ (FA-2002): Automatik-Vorgänge des Tages gruppiert nach Regel.</summary>
    public async Task<IReadOnlyList<Automatikgruppe>> HeuteAutomatischAsync(CancellationToken abbruch = default)
    {
        var beginn = Schulzeit.AlsUtc(ausfuehrung.Heute, TimeOnly.MinValue);
        var liste = await db.Q<Vorgang>().Where(v => v.SchuleId == ausfuehrung.Schule && v.KontoId == null && v.Regel != null && v.Regel != "System"
                                                   && v.Zeitpunkt >= beginn && v.MachtRueckgaengigId == null)
            .OrderByDescending(v => v.Zeitpunkt).Take(500).ToListAsync(abbruch);
        return liste.GroupBy(v => v.Regel!).Select(g => new Automatikgruppe(g.Key, g.Count(), g.ToList())).OrderByDescending(g => g.Anzahl).ToList();
    }

    /// <summary>Eskalation nach Frist (Nachtlauf/Zeitplaner): zusätzlich im Korb der Schulleitung (Status bleibt sichtbar).</summary>
    public async Task<int> EskalierenAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        var faellige = await OffeneAsync(db.Q<Aufgabe>().Where(a => a.SchuleId == schuleId && a.EskalationAb != null && a.EskalationAb <= ausfuehrung.Jetzt), abbruch);
        var neu = faellige.Where(f => f.Status != Aufgabenstatus.Eskaliert).ToList();
        if (neu.Count == 0)
        {
            return 0;
        }

        var v = vorgaenge.Neu("Aufgaben eskaliert", Umkehrbarkeit.NurKorrigierbar, schuleId: schuleId);
        foreach (var f in neu)
        {
            db.Add(new Aufgabenstatuswechsel { AufgabeId = f.Aufgabe.Id, Status = Aufgabenstatus.Eskaliert, VorgangId = v.Id, Zeitpunkt = v.Zeitpunkt });
        }

        return neu.Count;
    }
}
