using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Ki;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Planung;

namespace SchulPerfekt.Application.Wuensche;

/// <summary>Regel für die Anzeige (Lehrkraft: eigene; Planung: alle, R8).</summary>
public sealed record Regelzeile(Guid RegelId, Guid VersionId, Guid? PersonId, string? Person, string Baustein, string Klartext, Haerte Haerte, Gewichtsstufe Gewicht, Regelstatus Status,
    string Quelle, bool KiVorschlag, IReadOnlyDictionary<string, string> Parameter);

/// <summary>
/// Wünsche und Regeln (FK-05 UC-403, FA-403): KI-Vorschlag oder Formular, Bestätigung durch die Lehrkraft, Annahme/Abschwächung/Verwerfen durch
/// die planende Rolle. Nur angenommene und abgeschwächte Regeln sind aktiv (R2).
/// </summary>
public sealed class WunschDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, KiDienst ki, Rechtepruefer rechte, AufgabenDienst aufgaben, Personenverzeichnis verzeichnis)
{
    /// <summary>Wunschtext übersetzen lassen; die Vorschläge werden als „vorgeschlagen (KI)“ gespeichert, bis die Lehrkraft bestätigt.</summary>
    public async Task<(KiErgebnis Ergebnis, Guid WunschId)> UebersetzenAsync(string text, CancellationToken abbruch = default)
    {
        var ergebnis = await ki.RestriktionUebersetzenAsync(ausfuehrung.Person, text, abbruch);
        var v = vorgaenge.Neu("Wunsch formuliert");
        var w = new Wunsch { SchuleId = ausfuehrung.Schule, PersonId = ausfuehrung.Person, Text = text, VorgangId = v.Id,
            NichtAbbildbar = ergebnis.NichtAbbildbar.Count > 0 ? string.Join(" | ", ergebnis.NichtAbbildbar.Select(n => $"{n.Text}: {n.Grund}")) : null };
        db.Add(w);
        foreach (var r in ergebnis.Regeln)
        {
            Anlegen(v, w.Id, ergebnis.AufrufId, r.Baustein, r.Parameter, r.Haerte == Planung.Haerte.Hart ? Haerte.Hart : Haerte.Weich, (Gewichtsstufe)(int)r.Gewicht,
                Regelstatus.Vorgeschlagen, Regelquelle.Wunsch, $"Wunsch vom {ausfuehrung.Heute:dd.MM.yyyy} (KI-Vorschlag)", r.Klartext);
        }

        await db.SaveChangesAsync(abbruch);
        return (ergebnis, w.Id);
    }

    /// <summary>Regel ohne KI aus dem Katalog anlegen (R7). Lehrkräfte legen eigene Wünsche an (weich), die Schulleitung auch Schulregeln.</summary>
    public async Task<Guid> FormularAsync(string baustein, IReadOnlyDictionary<string, string> parameter, Haerte haerte, Gewichtsstufe gewicht, CancellationToken abbruch = default)
    {
        var b = Planung.Bausteinkatalog.Finden(baustein) ?? throw new FachlicherFehler("BAUSTEIN_UNBEKANNT", $"Baustein „{baustein}“ gibt es nicht.");
        var schulregel = !b.PersonBezogen;
        if (schulregel && !await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Schulregeln pflegt die Schulleitung (FK-05 „Rollen und Rechte“).", "Schulleitung");
        }

        if (b.PersonBezogen && parameter.GetValueOrDefault("person") != ausfuehrung.Person.ToString() && !await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Vertretungsplanung))
        {
            throw new FachlicherFehler("NICHT_EIGENE", "Lehrkräfte formulieren nur eigene Wünsche.");
        }

        if (haerte == Haerte.Hart && b.PersonBezogen && !await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("HART_NUR_SL", "Wünsche sind weich; hart werden sie nur mit Bestätigung der Schulleitung (FK-05 R3).", "Schulleitung");
        }

        if (schulregel && b.Stundenplan)
        {
            // Schulregeln für den Stundenplan deterministisch prüfen (Fach oder Fächergruppe, Stunden im Raster, Raummerkmal vorhanden)
            var tag = ausfuehrung.Heute;
            var schule = ausfuehrung.Schule;
            var faecher = await db.Gueltig<Domain.Stundenplan.Fachangaben>(tag).Join(db.Q<Domain.Stundenplan.Fach>().Where(f => f.SchuleId == schule), a => a.FachId, f => f.Id,
                (a, f) => a.Kuerzel).ToListAsync(abbruch);
            var gruppen = await db.Gueltig<Domain.Stundenplan.Faechergruppenangaben>(tag)
                .Join(db.Q<Domain.Stundenplan.Faechergruppe>().Where(g => g.SchuleId == schule), n => n.FaechergruppeId, g => g.Id, (n, g) => n.Name).ToListAsync(abbruch);
            var merkmale = await db.Gueltig<Domain.Stundenplan.Raummerkmal>(tag)
                .Join(db.Q<Domain.Stundenplan.Raum>().Where(r => r.SchuleId == schule), m => m.RaumId, r => r.Id, (m, r) => m.Merkmal).Distinct().ToListAsync(abbruch);
            var p = Planung.Bausteinkatalog.Pruefen(baustein, parameter, faecher.ToHashSet(), 12, new HashSet<Guid>(), gruppen.ToHashSet(), merkmale.ToHashSet());
            if (!p.Gueltig)
            {
                throw new FachlicherFehler("REGEL_UNGUELTIG", p.Fehler ?? "Die Regel passt nicht zum Katalog.");
            }
        }

        var v = vorgaenge.Neu("Regel aus Formular angelegt");
        var id = Anlegen(v, null, null, baustein, parameter, haerte, gewicht, schulregel ? Regelstatus.Angenommen : Regelstatus.Bestaetigt,
            schulregel ? Regelquelle.Schulregel : Regelquelle.Wunsch, schulregel ? "Schulregel" : $"Wunsch vom {ausfuehrung.Heute:dd.MM.yyyy}",
            Planung.Bausteinkatalog.Klartext(baustein, parameter, haerte == Haerte.Hart ? Planung.Haerte.Hart : Planung.Haerte.Weich));
        if (!schulregel)
        {
            await NeueWuenscheAufgabeAsync(v, abbruch);
        }

        await db.SaveChangesAsync(abbruch);
        return id;
    }

    private Guid Anlegen(Vorgang v, Guid? wunschId, Guid? kiAufrufId, string baustein, IReadOnlyDictionary<string, string> parameter, Haerte haerte, Gewichtsstufe gewicht,
        Regelstatus status, Regelquelle quelle, string quelleText, string klartext)
    {
        var regel = new Regel { SchuleId = ausfuehrung.Schule, PersonId = Guid.TryParse(parameter.GetValueOrDefault("person"), out var p) ? p : null, WunschId = wunschId, KiAufrufId = kiAufrufId };
        db.Add(regel);
        var version = Zeitachse.Erfassen(new Regelversion { RegelId = regel.Id, Baustein = baustein, Haerte = haerte, Gewicht = gewicht, Status = status, Quelle = quelle,
            QuelleText = quelleText, Aufgabe = Aufgabe(baustein), Klartext = klartext }, ausfuehrung.Heute, null, v);
        db.Add(version);
        foreach (var (name, wert) in parameter)
        {
            db.Add(new Regelparameter { RegelversionId = version.Id, Name = name, Wert = wert });
        }

        return regel.Id;
    }

    /// <summary>Planungsaufgabe aus dem Baustein: was auch die Vertretung betrifft, zählt dort; reine Stundenplanregeln als Stundenplan.</summary>
    private static Planungsaufgabe Aufgabe(string baustein) => Planung.Bausteinkatalog.Finden(baustein) switch
    {
        { Vertretung: true } => Planungsaufgabe.Vertretung,
        { Stundenplan: true } => Planungsaufgabe.Stundenplan,
        { Klassenbildung: true } => Planungsaufgabe.Klassenbildung,
        _ => Planungsaufgabe.Vertretung,
    };

    private Task NeueWuenscheAufgabeAsync(Vorgang v, CancellationToken abbruch) =>
        aufgaben.AnlegenAsync(v, Aufgabenregeln.WuenschePruefen, $"Wuensche:{ausfuehrung.Heute:yyyy-MM-dd}", "Schule", ausfuehrung.Schule, Rolle.Vertretungsplanung, null,
            "Neue Wünsche prüfen", ausfuehrung.Jetzt.AddDays(7), "planung", abbruch: abbruch);

    /// <summary>Neue Version mit geändertem Status (und ggf. Härte/Gewicht), Parameter bleiben.</summary>
    private async Task StatusSetzenAsync(Guid regelId, Regelstatus status, Haerte? haerte, Gewichtsstufe? gewicht, string vorgangsart, string? grund, CancellationToken abbruch)
    {
        var alle = await db.Q<Regelversion>().Where(r => r.RegelId == regelId).ToListAsync(abbruch);
        var aktuell = alle.Single(r => r.IstAktuell && r.GiltAm(ausfuehrung.Heute));
        var parameter = await db.Q<Regelparameter>().Where(p => p.RegelversionId == aktuell.Id).ToListAsync(abbruch);
        var v = vorgaenge.Neu(vorgangsart, Umkehrbarkeit.Umkehrbar, grund);
        var neu = new Regelversion { RegelId = regelId, Baustein = aktuell.Baustein, Haerte = haerte ?? aktuell.Haerte, Gewicht = gewicht ?? aktuell.Gewicht, Status = status,
            Quelle = aktuell.Quelle, QuelleText = aktuell.QuelleText, Aufgabe = aktuell.Aufgabe, Klartext = aktuell.Klartext, Vertraulich = aktuell.Vertraulich };
        db.Anwenden(Zeitachse.Setzen(alle, neu, ausfuehrung.Heute, null, v, Erfassungsart.AenderungAbDatum));
        foreach (var p in parameter)
        {
            db.Add(new Regelparameter { RegelversionId = neu.Id, Name = p.Name, Wert = p.Wert });
        }

        if (status == Regelstatus.Bestaetigt)
        {
            await NeueWuenscheAufgabeAsync(v, abbruch);
            vorgaenge.Ereignis(v, Ereignisarten.RegelBestaetigt, "Regel", regelId);
        }
    }

    /// <summary>Lehrkraft bestätigt oder verwirft ihren KI-Vorschlag (UC-403 Schritt 4).</summary>
    public async Task BestaetigenAsync(Guid regelId, bool bestaetigen, Gewichtsstufe? gewicht, CancellationToken abbruch = default)
    {
        var regel = await db.Q<Regel>().SingleAsync(r => r.Id == regelId, abbruch);
        if (regel.PersonId != ausfuehrung.PersonId)
        {
            throw new FachlicherFehler("NICHT_EIGENE", "Bestätigen kann nur die Person, deren Wunsch es ist.");
        }

        await StatusSetzenAsync(regelId, bestaetigen ? Regelstatus.Bestaetigt : Regelstatus.Verworfen, null, gewicht, bestaetigen ? "Wunsch bestätigt" : "Wunsch verworfen", null, abbruch);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Planende Rolle nimmt an, schwächt ab oder verwirft mit Grund (R2); die Lehrkraft wird informiert.</summary>
    public async Task<NaechsteSchritte> EntscheidenAsync(Guid regelId, Regelstatus status, Gewichtsstufe? gewicht, string? grund, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Vertretungsplanung, Rolle.Schulleitung, Rolle.Stundenplanung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Regeln annehmen, abschwächen oder verwerfen die planenden Rollen.", "Vertretungsplanung, Schulleitung");
        }

        if (status is Regelstatus.Verworfen or Regelstatus.Abgeschwaecht && string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("GRUND_FEHLT", "Bitte einen Grund angeben; die Lehrkraft sieht ihn.");
        }

        await StatusSetzenAsync(regelId, status, status == Regelstatus.Abgeschwaecht ? Haerte.Weich : null, gewicht, $"Regel {status}", grund, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Regel {status.ToString().ToLowerInvariant()}.", new Folgeschritt("Nächsten Wunsch prüfen", "planung", true));
    }

    public async Task<IReadOnlyList<Regelzeile>> RegelnAsync(bool alle, CancellationToken abbruch = default)
    {
        var darfAlle = alle && await rechte.HatRolleAsync(Rolle.Vertretungsplanung, Rolle.Schulleitung, Rolle.Stundenplanung);
        var tag = ausfuehrung.Heute;
        var zeilen = await (from r in db.Q<Regel>().Where(r => r.SchuleId == ausfuehrung.Schule && (darfAlle || r.PersonId == ausfuehrung.PersonId))
                            join v in db.Gueltig<Regelversion>(tag) on r.Id equals v.RegelId
                            select new { r, v }).ToListAsync(abbruch);
        var vids = zeilen.Select(z => z.v.Id).ToList();
        var parameter = await db.Q<Regelparameter>().Where(p => vids.Contains(p.RegelversionId)).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(zeilen.Where(z => z.r.PersonId != null).Select(z => z.r.PersonId!.Value), tag, abbruch);
        return zeilen.Select(z => new Regelzeile(z.r.Id, z.v.Id, z.r.PersonId, z.r.PersonId is { } p ? namen[p].Anzeigename : null, z.v.Baustein,
                z.v.Vertraulich && !darfAlle ? "aus vertraulichem Grund" : z.v.Klartext, z.v.Haerte, z.v.Gewicht, z.v.Status, z.v.QuelleText, z.r.KiAufrufId is not null,
                parameter.Where(p => p.RegelversionId == z.v.Id).ToDictionary(p => p.Name, p => p.Wert)))
            .OrderBy(z => z.Status).ThenBy(z => z.Person, StringComparer.Ordinal).ToList();
    }

    /// <summary>Freitext-Hinweise „nicht abbildbar“ der Wünsche (sieht die planende Person, nicht der Löser; F4).</summary>
    public async Task<IReadOnlyList<(string Person, string Hinweis)>> HinweiseAsync(CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Vertretungsplanung, Rolle.Schulleitung, Rolle.Stundenplanung))
        {
            return [];
        }

        var w = await db.Q<Wunsch>().Where(x => x.SchuleId == ausfuehrung.Schule && x.NichtAbbildbar != null).ToListAsync(abbruch);
        var namen = await verzeichnis.KurzAsync(w.Select(x => x.PersonId), ausfuehrung.Heute, abbruch);
        return w.Select(x => (namen[x.PersonId].Anzeigename, x.NichtAbbildbar!)).ToList();
    }
}
