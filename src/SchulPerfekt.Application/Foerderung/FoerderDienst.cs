using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Application.Foerderung;

public sealed record Zielansicht(Guid Id, string Bereich, string Ziel, string Massnahmen, Guid VerantwortlichId, string Verantwortlich, Zielstatus Status, string? Auswertung);

public sealed record Beteiligungsansicht(Beteiligungsart Art, string Person, string? Text, DateTimeOffset Zeitpunkt);

public sealed record Foerderplanansicht(Guid Id, Guid PersonId, string Kind, string Anlass, string Ausgangslage, DateOnly Evaluation, IReadOnlyList<Zielansicht> Ziele,
    IReadOnlyList<Beteiligungsansicht> Beteiligung, bool EvaluationFaellig);

public sealed record Nachteilsausgleichansicht(Nachteilsausgleichsart Art, int ZeitzugabeProzent, string Beschreibung, DateOnly Von, DateOnly? Bis);

public sealed record Notizansicht(Guid Id, string Autor, Vertraulichkeit Sichtbarkeit, string Text, DateTimeOffset Zeitpunkt, bool Eigene);

/// <summary>
/// Förderung (Modul 7, Fahrplan I8): Förderpläne mit Zielen, Maßnahmen, Verantwortlichen, Evaluationsdatum, Versionen und Beteiligung der Eltern
/// (FA-701), pädagogische Notizen mit Vertraulichkeitsstufe (FA-703). Eltern sehen den Förderplan ihres Kindes und bestätigen die Kenntnisnahme;
/// Notizen sehen sie nie.
/// </summary>
public sealed class FoerderDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Personenverzeichnis verzeichnis,
    ISchluesseldienst schluessel, AufgabenDienst aufgaben, Dokumentdienst dokumente)
{
    private async Task<(Gegenstandsbereich Bereich, Guid Klasse)> KindAsync(Guid kind, CancellationToken abbruch)
    {
        var klasse = (await verzeichnis.KlassenAsync([kind], ausfuehrung.Heute, abbruch)).GetValueOrDefault(kind).Id;
        return (new Gegenstandsbereich(ausfuehrung.Schule, klasse == Guid.Empty ? null : [klasse], kind), klasse);
    }

    public async Task<Guid> PlanAnlegenAsync(Guid kind, string anlass, string ausgangslage, DateOnly evaluation, CancellationToken abbruch = default)
    {
        var (bereich, _) = await KindAsync(kind, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Foerderung, bereich, abbruch);
        if (string.IsNullOrWhiteSpace(anlass) || evaluation <= ausfuehrung.Heute)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte Anlass und ein Evaluationsdatum in der Zukunft angeben.");
        }

        var v = vorgaenge.Neu("Förderplan angelegt");
        vorgaenge.Bezug(v, "Person", kind);
        var plan = new Foerderplan { SchuleId = ausfuehrung.Schule, PersonId = kind };
        db.Add(plan);
        db.Add(Zeitachse.Erfassen(new Foerderplanstand { FoerderplanId = plan.Id, Anlass = anlass.Trim(), Ausgangslage = ausgangslage.Trim(), Evaluation = evaluation },
            ausfuehrung.Heute, null, v));
        await db.SaveChangesAsync(abbruch);
        return plan.Id;
    }

    private async Task<Foerderplan> PlanAsync(Guid id, Taetigkeit taetigkeit, CancellationToken abbruch)
    {
        var p = await db.Q<Foerderplan>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Förderplan gibt es nicht.");
        await rechte.SicherstellenAsync(taetigkeit, Datenkategorie.Foerderung, (await KindAsync(p.PersonId, abbruch)).Bereich, abbruch);
        return p;
    }

    /// <summary>Ziel hinzufügen (ohne <paramref name="zielId"/>) oder ab heute ändern bzw. auswerten.</summary>
    public async Task<Guid> ZielSetzenAsync(Guid planId, Guid? zielId, string bereich, string ziel, string massnahmen, Guid verantwortlich, Zielstatus status,
        string? auswertung, CancellationToken abbruch = default)
    {
        var p = await PlanAsync(planId, zielId is null ? Taetigkeit.Erfassen : Taetigkeit.Aendern, abbruch);
        if (string.IsNullOrWhiteSpace(ziel) || string.IsNullOrWhiteSpace(massnahmen))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Ein Ziel braucht eine Beschreibung und mindestens eine Maßnahme.");
        }

        if (status != Zielstatus.InArbeit && string.IsNullOrWhiteSpace(auswertung))
        {
            throw new FachlicherFehler("AUSWERTUNG_FEHLT", "Wer ein Ziel als erreicht oder nicht erreicht einträgt, beschreibt kurz, woran man das sieht.");
        }

        var v = vorgaenge.Neu(zielId is null ? "Förderziel angelegt" : "Förderziel geändert");
        vorgaenge.Bezug(v, "Person", p.PersonId);
        var id = zielId ?? Ids.Neu();
        if (zielId is null)
        {
            db.Add(new Foerderziel { Id = id, FoerderplanId = p.Id });
        }

        var bisher = await db.Q<Foerderzielstand>().Where(s => s.FoerderzielId == id).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(bisher, new Foerderzielstand
        {
            FoerderzielId = id, Bereich = bereich.Trim(), Ziel = ziel.Trim(), Massnahmen = massnahmen.Trim(), VerantwortlichId = verantwortlich, Status = status,
            Auswertung = string.IsNullOrWhiteSpace(auswertung) ? null : auswertung.Trim(),
        }, ausfuehrung.Heute, null, v, bisher.Count == 0 ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
        return id;
    }

    /// <summary>Elterngespräch bzw. Stellungnahme vermerken (Schule) oder Kenntnisnahme durch Sorgeberechtigte (App).</summary>
    public async Task BeteiligenAsync(Guid planId, Beteiligungsart art, string? text, CancellationToken abbruch = default)
    {
        var p = await PlanAsync(planId, Taetigkeit.Erfassen, abbruch);
        var v = vorgaenge.Neu($"Förderplan: {art.Anzeigetext()}");
        vorgaenge.Bezug(v, "Person", p.PersonId);
        db.Add(new Foerderplanbeteiligung
        {
            FoerderplanId = p.Id, PersonId = ausfuehrung.Person, Art = art, Text = string.IsNullOrWhiteSpace(text) ? null : text.Trim(), Zeitpunkt = ausfuehrung.Jetzt,
            VorgangId = v.Id,
        });
        await db.SaveChangesAsync(abbruch);
    }

    public async Task<IReadOnlyList<Foerderplanansicht>> FuerKindAsync(Guid kind, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Foerderung, (await KindAsync(kind, abbruch)).Bereich, abbruch);
        var heute = ausfuehrung.Heute;
        var plaene = await (from p in db.Q<Foerderplan>().Where(p => p.PersonId == kind)
                            join s in db.Gueltig<Foerderplanstand>(heute) on p.Id equals s.FoerderplanId
                            select new { p.Id, s }).ToListAsync(abbruch);
        var ids = plaene.Select(p => p.Id).ToList();
        var ziele = await (from z in db.Q<Foerderziel>().Where(z => ids.Contains(z.FoerderplanId))
                           join s in db.Gueltig<Foerderzielstand>(heute) on z.Id equals s.FoerderzielId
                           select new { z.Id, z.FoerderplanId, s }).ToListAsync(abbruch);
        var beteiligung = await db.Q<Foerderplanbeteiligung>().Where(b => ids.Contains(b.FoerderplanId)).OrderBy(b => b.Zeitpunkt).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(ziele.Select(z => z.s.VerantwortlichId).Concat(beteiligung.Select(b => b.PersonId)).Append(kind), heute, abbruch);
        return plaene.Select(p => new Foerderplanansicht(p.Id, kind, namen[kind].Anzeigename, p.s.Anlass, p.s.Ausgangslage, p.s.Evaluation,
            ziele.Where(z => z.FoerderplanId == p.Id).Select(z => new Zielansicht(z.Id, z.s.Bereich, z.s.Ziel, z.s.Massnahmen, z.s.VerantwortlichId,
                namen[z.s.VerantwortlichId].Anzeigename, z.s.Status, z.s.Auswertung)).ToList(),
            beteiligung.Where(b => b.FoerderplanId == p.Id).Select(b => new Beteiligungsansicht(b.Art, namen[b.PersonId].Anzeigename, b.Text, b.Zeitpunkt)).ToList(),
            p.s.Evaluation <= heute)).ToList();
    }

    /// <summary>Förderplan als versiegeltes Dokument (z. B. für das Elterngespräch oder den Schulwechsel).</summary>
    public async Task<string> DokumentAsync(Guid planId, CancellationToken abbruch = default)
    {
        var p = await PlanAsync(planId, Taetigkeit.Lesen, abbruch);
        var a = (await FuerKindAsync(p.PersonId, abbruch)).Single(x => x.Id == planId);
        var sb = new StringBuilder($"Förderplan für {a.Kind}\n\nAnlass: {a.Anlass}\nAusgangslage: {a.Ausgangslage}\nNächste Überprüfung: {a.Evaluation:dd.MM.yyyy}\n\n");
        foreach (var z in a.Ziele)
        {
            sb.AppendLine($"Ziel ({z.Bereich}): {z.Ziel}\nMaßnahmen: {z.Massnahmen}\nVerantwortlich: {z.Verantwortlich} · Stand: {z.Status.Anzeigetext()}{(z.Auswertung is { } w ? $" – {w}" : "")}\n");
        }

        var v = vorgaenge.Neu("Förderplan als Dokument");
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Foerderplan, "Foerderplan", planId, ausfuehrung.Heute, $"Förderplan {a.Kind}", sb.ToString(), abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return d.Pruefcode;
    }

    /// <summary>Zeitplaner: Evaluationsdatum erreicht → Aufgabe für die Klassenleitung (FA-701).</summary>
    public async Task<int> EvaluationPruefenAsync(Guid schule, CancellationToken abbruch = default)
    {
        var heute = ausfuehrung.Heute;
        var faellig = await (from p in db.Q<Foerderplan>().Where(p => p.SchuleId == schule)
                             join s in db.Gueltig<Foerderplanstand>(heute).Where(s => s.Evaluation <= heute) on p.Id equals s.FoerderplanId
                             select new { p.Id, p.PersonId, s.Evaluation }).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(faellig.Select(f => f.PersonId), heute, abbruch);
        var anzahl = 0;
        foreach (var f in faellig)
        {
            var klasse = (await verzeichnis.KlassenAsync([f.PersonId], heute, abbruch)).GetValueOrDefault(f.PersonId).Id;
            var v = vorgaenge.Neu("Förderplan zur Überprüfung fällig", Umkehrbarkeit.NurKorrigierbar, schuleId: schule);
            if (await aufgaben.AnlegenAsync(v, "FoerderplanEvaluation", $"Foerderplan:{f.Id:N}:{f.Evaluation:yyyyMMdd}", "Foerderplan", f.Id, Rolle.Klassenleitung,
                    klasse == Guid.Empty ? null : klasse, $"Förderplan von {namen[f.PersonId].Anzeigename} überprüfen", ausfuehrung.Jetzt.AddDays(7), $"personen/{f.PersonId}",
                    abbruch: abbruch) is not null)
            {
                anzahl++;
            }
        }

        return anzahl;
    }

    // ---------- Pädagogische Notizen (FA-703) ----------

    public async Task NotizAsync(Guid kind, Vertraulichkeit sichtbarkeit, string text, CancellationToken abbruch = default)
    {
        var (bereich, _) = await KindAsync(kind, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Foerderung, bereich, abbruch);
        if (await rechte.HatRolleAsync(Rolle.Sorgeberechtigt) && !await IstBeschaeftigtAsync(abbruch))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Pädagogische Notizen schreiben nur Beschäftigte der Schule.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Die Notiz ist leer.");
        }

        var v = vorgaenge.Neu("Pädagogische Notiz");
        vorgaenge.Bezug(v, "Person", kind);
        db.Add(new PaedagogischeNotiz
        {
            SchuleId = ausfuehrung.Schule, PersonId = kind, AutorId = ausfuehrung.Person, Sichtbarkeit = sichtbarkeit,
            Text = schluessel.Verschluesseln(Encoding.UTF8.GetBytes(text.Trim())), Zeitpunkt = ausfuehrung.Jetzt, VorgangId = v.Id,
        });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>
    /// Nachteilsausgleich setzen (FA-603): befristet über die Gültigkeit, je Art eine Version; Beschreibung verschlüsselt. Prüfungen zeigen
    /// nur die Zeitzugabe (FA-1511). Ohne <paramref name="bis"/> offen; mit Zeitzugabe 0 und leerer Beschreibung wird er ab <paramref name="von"/> beendet.
    /// </summary>
    public async Task NachteilsausgleichAsync(Guid kind, Nachteilsausgleichsart art, int zeitzugabeProzent, string beschreibung, DateOnly von, DateOnly? bis,
        CancellationToken abbruch = default)
    {
        var (bereich, _) = await KindAsync(kind, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Foerderung, bereich, abbruch);
        if (zeitzugabeProzent is < 0 or > 100)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Die Zeitzugabe liegt zwischen 0 und 100 Prozent.");
        }

        var beenden = zeitzugabeProzent == 0 && string.IsNullOrWhiteSpace(beschreibung);
        if (!beenden && string.IsNullOrWhiteSpace(beschreibung))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte kurz beschreiben, worin der Ausgleich besteht (z. B. „25 % mehr Zeit, eigener Raum“).");
        }

        var v = vorgaenge.Neu(beenden ? "Nachteilsausgleich beendet" : "Nachteilsausgleich gesetzt");
        vorgaenge.Bezug(v, "Person", kind);
        var bisher = await db.Q<Nachteilsausgleich>().Where(n => n.PersonId == kind && n.Art == art && n.ErsetztDurchId == null).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(bisher, beenden ? null : new Nachteilsausgleich
        {
            PersonId = kind, Art = art, ZeitzugabeProzent = art == Nachteilsausgleichsart.Zeit ? zeitzugabeProzent : 0,
            Beschreibung = schluessel.Verschluesseln(Encoding.UTF8.GetBytes(beschreibung.Trim())),
        }, von, beenden ? null : bis, v, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Geltende und künftige Nachteilsausgleiche eines Kindes (Lesen Förderung; Eltern sehen ihn über den Förderplan nicht).</summary>
    public async Task<IReadOnlyList<Nachteilsausgleichansicht>> NachteilsausgleicheAsync(Guid kind, CancellationToken abbruch = default)
    {
        var (bereich, _) = await KindAsync(kind, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Foerderung, bereich, abbruch);
        var heute = ausfuehrung.Heute;
        return (await db.Q<Nachteilsausgleich>().Where(n => n.PersonId == kind && n.ErsetztDurchId == null && (n.GueltigBis == null || n.GueltigBis > heute))
                .OrderBy(n => n.GueltigVon).ToListAsync(abbruch))
            .Select(n => new Nachteilsausgleichansicht(n.Art, n.ZeitzugabeProzent, Encoding.UTF8.GetString(schluessel.Entschluesseln(n.Beschreibung)), n.GueltigVon, n.GueltigBis))
            .ToList();
    }

    private async Task<bool> IstBeschaeftigtAsync(CancellationToken abbruch) =>
        (await rechte.EigeneRollenAsync(abbruch)).Any(r => r.Rolle is Rolle.Lehrkraft or Rolle.Paedagogik or Rolle.Schulleitung or Rolle.Sekretariat);

    /// <summary>Notizen, die die angemeldete Person sehen darf: eigene immer; sonst je Stufe nach Rolle. Eltern nie.</summary>
    public async Task<IReadOnlyList<Notizansicht>> NotizenAsync(Guid kind, CancellationToken abbruch = default)
    {
        var (bereich, klasse) = await KindAsync(kind, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Foerderung, bereich, abbruch);
        if (!await IstBeschaeftigtAsync(abbruch))
        {
            return [];
        }

        var rollen = await rechte.EigeneRollenAsync(abbruch);
        var klassenteam = rollen.Any(r => r.Rolle is Rolle.Klassenleitung or Rolle.Unterrichtend or Rolle.VertretungInStunde && r.Bereich.Contains(klasse));
        var plaene = await db.Q<Foerderplan>().Where(p => p.PersonId == kind).Select(p => p.Id).ToListAsync(abbruch);
        var foerderteam = klassenteam || rollen.Any(r => r.Rolle == Rolle.Paedagogik)
                          || await (from z in db.Q<Foerderziel>().Where(z => plaene.Contains(z.FoerderplanId))
                                    join s in db.Gueltig<Foerderzielstand>(ausfuehrung.Heute) on z.Id equals s.FoerderzielId
                                    where s.VerantwortlichId == ausfuehrung.Person
                                    select s).AnyAsync(abbruch);
        var leitung = rollen.Any(r => r.Rolle == Rolle.Schulleitung);
        bool Sieht(PaedagogischeNotiz n) => n.AutorId == ausfuehrung.Person || n.Sichtbarkeit switch
        {
            Vertraulichkeit.Klassenteam => klassenteam || leitung,
            Vertraulichkeit.Foerderteam => foerderteam || leitung,
            Vertraulichkeit.Schulleitung => leitung,
            _ => false,
        };
        var notizen = (await db.Q<PaedagogischeNotiz>().Where(n => n.PersonId == kind).OrderByDescending(n => n.Zeitpunkt).ToListAsync(abbruch)).Where(Sieht).ToList();
        var namen = await verzeichnis.KurzAsync(notizen.Select(n => n.AutorId), ausfuehrung.Heute, abbruch);
        return notizen.Select(n => new Notizansicht(n.Id, namen[n.AutorId].Anzeigename, n.Sichtbarkeit,
            Encoding.UTF8.GetString(schluessel.Entschluesseln(n.Text)), n.Zeitpunkt, n.AutorId == ausfuehrung.Person)).ToList();
    }
}
