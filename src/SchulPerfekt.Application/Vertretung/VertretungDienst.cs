using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Planung;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Planung;
using Haerte = SchulPerfekt.Domain.Planung.Haerte;

namespace SchulPerfekt.Application.Vertretung;

/// <summary>Meldet Planänderungen an Anzeigen in Echtzeit (Port; die Oberfläche setzt ihn mit SignalR um).</summary>
public interface IPlanmelder
{
    Task MeldenAsync(Guid schuleId, DateOnly tag);
}

/// <summary>Offener Fall mit Ursache (berechnet, nie gespeichert, FK-06).</summary>
public sealed record OffenerFall(Planstunde Stunde, string Ursache, bool WurdeUngueltig);

/// <summary>Abwesenheit in der Übersicht; die Art sehen nur berechtigte Rollen (F7).</summary>
public sealed record Abwesenheitszeile(Guid Id, Guid? PersonId, string Wer, string Zeitraum, string? Art, Abwesenheitsstatus Status);

/// <summary>Vorschlag eines Laufs für die Anzeige (Entwurf).</summary>
public sealed record Vorschlagszeile(Guid StundeninstanzId, Planstunde Stunde, Domain.Vertretung.Massnahmenart Art, Guid? PersonId, string? Kuerzel, string Begruendung, bool Geaendert);

/// <summary>Vertretungsplanung (FK-06): melden, offene Fälle, Vorschlag mit Begründungen, ändern, freigeben, Kenntnisnahme, Arbeitsauftrag.</summary>
public sealed class VertretungDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan, Personenverzeichnis verzeichnis,
    Schulregeln regeln, AufgabenDienst aufgaben, Postausgang postausgang, IEnumerable<IPlanmelder> melder)
{
    private Gegenstandsbereich Schule => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    // ---------- Abwesenheit melden (UC-401, UC-402) ----------

    /// <summary>Abwesenheit melden: Lehrkraft für sich selbst, Sekretariat/Vertretungsplanung/Schulleitung für andere.</summary>
    public async Task<Ergebnis<Guid>> MeldenAsync(Guid personId, Abwesenheitsart art, DateOnly von, DateOnly bis, int? abStunde, string? bemerkung, CancellationToken abbruch = default)
    {
        var selbst = personId == ausfuehrung.PersonId;
        if (!selbst)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.AbwesenheitsgrundBeschaeftigte, Schule, abbruch);
        }

        if (bis < von)
        {
            throw new FachlicherFehler("ZEITRAUM_UNGUELTIG", "„bis“ liegt vor „von“.");
        }

        // Doppelte Meldung (Grenzfall): überlappende Abwesenheit derselben Art → Zusammenführen statt Dublette.
        var bestehend = await (from a in db.Q<Abwesenheit>()
                               join z in db.Ueberschneidend<Abwesenheitszeitraum>(von, bis.AddDays(1)) on a.Id equals z.AbwesenheitId
                               where a.PersonId == personId && z.Art == art
                               select new { a.Id, z }).FirstOrDefaultAsync(abbruch);

        // Schon vollständig gemeldet (z. B. zweimal „Ich bin krank“): nichts ändern, freundlich bestätigen.
        if (bestehend is not null && von >= bestehend.z.GueltigVon && bis.AddDays(1) <= (bestehend.z.GueltigBis ?? DateOnly.MaxValue))
        {
            var bis1 = bestehend.z.GueltigBis?.AddDays(-1);
            return new(bestehend.Id, NaechsteSchritte.Mit(
                $"{(selbst ? "Sie sind" : "Die Abwesenheit ist")} für diesen Zeitraum schon gemeldet ({bestehend.z.GueltigVon:dd.MM.}{(bis1 is { } b && b != bestehend.z.GueltigVon ? $"–{b:dd.MM.}" : "")}); es wurde nichts doppelt angelegt.",
                selbst ? new Folgeschritt("Krankmeldung verlängern", "app/abwesenheit", true) : new Folgeschritt("Vorschlag erzeugen", $"vertretung?tag={von:yyyy-MM-dd}", true)));
        }

        var v = vorgaenge.Neu(bestehend is null ? "Abwesenheit gemeldet" : "Abwesenheit zusammengeführt", Umkehrbarkeit.Umkehrbar,
            bestehend is null ? null : "überlappende Meldung derselben Art zusammengeführt");
        Guid id;
        if (bestehend is not null)
        {
            id = bestehend.Id;
            var neuVon = von < bestehend.z.GueltigVon ? von : bestehend.z.GueltigVon;
            var neuBis = bis.AddDays(1) > (bestehend.z.GueltigBis ?? DateOnly.MaxValue) ? bis.AddDays(1) : bestehend.z.GueltigBis!.Value;
            var alle = await db.Q<Abwesenheitszeitraum>().Where(z => z.AbwesenheitId == id).ToListAsync(abbruch);
            db.Anwenden(Zeitachse.Setzen(alle, new Abwesenheitszeitraum { AbwesenheitId = id, Art = art, AbStunde = bestehend.z.AbStunde, Bemerkung = bemerkung ?? bestehend.z.Bemerkung },
                neuVon, neuBis, v, Erfassungsart.Korrektur));
        }
        else
        {
            var a = new Abwesenheit { SchuleId = ausfuehrung.Schule, Betroffenenart = Betroffenenart.Person, PersonId = personId, GemeldetDurchId = v.Id };
            db.Add(a);
            id = a.Id;
            db.Add(Zeitachse.Erfassen(new Abwesenheitszeitraum { AbwesenheitId = a.Id, Art = art, AbStunde = abStunde, Bemerkung = bemerkung }, von, bis.AddDays(1), v));
            // R1: Krankmeldung gilt sofort; planbare Abwesenheiten wirken erst nach Genehmigung
            db.Add(new Abwesenheitsentscheidung { AbwesenheitId = a.Id, Status = art == Abwesenheitsart.Krank ? Abwesenheitsstatus.Genehmigt : Abwesenheitsstatus.Gemeldet, VorgangId = v.Id });
        }

        vorgaenge.Bezug(v, "Abwesenheit", id);
        vorgaenge.Ereignis(v, Ereignisarten.BeschaeftigtenabwesenheitGemeldet, "Abwesenheit", id, von);
        await db.SaveChangesAsync(abbruch);
        var folge = selbst
            ? NaechsteSchritte.Mit(art == Abwesenheitsart.Krank ? "Gute Besserung – Ihre Krankmeldung ist da." : "Antrag gestellt; die Schulleitung entscheidet.",
                new Folgeschritt("Arbeitsaufträge hinterlegen", "app/arbeitsauftraege", true), new Folgeschritt("Krankmeldung verlängern", "app/abwesenheit"))
            : NaechsteSchritte.Mit("Abwesenheit erfasst.", new Folgeschritt("Vorschlag erzeugen", $"vertretung?tag={von:yyyy-MM-dd}", true));
        return new(id, folge);
    }

    /// <summary>Früher gesund oder verlängert: Korrektur des Zeitraums (Grenzfall „Früher gesund“).</summary>
    public async Task<NaechsteSchritte> ZeitraumKorrigierenAsync(Guid abwesenheitId, DateOnly bisEinschliesslich, CancellationToken abbruch = default)
    {
        var a = await db.Q<Abwesenheit>().SingleAsync(x => x.Id == abwesenheitId, abbruch);
        if (a.PersonId != ausfuehrung.PersonId)
        {
            await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.AbwesenheitsgrundBeschaeftigte, Schule, abbruch);
        }

        var alle = await db.Q<Abwesenheitszeitraum>().Where(z => z.AbwesenheitId == abwesenheitId).ToListAsync(abbruch);
        var aktuell = alle.Single(z => z.IstAktuell);
        var v = vorgaenge.Neu("Abwesenheitszeitraum korrigiert", Umkehrbarkeit.Umkehrbar, $"bis {bisEinschliesslich:dd.MM.yyyy}");
        db.Anwenden(Zeitachse.Setzen(alle, new Abwesenheitszeitraum { AbwesenheitId = abwesenheitId, Art = aktuell.Art, AbStunde = aktuell.AbStunde, Bemerkung = aktuell.Bemerkung },
            aktuell.GueltigVon, bisEinschliesslich.AddDays(1), v, Erfassungsart.Korrektur));
        vorgaenge.Ereignis(v, Ereignisarten.BeschaeftigtenabwesenheitGemeldet, "Abwesenheit", abwesenheitId, aktuell.GueltigVon);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Abwesenheit endet jetzt am {bisEinschliesslich:dd.MM.yyyy}. Überflüssige Vertretungen werden im nächsten Vorschlag zurückgegeben.",
            new Folgeschritt("Vertretung neu planen", "vertretung", true));
    }

    /// <summary>Planbare Abwesenheit genehmigen oder ablehnen (UC-402; nur Schulleitung).</summary>
    public async Task<NaechsteSchritte> EntscheidenAsync(Guid abwesenheitId, bool genehmigt, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Planbare Abwesenheiten genehmigt die Schulleitung.", "Schulleitung");
        }

        var v = vorgaenge.Neu(genehmigt ? "Abwesenheit genehmigt" : "Abwesenheit abgelehnt");
        db.Add(new Abwesenheitsentscheidung { AbwesenheitId = abwesenheitId, Status = genehmigt ? Abwesenheitsstatus.Genehmigt : Abwesenheitsstatus.Abgelehnt, VorgangId = v.Id });
        vorgaenge.Ereignis(v, Ereignisarten.BeschaeftigtenabwesenheitGemeldet, "Abwesenheit", abwesenheitId);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit(genehmigt ? "Genehmigt; die Vertretung kann vorgeplant werden." : "Abgelehnt.", new Folgeschritt("Zur Vertretungsplanung", "vertretung", true));
    }

    /// <summary>Abwesenheiten am Tag; Art nur für berechtigte Rollen und die Person selbst, sonst „abwesend“ (F7).</summary>
    public async Task<IReadOnlyList<Abwesenheitszeile>> AbwesenheitenAsync(DateOnly tag, CancellationToken abbruch = default)
    {
        var darfArt = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.AbwesenheitsgrundBeschaeftigte, Schule, abbruch)).Erlaubt;
        var zeilen = await (from a in db.Q<Abwesenheit>().Where(a => a.SchuleId == ausfuehrung.Schule)
                            join z in db.Gueltig<Abwesenheitszeitraum>(tag) on a.Id equals z.AbwesenheitId
                            select new { a, z }).ToListAsync(abbruch);
        var ids = zeilen.Select(x => x.a.Id).ToList();
        var status = await db.Q<Abwesenheitsentscheidung>().Where(e => ids.Contains(e.AbwesenheitId)).Join(db.Q<Vorgang>(), e => e.VorgangId, v => v.Id, (e, v) => new { e.AbwesenheitId, e.Status, v.Zeitpunkt })
            .ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(zeilen.Where(x => x.a.PersonId != null).Select(x => x.a.PersonId!.Value), tag, abbruch);
        var kuerzel = await verzeichnis.KuerzelAsync(ausfuehrung.Schule, tag, abbruch);
        return zeilen.Select(x => new Abwesenheitszeile(x.a.Id, x.a.PersonId,
                x.a.PersonId is { } p ? $"{namen[p].Anzeigename} ({kuerzel.GetValueOrDefault(p)})" : "Lerngruppe/Raum",
                $"{x.z.GueltigVon:dd.MM.}{(x.z.AbStunde is { } ab ? $" ab {ab}. Std." : "")} – {x.z.LetzterTag:dd.MM.yyyy}",
                darfArt || x.a.PersonId == ausfuehrung.PersonId ? x.z.Art.ToString() : null,
                status.Where(s => s.AbwesenheitId == x.a.Id).OrderBy(s => s.Zeitpunkt).LastOrDefault()?.Status ?? Abwesenheitsstatus.Gemeldet))
            .ToList();
    }

    // ---------- Offene Fälle ----------

    private async Task<List<(Guid PersonId, Abwesenheitszeitraum Zeitraum)>> WirksameAbwesenheitenAsync(DateOnly tag, CancellationToken abbruch)
    {
        var zeilen = await (from a in db.Q<Abwesenheit>().Where(a => a.SchuleId == ausfuehrung.Schule && a.PersonId != null)
                            join z in db.Gueltig<Abwesenheitszeitraum>(tag) on a.Id equals z.AbwesenheitId
                            select new { a.Id, Person = a.PersonId!.Value, z }).ToListAsync(abbruch);
        var ids = zeilen.Select(z => z.Id).ToList();
        var entscheidungen = await db.Q<Abwesenheitsentscheidung>().Where(e => ids.Contains(e.AbwesenheitId))
            .Join(db.Q<Vorgang>(), e => e.VorgangId, v => v.Id, (e, v) => new { e.AbwesenheitId, e.Status, v.Zeitpunkt }).ToListAsync(abbruch);
        return zeilen.Where(z => entscheidungen.Where(e => e.AbwesenheitId == z.Id).OrderBy(e => e.Zeitpunkt).LastOrDefault()?.Status == Abwesenheitsstatus.Genehmigt)
            .Select(z => (z.Person, z.z)).ToList();
    }

    /// <summary>
    /// Offene Fälle: Stunden abwesender Lehrkräfte ohne gültige Maßnahme, plus Maßnahmen, die ungültig wurden (R6), ohne vergangene Stunden (R7).
    /// </summary>
    public async Task<IReadOnlyList<OffenerFall>> OffeneFaelleAsync(DateOnly tag, CancellationToken abbruch = default)
    {
        var stunden = await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch);
        var abwesend = await WirksameAbwesenheitenAsync(tag, abbruch);
        var jetzt = ausfuehrung.Jetzt;
        var faelle = new List<OffenerFall>();
        foreach (var s in stunden)
        {
            if (Schulzeit.AlsUtc(tag, s.Beginn) <= jetzt)
            {
                continue; // vergangene und laufende Stunden plant der Löser nicht (R7, UC-408)
            }

            var fehlend = s.Lehrkraefte.Where(l => abwesend.Any(a => a.PersonId == l && a.Zeitraum.BetrifftStunde(tag, s.Stunde))).ToList();
            if (s.Massnahme is null && fehlend.Count > 0 && fehlend.Count == s.Lehrkraefte.Count)
            {
                faelle.Add(new(s, "Lehrkraft abwesend", false));
            }
            else if (s.VertretungPersonId is { } v && abwesend.Any(a => a.PersonId == v && a.Zeitraum.BetrifftStunde(tag, s.Stunde)))
            {
                faelle.Add(new(s, "Vertretung wurde ungültig (Vertretungslehrkraft selbst abwesend)", true));
            }
        }

        return faelle;
    }

    // ---------- Vorschlag (UC-404) ----------

    /// <summary>Planungslauf für einen Tag: Regeln, Löser, Prüfer, Begründungen (FK-05 „Lauf“). Ergebnis ist ein Entwurf.</summary>
    public async Task<Ergebnis<Guid>> VorschlagErzeugenAsync(DateOnly tag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Vertretung, Schule, abbruch);
        var faelle = await OffeneFaelleAsync(tag, abbruch);
        if (faelle.Count == 0)
        {
            throw new FachlicherFehler("KEINE_FAELLE", $"Für {tag:dd.MM.yyyy} gibt es keine offenen Fälle.");
        }

        var (problem, regelversionen) = await ProblemAsync(tag, faelle.Select(f => f.Stunde).ToList(), abbruch);
        var vorschlag = Vertretungsloeser.Loesen(problem);
        var v = vorgaenge.Neu("Vertretungsvorschlag erzeugt", Umkehrbarkeit.Umkehrbar);
        var lauf = new Planungslauf
        {
            SchuleId = ausfuehrung.Schule, Aufgabe = Planungsaufgabe.Vertretung, Datum = tag, Wissenszeit = v.Zeitpunkt, Verfahren = vorschlag.Verfahren,
            Startwert = problem.Startwert, Dauer = vorschlag.Dauer, Zielwert = vorschlag.Zielwert, Status = Laufstatus.Gelaufen, VorgangId = v.Id,
        };
        db.Add(lauf);
        foreach (var r in regelversionen)
        {
            db.Add(new Laufregel { LaufId = lauf.Id, RegelversionId = r });
        }

        foreach (var e in vorschlag.Entscheidungen)
        {
            await plan.InstanzSicherstellenAsync(e.StundeninstanzId, tag, abbruch);
            db.Add(new Vorschlagsentscheidung { LaufId = lauf.Id, StundeninstanzId = e.StundeninstanzId, Art = Abbilden(e.Art), LehrkraftId = e.PersonId,
                Begruendung = e.Begruendung, GeaendertGegenueberFreigabe = e.GeaendertGegenueberFreigabe });
        }

        foreach (var x in vorschlag.Verletzungen)
        {
            db.Add(new Verletzung { LaufId = lauf.Id, PersonId = x.PersonId, Gewicht = (Gewichtsstufe)(int)x.Gewicht, Text = x.Text });
        }

        await db.SaveChangesAsync(abbruch);
        return new(lauf.Id, NaechsteSchritte.Mit($"Vorschlag für {faelle.Count} Fälle in {vorschlag.Dauer.TotalSeconds:0.0} s ({vorschlag.Verletzungen.Count} Verletzungen weicher Ziele).",
            new Folgeschritt("Prüfen und freigeben", $"vertretung?tag={tag:yyyy-MM-dd}&lauf={lauf.Id}", true)));
    }

    private static Domain.Vertretung.Massnahmenart Abbilden(Massnahmeart a) => a switch
    {
        Massnahmeart.Vertretung => Domain.Vertretung.Massnahmenart.Vertretung,
        Massnahmeart.Betreuung => Domain.Vertretung.Massnahmenart.Betreuung,
        Massnahmeart.Eva => Domain.Vertretung.Massnahmenart.Eva,
        _ => Domain.Vertretung.Massnahmenart.Entfall,
    };

    private static Massnahmeart? Zurueck(Domain.Vertretung.Massnahmenart? a) => a switch
    {
        Domain.Vertretung.Massnahmenart.Vertretung => Massnahmeart.Vertretung,
        Domain.Vertretung.Massnahmenart.Betreuung => Massnahmeart.Betreuung,
        Domain.Vertretung.Massnahmenart.Eva => Massnahmeart.Eva,
        Domain.Vertretung.Massnahmenart.Entfall => Massnahmeart.Entfall,
        _ => null,
    };

    /// <summary>Baut das Planungsproblem aus Stundenplan, Abwesenheiten, Lehrbefähigungen und aktiven Regeln (Modellfassung).</summary>
    private async Task<(Vertretungsproblem Problem, IReadOnlyList<Guid> Regelversionen)> ProblemAsync(DateOnly tag, IReadOnlyList<Planstunde> faelle, CancellationToken abbruch)
    {
        var schule = ausfuehrung.Schule;
        var alle = await plan.TagesplanAsync(schule, tag, abbruch);
        var abwesend = await WirksameAbwesenheitenAsync(tag, abbruch);
        var beschaeftigte = await db.Gueltig<Beschaeftigung>(tag).Where(b => b.SchuleId == schule
            && (b.Art == Beschaeftigungsart.Lehrkraft || b.Art == Beschaeftigungsart.PaedagogischeFachkraft || b.Art == Beschaeftigungsart.Ganztag)).ToListAsync(abbruch);
        var ids = beschaeftigte.Select(b => b.PersonId).ToList();
        var faecher = await (from l in db.Gueltig<Lehrbefaehigung>(tag).Where(l => ids.Contains(l.PersonId))
                             join f in db.Gueltig<Fachangaben>(tag) on l.FachId equals f.FachId select new { l.PersonId, f.Kuerzel }).ToListAsync(abbruch);
        var unterrichtet = await (from l in db.Gueltig<UnterrichtLehrkraft>(tag).Where(l => ids.Contains(l.PersonId))
                                  join g in db.Gueltig<UnterrichtLerngruppe>(tag) on l.UnterrichtId equals g.UnterrichtId select new { l.PersonId, g.LerngruppeId }).ToListAsync(abbruch);
        var leitungen = await db.Gueltig<Klassenleitung>(tag).Where(k => ids.Contains(k.PersonId)).ToListAsync(abbruch);
        var montag = tag.AddDays(-(((int)tag.DayOfWeek + 6) % 7));
        var vertretungenWoche = await (from m in db.Q<Massnahme>()
                                       join st in db.Q<Vertretungsplanstand>() on m.VertretungsplanstandId equals st.Id
                                       where st.SchuleId == schule && st.Status == Planstatus.Freigegeben && st.Datum >= montag && st.Datum < tag && m.LehrkraftId != null
                                       select new { st.Datum, st.Nummer, m.LehrkraftId }).ToListAsync(abbruch);
        var zaehler = vertretungenWoche.GroupBy(x => x.Datum).SelectMany(g => g.Where(x => x.Nummer == g.Max(y => y.Nummer))).GroupBy(x => x.LehrkraftId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
        var kandidaten = beschaeftigte.Select(b => new Kandidat(b.PersonId, b.Kuerzel, b.Art == Beschaeftigungsart.Lehrkraft,
            alle.Where(s => s.HaltendePersonen.Contains(b.PersonId) && !faelle.Any(f => f.StundeninstanzId == s.StundeninstanzId)).Select(s => (tag, s.Stunde)).ToHashSet(),
            abwesend.Where(a => a.PersonId == b.PersonId).SelectMany(a => Enumerable.Range(1, 8).Where(st => a.Zeitraum.BetrifftStunde(tag, st)).Select(st => (tag, st))).ToHashSet(),
            faecher.Where(f => f.PersonId == b.PersonId).Select(f => f.Kuerzel).ToHashSet(),
            unterrichtet.Where(u => u.PersonId == b.PersonId).Select(u => u.LerngruppeId).ToHashSet(),
            leitungen.Where(l => l.PersonId == b.PersonId).Select(l => l.KlasseId).ToHashSet(), b.Teilzeit, zaehler.GetValueOrDefault(b.PersonId))).ToList();

        var (regelwerte, versionen) = await AktiveRegelnAsync(tag, abbruch);
        var nieEntfall = await regeln.WertAsync(schule, Regelschluessel.NieEntfallBisJahrgang, tag, abbruch);
        if (!regelwerte.Any(r => r.Baustein == "VertretungsartVorrang"))
        {
            regelwerte.Add(new Regelwerte(Guid.Empty, "VertretungsartVorrang", Planung.Haerte.Hart, Gewicht.SehrHoch,
                new Dictionary<string, string> { ["bisJahrgang"] = nieEntfall.Wert }, nieEntfall.Begruendung));
        }

        foreach (var standard in new[] { "FachgleichBevorzugt", "LerngruppeKennt", "KlassenleitungBevorzugt", "TeilzeitSchonen", "Stabilitaet" })
        {
            if (!regelwerte.Any(r => r.Baustein == standard))
            {
                regelwerte.Add(new Regelwerte(Guid.Empty, standard, Planung.Haerte.Weich, Gewicht.Mittel, new Dictionary<string, string>(), "Schulregel (Standard)"));
            }
        }

        var fallListe = faelle.Select(s => new Fall(s.StundeninstanzId, tag, s.Stunde, s.Fach, s.Lerngruppen, s.Lerngruppentext, s.Jahrgang, s.Lehrkraefte.FirstOrDefault(),
            Zurueck(s.Massnahme), s.VertretungPersonId)).ToList();
        return (new Vertretungsproblem(fallListe, kandidaten, regelwerte, Startwert: tag.DayNumber, ZeitgrenzeSekunden: 30), versionen);
    }

    /// <summary>Aktive Regeln (angenommen oder abgeschwächt, FK-05 R2) für die Vertretung mit Gültigkeit zum Tag.</summary>
    public async Task<(List<Regelwerte> Regeln, List<Guid> Versionen)> AktiveRegelnAsync(DateOnly tag, CancellationToken abbruch = default)
    {
        var versionen = await (from r in db.Q<Regel>().Where(r => r.SchuleId == ausfuehrung.Schule)
                               join v in db.Gueltig<Regelversion>(tag) on r.Id equals v.RegelId
                               where (v.Status == Regelstatus.Angenommen || v.Status == Regelstatus.Abgeschwaecht) && v.Aufgabe == Planungsaufgabe.Vertretung
                               select v).ToListAsync(abbruch);
        var vids = versionen.Select(v => v.Id).ToList();
        var parameter = await db.Q<Regelparameter>().Where(p => vids.Contains(p.RegelversionId)).ToListAsync(abbruch);
        return (versionen.Select(v => new Regelwerte(v.RegelId, v.Baustein, v.Haerte == Haerte.Hart ? Planung.Haerte.Hart : Planung.Haerte.Weich, (Gewicht)(int)v.Gewicht,
            parameter.Where(p => p.RegelversionId == v.Id).ToDictionary(p => p.Name, p => p.Wert), v.QuelleText, v.Vertraulich)).ToList(), vids);
    }

    /// <summary>Vorschlag eines Laufs mit Stunden (Entwurf, ggf. mit Änderungen der planenden Person).</summary>
    public async Task<IReadOnlyList<Vorschlagszeile>> VorschlagAsync(Guid laufId, CancellationToken abbruch = default)
    {
        var lauf = await db.Q<Planungslauf>().SingleAsync(l => l.Id == laufId, abbruch);
        var stunden = (await plan.TagesplanAsync(lauf.SchuleId, lauf.Datum, abbruch)).ToDictionary(s => s.StundeninstanzId);
        var kuerzel = await verzeichnis.KuerzelAsync(lauf.SchuleId, lauf.Datum, abbruch);
        var entscheidungen = await db.Q<Vorschlagsentscheidung>().Where(e => e.LaufId == laufId).ToListAsync(abbruch);
        return entscheidungen.Where(e => stunden.ContainsKey(e.StundeninstanzId))
            .Select(e => new Vorschlagszeile(e.StundeninstanzId, stunden[e.StundeninstanzId], e.Art, e.LehrkraftId, e.LehrkraftId is { } l ? kuerzel.GetValueOrDefault(l) : null,
                e.Begruendung, e.GeaendertGegenueberFreigabe))
            .OrderBy(z => z.Stunde.Stunde).ThenBy(z => z.Stunde.Lerngruppentext, StringComparer.Ordinal).ToList();
    }

    /// <summary>Kandidaten für einen Fall mit sofortigen Prüferfolgen („frei, fachfremd, 3. Vertretung diese Woche“); harte Verstöße gesperrt mit Grund.</summary>
    public async Task<IReadOnlyList<(Guid? PersonId, string Text, Freigabe Freigabe, Domain.Vertretung.Massnahmenart Art)>> KandidatenAsync(Guid laufId, Guid stundeninstanzId,
        CancellationToken abbruch = default)
    {
        var lauf = await db.Q<Planungslauf>().SingleAsync(l => l.Id == laufId, abbruch);
        var stunde = (await plan.TagesplanAsync(lauf.SchuleId, lauf.Datum, abbruch)).Single(s => s.StundeninstanzId == stundeninstanzId);
        var andere = await db.Q<Vorschlagsentscheidung>().Where(e => e.LaufId == laufId && e.StundeninstanzId != stundeninstanzId && e.LehrkraftId != null).ToListAsync(abbruch);
        var alleStunden = (await plan.TagesplanAsync(lauf.SchuleId, lauf.Datum, abbruch)).ToDictionary(s => s.StundeninstanzId);
        var (problem, _) = await ProblemAsync(lauf.Datum, [stunde], abbruch);
        var optionen = Vertretungsloeser.Optionen(problem.Faelle[0], problem);
        return optionen.OrderBy(o => o.Kosten).Select(o =>
        {
            var k = problem.Kandidaten.FirstOrDefault(x => x.PersonId == o.PersonId);
            var doppelt = o.PersonId is { } p && andere.Any(a => a.LehrkraftId == p && alleStunden.TryGetValue(a.StundeninstanzId, out var s) && s.Stunde == stunde.Stunde);
            var text = o.Art switch
            {
                Massnahmeart.Eva => "EVA",
                Massnahmeart.Entfall => "Entfall",
                _ => $"{k?.Kuerzel}: {string.Join(", ", o.Gruende)}",
            };
            var freigabe = !o.Zulaessig ? Freigabe.Nein("HART_VERLETZT", $"{k?.Kuerzel ?? o.Art.ToString()} ist nicht wählbar: {string.Join(", ", o.Gruende)}.")
                : doppelt ? Freigabe.Nein("DOPPELT", $"{k?.Kuerzel} ist im Vorschlag schon zur selben Zeit eingeplant.")
                : Freigabe.Ja;
            return (o.PersonId, text, freigabe, Abbilden(o.Art));
        }).ToList();
    }

    /// <summary>Planende ändern eine Zuordnung im Entwurf; harte Verstöße sind gesperrt (FK-06 Schritt 5).</summary>
    public async Task AendernAsync(Guid laufId, Guid stundeninstanzId, Domain.Vertretung.Massnahmenart art, Guid? personId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Vertretung, Schule, abbruch);
        var auswahl = (await KandidatenAsync(laufId, stundeninstanzId, abbruch)).FirstOrDefault(k => k.PersonId == personId && k.Art == art);
        if (auswahl.Text is null)
        {
            throw new FachlicherFehler("NICHT_WAEHLBAR", "Diese Auswahl gibt es für die Stunde nicht.");
        }

        auswahl.Freigabe.Sicherstellen();
        var e = await db.Q<Vorschlagsentscheidung>().SingleAsync(x => x.LaufId == laufId && x.StundeninstanzId == stundeninstanzId, abbruch);
        var neu = new Vorschlagsentscheidung { LaufId = laufId, StundeninstanzId = stundeninstanzId, Art = art, LehrkraftId = personId,
            Begruendung = $"von Hand geändert: {auswahl.Text}", GeaendertGegenueberFreigabe = true };
        db.Remove(e);
        db.Add(neu);
        vorgaenge.Neu("Vertretungsvorschlag geändert");
        await db.SaveChangesAsync(abbruch);
    }

    // ---------- Freigabe (UC-405) ----------

    public async Task<Freigabe> DarfFreigebenAsync(Guid laufId, CancellationToken abbruch = default)
    {
        var f = await rechte.PruefenAsync(Taetigkeit.Freigeben, Datenkategorie.Vertretung, Schule, abbruch);
        if (!f.Erlaubt)
        {
            return f;
        }

        if (!await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            var darf = await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.VertretungsplanungDarfFreigeben, ausfuehrung.Heute, abbruch);
            if (!darf.AlsJaNein)
            {
                return Freigabe.Nein("NUR_SCHULLEITUNG", $"Freigeben darf laut {darf.Begruendung} nur die Schulleitung.", "Schulleitung");
            }
        }

        var lauf = await db.Q<Planungslauf>().SingleAsync(l => l.Id == laufId, abbruch);
        var faelle = await OffeneFaelleAsync(lauf.Datum, abbruch);
        var belegt = await db.Q<Vorschlagsentscheidung>().Where(e => e.LaufId == laufId).Select(e => e.StundeninstanzId).ToListAsync(abbruch);
        var ohne = faelle.Count(f2 => !belegt.Contains(f2.Stunde.StundeninstanzId));
        return ohne > 0 ? Freigabe.Nein("FAELLE_OHNE_MASSNAHME", $"Freigeben nicht möglich: {ohne} Fälle ohne Maßnahme. Bitte einen neuen Vorschlag erzeugen.") : Freigabe.Ja;
    }

    /// <summary>
    /// Freigabe: neuer Vertretungsplanstand des Tages (bisherige gültige Maßnahmen + Vorschlag), Statistikschlüssel gespeichert (R10),
    /// Benachrichtigung nur an Personen mit Änderungen (FA-408) über den Postausgang (Schulsiegel), Ereignis und Echtzeit-Anzeige.
    /// </summary>
    public async Task<NaechsteSchritte> FreigebenAsync(Guid laufId, CancellationToken abbruch = default)
    {
        (await DarfFreigebenAsync(laufId, abbruch)).Sicherstellen();
        var lauf = await db.Q<Planungslauf>().SingleAsync(l => l.Id == laufId, abbruch);
        var tag = lauf.Datum;
        var v = vorgaenge.Neu("Vertretungsplan freigegeben", Umkehrbarkeit.NachAussenWirksam);
        var alt = await db.Q<Vertretungsplanstand>().Where(s => s.SchuleId == ausfuehrung.Schule && s.Datum == tag && s.Status == Planstatus.Freigegeben)
            .OrderByDescending(s => s.Nummer).FirstOrDefaultAsync(abbruch);
        var nummer = (await db.Q<Vertretungsplanstand>().Where(s => s.SchuleId == ausfuehrung.Schule && s.Datum == tag).MaxAsync(s => (int?)s.Nummer, abbruch) ?? 0) + 1;
        var stand = new Vertretungsplanstand { SchuleId = ausfuehrung.Schule, Datum = tag, Nummer = nummer, Status = Planstatus.Freigegeben, LaufId = laufId, ErstelltDurchId = v.Id, FreigegebenDurchId = v.Id };
        db.Add(stand);
        if (alt is not null)
        {
            alt.Status = Planstatus.Abgeloest;
        }

        var profil = await regeln.ProfilAsync(ausfuehrung.Schule, abbruch);
        var vorschlag = await db.Q<Vorschlagsentscheidung>().Where(e => e.LaufId == laufId).ToListAsync(abbruch);
        var bisher = alt is null ? [] : await db.Q<Massnahme>().Where(m => m.VertretungsplanstandId == alt.Id).ToListAsync(abbruch);
        var stunden = (await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch)).ToDictionary(s => s.StundeninstanzId);
        var kuerzel = await verzeichnis.KuerzelAsync(ausfuehrung.Schule, tag, abbruch);
        var betroffene = new HashSet<Guid>();
        foreach (var m in bisher.Where(m => !vorschlag.Any(e => e.StundeninstanzId == m.StundeninstanzId)))
        {
            db.Add(new Massnahme { VertretungsplanstandId = stand.Id, StundeninstanzId = m.StundeninstanzId, Art = m.Art, LehrkraftId = m.LehrkraftId, RaumId = m.RaumId,
                Begruendung = m.Begruendung, Statistikschluessel = m.Statistikschluessel, Hinweis = m.Hinweis });
        }

        foreach (var e in vorschlag)
        {
            await plan.InstanzSicherstellenAsync(e.StundeninstanzId, tag, abbruch);
            var s = stunden[e.StundeninstanzId];
            var hinweis = e.Art switch
            {
                Domain.Vertretung.Massnahmenart.Entfall => $"{s.FachName} entfällt",
                Domain.Vertretung.Massnahmenart.Eva => $"{s.FachName}: eigenverantwortliches Arbeiten",
                _ => $"Vertretung durch {kuerzel.GetValueOrDefault(e.LehrkraftId ?? Guid.Empty)}, Raum {s.Raum}",
            };
            db.Add(new Massnahme { VertretungsplanstandId = stand.Id, StundeninstanzId = e.StundeninstanzId, Art = e.Art, LehrkraftId = e.LehrkraftId, RaumId = s.RaumId,
                Begruendung = e.Begruendung, Statistikschluessel = profil.Massnahmenstatistik.FirstOrDefault(x => x.Schluessel == e.Art.ToString())?.Text ?? e.Art.ToString(), Hinweis = hinweis });
            var vorher = bisher.FirstOrDefault(m => m.StundeninstanzId == e.StundeninstanzId);
            if (vorher is null || vorher.LehrkraftId != e.LehrkraftId || vorher.Art != e.Art)
            {
                if (e.LehrkraftId is { } neu)
                {
                    betroffene.Add(neu);
                }

                if (vorher?.LehrkraftId is { } frueher)
                {
                    betroffene.Add(frueher);
                }
            }
        }

        // Benachrichtigung nur an Personen, deren Plan sich ändert (FA-408); Eltern und Schüler sehen nur die Änderung im Portal (R8).
        foreach (var p in betroffene)
        {
            var inhalt = $"Ihr Vertretungsplan für {tag:dddd, dd.MM.yyyy} hat sich geändert (Stand {nummer}). Bitte in der App ansehen und bestätigen.";
            var betreff = "Vertretungsplan geändert";
            await postausgang.SendenAsync(v, Ausgangskanal.Push, p, Pseudonym.Person(p), betreff, inhalt, null, null, abbruch);
        }

        vorgaenge.Bezug(v, "Vertretungsplanstand", stand.Id);
        vorgaenge.Ereignis(v, Ereignisarten.VertretungsplanFreigegeben, "Vertretungsplanstand", stand.Id, tag);
        await db.SaveChangesAsync(abbruch);
        foreach (var m in melder)
        {
            await m.MeldenAsync(ausfuehrung.Schule, tag);
        }

        var morgenNoch = (await WirksameAbwesenheitenAsync(tag.AddDays(1), abbruch)).Count > 0;
        return NaechsteSchritte.Mit($"Vertretungsplan {tag:dd.MM.} Stand {nummer} freigegeben; {betroffene.Count} Person(en) benachrichtigt.",
            new Folgeschritt(morgenNoch ? "Plan für morgen vorbereiten" : "Vertretungsplan ansehen", morgenNoch ? $"vertretung?tag={tag.AddDays(1):yyyy-MM-dd}" : $"vertretung?tag={tag:yyyy-MM-dd}", true),
            new Folgeschritt("Monitore ansehen", "monitore"));
    }

    /// <summary>Kenntnisnahme durch die Vertretungslehrkraft (ein Klick).</summary>
    public async Task KenntnisnehmenAsync(Guid massnahmeId, CancellationToken abbruch = default)
    {
        var m = await db.Q<Massnahme>().SingleAsync(x => x.Id == massnahmeId, abbruch);
        if (m.LehrkraftId != ausfuehrung.PersonId)
        {
            throw new FachlicherFehler("NICHT_EIGENE", "Bestätigen kann nur die eingeteilte Vertretungslehrkraft.");
        }

        if (!await db.Q<Vertretungskenntnisnahme>().AnyAsync(k => k.MassnahmeId == m.Id && k.PersonId == ausfuehrung.PersonId, abbruch))
        {
            var v = vorgaenge.Neu("Vertretung zur Kenntnis genommen");
            db.Add(new Vertretungskenntnisnahme { MassnahmeId = m.Id, PersonId = ausfuehrung.Person, Zeitpunkt = ausfuehrung.Jetzt });
            await aufgaben.AutomatischSchliessenAsync(v, Aufgabenregeln.VertretungOhneKenntnisnahme, m.Id, abbruch);
            await db.SaveChangesAsync(abbruch);
        }
    }

    /// <summary>Arbeitsauftrag der abwesenden Lehrkraft zu einer Stunde (UC-406).</summary>
    public async Task<NaechsteSchritte> ArbeitsauftragAsync(Guid stundeninstanzId, DateOnly tag, string text, CancellationToken abbruch = default)
    {
        var stunde = (await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch)).SingleOrDefault(s => s.StundeninstanzId == stundeninstanzId)
                     ?? throw new FachlicherFehler("STUNDE_UNBEKANNT", "Diese Stunde gibt es nicht.");
        if (!stunde.Lehrkraefte.Contains(ausfuehrung.Person) && !await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Vertretungsplanung))
        {
            throw new FachlicherFehler("NICHT_EIGENE", "Arbeitsaufträge hinterlegt die Lehrkraft der Stunde.");
        }

        await plan.InstanzSicherstellenAsync(stundeninstanzId, tag, abbruch);
        var v = vorgaenge.Neu("Arbeitsauftrag hinterlegt");
        db.Add(new Arbeitsauftrag { StundeninstanzId = stundeninstanzId, Text = text, VorgangId = v.Id });
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Arbeitsauftrag hinterlegt; die Vertretung sieht ihn beim Öffnen der Stunde.", new Folgeschritt("Nächste Stunde", "app/", true));
    }

    /// <summary>Erinnerung an fehlende Kenntnisnahmen (Zeitplaner, Schulregel 15 min vorher): Aufgabe an die Vertretungsplanung.</summary>
    public async Task<int> KenntnisnahmenPruefenAsync(CancellationToken abbruch = default)
    {
        var tag = ausfuehrung.Heute;
        var minuten = (await regeln.WertAsync(ausfuehrung.Schule, Regelschluessel.KenntnisnahmeMinuten, tag, abbruch)).AlsZahl;
        var stunden = (await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch)).Where(s => s.MassnahmeId is not null && s.VertretungPersonId is not null).ToList();
        var bestaetigt = await db.Q<Vertretungskenntnisnahme>().Select(k => k.MassnahmeId).ToListAsync(abbruch);
        var anzahl = 0;
        Vorgang? v = null;
        foreach (var s in stunden.Where(s => !bestaetigt.Contains(s.MassnahmeId!.Value)))
        {
            var beginn = Schulzeit.AlsUtc(tag, s.Beginn);
            if (beginn - ausfuehrung.Jetzt <= TimeSpan.FromMinutes(minuten) && beginn > ausfuehrung.Jetzt)
            {
                v ??= vorgaenge.Neu("Kenntnisnahme fehlt", Umkehrbarkeit.Umkehrbar);
                if (await aufgaben.AnlegenAsync(v, Aufgabenregeln.VertretungOhneKenntnisnahme, $"Kenntnisnahme:{s.MassnahmeId:N}", "Massnahme", s.MassnahmeId!.Value,
                        Rolle.Vertretungsplanung, null, $"Vertretung {s.Stunde}. Std. {s.Lerngruppentext} ({s.VertretungKuerzel}) noch nicht bestätigt", beginn, $"vertretung?tag={tag:yyyy-MM-dd}",
                        abbruch: abbruch) is not null)
                {
                    anzahl++;
                }
            }
        }

        return anzahl;
    }
}
