using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Lernen;

namespace SchulPerfekt.Application.Geraete;

/// <summary>Wirksames Unterrichtsprofil eines Geräts: freigegebene Android-Pakete, Fokus-App, Bildschirmsperre.</summary>
public sealed record Profilstand(string Bezeichnung, IReadOnlyList<string> Pakete, string? FokusPaket, bool BildschirmeSperren, Guid? AktivierungId);

public sealed record Profilzeile(Guid Id, string Bezeichnung, IReadOnlyList<Auswahl<Guid>> Apps, Guid? FokusLernappId, bool BildschirmeSperren);

public sealed record Aktivierungsstand(Guid Id, string Profil, Guid LerngruppeId, string Lerngruppe, DateTimeOffset Ende, int Geraete);

public sealed record Grundprofilzeile(Guid LerngruppeId, string Lerngruppe, Guid? ProfilId, string? Profil);

/// <summary>Gerät im Prüfungsvorschlag mit Zeitzugabe aus dem Nachteilsausgleich (FA-603, FA-1511).</summary>
public sealed record Vorschlagsgeraet(Guid GeraetId, string Bezeichnung, string Person, int ZeitzugabeProzent);

/// <summary>Vorschlag aus dem Leistungsnachweis des Tages; startet nichts von selbst (FA-1511).</summary>
public sealed record Pruefungsvorschlag(Guid LeistungsnachweisId, string Titel, Leistungsnachweisart Art, IReadOnlyList<Vorschlagsgeraet> Geraete);

/// <summary>
/// Ermittelt zur Laufzeit, welches Unterrichtsprofil auf einem Gerät gilt (FA-1509): Geräteausgabe → Person → Lerngruppen am Tag → laufende
/// Aktivierung der Stunde, sonst Grundprofil der Lerngruppe. Privatgeräte bleiben unberührt (FA-1506). Läuft auch ohne angemeldete Person
/// (Abruf der Geräte-App), deshalb ohne Rechteprüfung und nur lesend.
/// </summary>
public sealed class Profilermittlung(Datenbank db, StundenplanDienst plan)
{
    public async Task<IReadOnlyDictionary<Guid, Profilstand>> FuerGeraeteAsync(IReadOnlyCollection<Geraet> geraete, DateOnly heute, DateTimeOffset jetzt,
        CancellationToken abbruch = default)
    {
        var verwaltet = geraete.Where(g => g.Eigentumsmodell != Eigentumsmodell.Privatgeraet).ToList();
        if (verwaltet.Count == 0)
        {
            return new Dictionary<Guid, Profilstand>();
        }

        var ids = verwaltet.Select(g => g.Id).ToList();
        var zuordnungen = await db.Gueltig<Geraetezuordnung>(heute).Where(z => ids.Contains(z.GeraetId) && z.PersonId != null)
            .Select(z => new { z.GeraetId, PersonId = z.PersonId!.Value }).ToListAsync(abbruch);
        if (zuordnungen.Count == 0)
        {
            return new Dictionary<Guid, Profilstand>();
        }

        var gruppen = new Dictionary<Guid, IReadOnlySet<Guid>>();
        foreach (var p in zuordnungen.Select(z => z.PersonId).Distinct())
        {
            gruppen[p] = await plan.LerngruppenVonAsync(p, heute, abbruch);
        }

        var alle = gruppen.Values.SelectMany(x => x).Distinct().ToList();
        var schulen = verwaltet.Select(g => g.SchuleId).Distinct().ToList();
        var aktiv = await db.Q<Profilaktivierung>().Where(a => schulen.Contains(a.SchuleId) && alle.Contains(a.LerngruppeId) && a.BeendetUm == null
                                                              && a.Beginn <= jetzt && a.Ende > jetzt)
            .OrderByDescending(a => a.Beginn).ToListAsync(abbruch);
        var grund = await db.Gueltig<Grundprofil>(heute).Where(g => alle.Contains(g.LerngruppeId)).ToListAsync(abbruch);
        var profilIds = aktiv.Select(a => a.UnterrichtsprofilId).Concat(grund.Select(g => g.UnterrichtsprofilId)).Distinct().ToList();
        var profile = await ProfileAsync(profilIds, abbruch);
        var ergebnis = new Dictionary<Guid, Profilstand>();
        foreach (var z in zuordnungen)
        {
            var lg = gruppen[z.PersonId];
            var a = aktiv.FirstOrDefault(x => lg.Contains(x.LerngruppeId));
            var profilId = a?.UnterrichtsprofilId ?? grund.Where(x => lg.Contains(x.LerngruppeId)).Select(x => (Guid?)x.UnterrichtsprofilId).FirstOrDefault();
            if (profilId is { } pid && profile.TryGetValue(pid, out var p))
            {
                ergebnis[z.GeraetId] = p with { AktivierungId = a?.Id };
            }
        }

        return ergebnis;
    }

    private async Task<Dictionary<Guid, Profilstand>> ProfileAsync(IReadOnlyCollection<Guid> ids, CancellationToken abbruch)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var profile = await db.Q<Unterrichtsprofil>().Where(p => ids.Contains(p.Id)).ToListAsync(abbruch);
        var apps = await (from pa in db.Q<Profilapp>().Where(pa => ids.Contains(pa.UnterrichtsprofilId))
                          join l in db.Q<Lernapp>() on pa.LernappId equals l.Id
                          where l.AndroidPaket != null
                          select new { pa.UnterrichtsprofilId, l.Id, Paket = l.AndroidPaket! }).ToListAsync(abbruch);
        return profile.ToDictionary(p => p.Id, p => new Profilstand(p.Bezeichnung,
            apps.Where(a => a.UnterrichtsprofilId == p.Id).Select(a => a.Paket).Distinct().Order(StringComparer.Ordinal).ToList(),
            apps.FirstOrDefault(a => a.UnterrichtsprofilId == p.Id && a.Id == p.FokusLernappId)?.Paket, p.BildschirmeSperren, null));
    }
}

/// <summary>
/// Unterrichtssteuerung der Geräte (UC-1508, FA-1509 bis FA-1511): Profile pflegen, für die laufende Stunde aktivieren (endet automatisch mit
/// der Stunde), Grundprofile je Lerngruppe, Prüfungsvorschlag aus dem Leistungsnachweis mit Zeitzugabe. Die Lehrkraft entscheidet; nichts
/// startet von selbst.
/// </summary>
public sealed class UnterrichtDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, BildschirmDienst bildschirm,
    Geraetesignal signal, StundenplanDienst plan)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    private async Task LehrkraftSicherstellenAsync(CancellationToken abbruch)
    {
        if (!await rechte.HatRolleAsync(Rolle.Lehrkraft, Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Unterrichtsprofile steuern Lehrkräfte.", "Lehrkraft");
        }
    }

    public async Task<IReadOnlyList<Profilzeile>> ProfileAsync(CancellationToken abbruch = default)
    {
        var profile = await db.Q<Unterrichtsprofil>().Where(p => p.SchuleId == ausfuehrung.Schule).OrderBy(p => p.Bezeichnung).ToListAsync(abbruch);
        var ids = profile.Select(p => p.Id).ToList();
        var apps = await (from pa in db.Q<Profilapp>().Where(pa => ids.Contains(pa.UnterrichtsprofilId))
                          join l in db.Q<Lernapp>() on pa.LernappId equals l.Id
                          select new { pa.UnterrichtsprofilId, l.Id, l.Name }).ToListAsync(abbruch);
        return profile.Select(p => new Profilzeile(p.Id, p.Bezeichnung,
            apps.Where(a => a.UnterrichtsprofilId == p.Id).Select(a => new Auswahl<Guid>(a.Id, a.Name)).ToList(), p.FokusLernappId, p.BildschirmeSperren)).ToList();
    }

    /// <summary>Lern-Apps, die ein Profil freigeben kann: von der Schule freigegeben (Auftragsverarbeitung) und mit Android-Paket.</summary>
    public async Task<IReadOnlyList<Auswahl<Guid>>> AppsAsync(CancellationToken abbruch = default) =>
        (await (from l in db.Q<Lernapp>().Where(l => l.SchuleId == ausfuehrung.Schule && l.AndroidPaket != null)
                join f in db.Gueltig<Lernappfreigabe>(ausfuehrung.Heute) on l.Id equals f.LernappId
                where f.AuftragsverarbeitungLiegtVor
                orderby l.Name
                select new { l.Id, l.Name }).ToListAsync(abbruch)).Select(x => new Auswahl<Guid>(x.Id, x.Name)).ToList();

    /// <summary>Profil anlegen: nur freigegebene Lern-Apps; die Fokus-App muss dazugehören.</summary>
    public async Task<Guid> ProfilAnlegenAsync(string bezeichnung, IReadOnlyCollection<Guid> lernapps, Guid? fokus, bool bildschirmeSperren,
        CancellationToken abbruch = default)
    {
        await LehrkraftSicherstellenAsync(abbruch);
        if (string.IsNullOrWhiteSpace(bezeichnung))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte eine Bezeichnung angeben, z. B. „Lesen mit Antolin“.");
        }

        var erlaubt = (await AppsAsync(abbruch)).Select(a => a.Wert).ToHashSet();
        if (lernapps.FirstOrDefault(a => !erlaubt.Contains(a)) is { } fremd && fremd != Guid.Empty)
        {
            throw new FachlicherFehler("APP_NICHT_FREIGEGEBEN", "Eine gewählte App ist nicht von der Schule freigegeben oder hat kein Android-Paket („App-Katalog“ der Unterrichts-Apps).");
        }

        if (fokus is { } f && !lernapps.Contains(f))
        {
            throw new FachlicherFehler("FOKUS", "Die Fokus-App muss zu den Apps des Profils gehören.");
        }

        if (lernapps.Count == 0 && !bildschirmeSperren)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Ein Profil gibt mindestens eine App frei oder sperrt die Bildschirme.");
        }

        var v = vorgaenge.Neu($"Unterrichtsprofil „{bezeichnung.Trim()}“ angelegt");
        var p = new Unterrichtsprofil
        {
            SchuleId = ausfuehrung.Schule, Bezeichnung = bezeichnung.Trim(), FokusLernappId = fokus, BildschirmeSperren = bildschirmeSperren, VorgangId = v.Id,
        };
        db.Add(p);
        foreach (var a in lernapps.Distinct())
        {
            db.Add(new Profilapp { UnterrichtsprofilId = p.Id, LernappId = a });
        }

        vorgaenge.Bezug(v, nameof(Unterrichtsprofil), p.Id);
        await db.SaveChangesAsync(abbruch);
        return p.Id;
    }

    private async Task<Unterrichtsprofil> ProfilAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Unterrichtsprofil>().SingleOrDefaultAsync(p => p.Id == id && p.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("UNBEKANNT", "Dieses Unterrichtsprofil gibt es nicht.");

    /// <summary>
    /// Profil für die laufende eigene Stunde aktivieren (UC-1508); endet automatisch mit der Stunde. Stimmt der Plan nicht, mit Begründung
    /// (höchstens 45 Minuten, Hinweis an die Schulleitung wie bei der Bildschirmübertragung, NFA-21).
    /// </summary>
    public async Task<NaechsteSchritte> AktivierenAsync(Guid lerngruppeId, Guid profilId, string? grundOhnePlan = null, CancellationToken abbruch = default)
    {
        await LehrkraftSicherstellenAsync(abbruch);
        var profil = await ProfilAsync(profilId, abbruch);
        var stunde = (await bildschirm.StundenJetztAsync(abbruch)).FirstOrDefault(s => s.LerngruppeId == lerngruppeId)
                     ?? await bildschirm.OhnePlanAsync(lerngruppeId, grundOhnePlan ?? "", abbruch);
        if (stunde.GrundOhnePlan is null)
        {
            await plan.InstanzSicherstellenAsync(stunde.StundeninstanzId, ausfuehrung.Heute, abbruch);
        }

        // eine laufende Aktivierung derselben Lerngruppe wird abgelöst
        foreach (var alt in await db.Q<Profilaktivierung>().Where(a => a.LerngruppeId == lerngruppeId && a.BeendetUm == null && a.Ende > ausfuehrung.Jetzt).ToListAsync(abbruch))
        {
            alt.BeendetUm = ausfuehrung.Jetzt;
        }

        var v = vorgaenge.Neu($"Unterrichtsprofil „{profil.Bezeichnung}“ aktiviert{(stunde.GrundOhnePlan is null ? "" : " (ohne Stunde laut Plan)")}",
            Umkehrbarkeit.NachAussenWirksam, stunde.GrundOhnePlan);
        var a = new Profilaktivierung
        {
            SchuleId = ausfuehrung.Schule, UnterrichtsprofilId = profil.Id, LerngruppeId = lerngruppeId, PersonId = ausfuehrung.Person,
            StundeninstanzId = stunde.GrundOhnePlan is null ? stunde.StundeninstanzId : null, GrundOhnePlan = stunde.GrundOhnePlan, Beginn = v.Zeitpunkt, Ende = stunde.Ende,
            VorgangId = v.Id,
        };
        db.Add(a);
        vorgaenge.Bezug(v, nameof(Profilaktivierung), a.Id);
        await db.SaveChangesAsync(abbruch);
        var geraete = await WeckenAsync(lerngruppeId, abbruch);
        return NaechsteSchritte.Mit($"„{profil.Bezeichnung}“ gilt bis {Schulzeit.Lokal(a.Ende):HH:mm} Uhr auf {geraete} Gerät(en) der {stunde.Lerngruppe}; danach automatisch zurück.");
    }

    public async Task BeendenAsync(Guid aktivierungId, CancellationToken abbruch = default)
    {
        var a = await db.Q<Profilaktivierung>().SingleOrDefaultAsync(x => x.Id == aktivierungId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Aktivierung gibt es nicht.");
        if (a.PersonId != ausfuehrung.Person && !await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Ein Unterrichtsprofil beendet die Lehrkraft, die es aktiviert hat, oder die Schulleitung.", "Lehrkraft der Stunde");
        }

        if (a.BeendetUm is not null || a.Ende <= ausfuehrung.Jetzt)
        {
            return;
        }

        var v = vorgaenge.Neu("Unterrichtsprofil beendet", Umkehrbarkeit.NachAussenWirksam);
        vorgaenge.Bezug(v, nameof(Profilaktivierung), a.Id);
        a.BeendetUm = v.Zeitpunkt;
        await db.SaveChangesAsync(abbruch);
        await WeckenAsync(a.LerngruppeId, abbruch);
    }

    private async Task<int> WeckenAsync(Guid lerngruppeId, CancellationToken abbruch)
    {
        var geraete = (await bildschirm.GeraeteAsync(lerngruppeId, abbruch)).Where(g => g.Eingerichtet && g.Eigentumsmodell != Eigentumsmodell.Privatgeraet)
            .Select(g => g.GeraetId).ToList();
        signal.Wecken(geraete);
        return geraete.Count;
    }

    /// <summary>Eigene laufende Aktivierungen (Ende laut Stunde noch nicht erreicht).</summary>
    public async Task<IReadOnlyList<Aktivierungsstand>> LaufendeAsync(CancellationToken abbruch = default)
    {
        var jetzt = ausfuehrung.Jetzt;
        var liste = await (from a in db.Q<Profilaktivierung>().Where(a => a.PersonId == ausfuehrung.Person && a.BeendetUm == null && a.Ende > jetzt)
                           join p in db.Q<Unterrichtsprofil>() on a.UnterrichtsprofilId equals p.Id
                           join l in db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(ausfuehrung.Heute) on a.LerngruppeId equals l.LerngruppeId
                           select new { a.Id, p.Bezeichnung, a.LerngruppeId, l.Name, a.Ende }).ToListAsync(abbruch);
        var ergebnis = new List<Aktivierungsstand>();
        foreach (var a in liste)
        {
            var anzahl = (await bildschirm.GeraeteAsync(a.LerngruppeId, abbruch)).Count(g => g.Eingerichtet && g.Eigentumsmodell != Eigentumsmodell.Privatgeraet);
            ergebnis.Add(new(a.Id, a.Bezeichnung, a.LerngruppeId, a.Name, a.Ende, anzahl));
        }

        return ergebnis;
    }

    /// <summary>Grundprofile der Klassen (FA-1509); setzen darf die Systemverwaltung bzw. Schulleitung (Gerätekategorie, Ändern).</summary>
    public async Task<IReadOnlyList<Grundprofilzeile>> GrundprofileAsync(CancellationToken abbruch = default)
    {
        var klassen = await bildschirm.KlassenAsync(abbruch);
        var ids = klassen.Select(k => k.Wert).ToList();
        var grund = await (from g in db.Gueltig<Grundprofil>(ausfuehrung.Heute).Where(g => ids.Contains(g.LerngruppeId))
                           join p in db.Q<Unterrichtsprofil>() on g.UnterrichtsprofilId equals p.Id
                           select new { g.LerngruppeId, p.Id, p.Bezeichnung }).ToListAsync(abbruch);
        return klassen.Select(k => grund.FirstOrDefault(g => g.LerngruppeId == k.Wert) is { } g
            ? new Grundprofilzeile(k.Wert, k.Text, g.Id, g.Bezeichnung)
            : new Grundprofilzeile(k.Wert, k.Text, null, null)).ToList();
    }

    public async Task GrundprofilSetzenAsync(Guid lerngruppeId, Guid? profilId, DateOnly ab, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Geraete, Schulbereich, abbruch);
        if (profilId is { } pid)
        {
            await ProfilAsync(pid, abbruch);
        }

        var v = vorgaenge.Neu(profilId is null ? "Grundprofil entfernt" : "Grundprofil gesetzt");
        vorgaenge.Bezug(v, "Lerngruppe", lerngruppeId);
        var bisher = await db.Q<Grundprofil>().Where(g => g.LerngruppeId == lerngruppeId && g.ErsetztDurchId == null).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(bisher, profilId is { } p ? new Grundprofil { LerngruppeId = lerngruppeId, UnterrichtsprofilId = p } : null, ab, null, v,
            Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
        await WeckenAsync(lerngruppeId, abbruch);
    }

    /// <summary>
    /// Prüfungsvorschlag (FA-1511): steht heute ein Leistungsnachweis (Klassenarbeit, Lernzielkontrolle, Test) für die Lerngruppe an und hält die
    /// Lehrkraft gerade die Stunde, schlägt SchulPerfekt den Prüfungsmodus für die Schul- und Leihgeräte vor, mit Zeitzugabe aus dem
    /// Nachteilsausgleich. Gezeigt wird nur die Zeitzugabe, nie die Begründung. Der Vorschlag startet nichts; annehmen heißt
    /// <see cref="BildschirmDienst.PruefungsmodusAsync"/> mit der (geänderten) Auswahl.
    /// </summary>
    public async Task<Pruefungsvorschlag?> PruefungsvorschlagAsync(Guid lerngruppeId, CancellationToken abbruch = default)
    {
        if ((await bildschirm.StundenJetztAsync(abbruch)).All(s => s.LerngruppeId != lerngruppeId))
        {
            return null;
        }

        var heute = ausfuehrung.Heute;
        var nachweis = await db.Q<Leistungsnachweis>().Where(n => n.LerngruppeId == lerngruppeId && n.Datum == heute && n.Art != Leistungsnachweisart.Sonstige)
            .OrderBy(n => n.Art).FirstOrDefaultAsync(abbruch);
        if (nachweis is null)
        {
            return null;
        }

        var geraete = (await bildschirm.GeraeteAsync(lerngruppeId, abbruch)).Where(g => g.Eingerichtet && g.Eigentumsmodell != Eigentumsmodell.Privatgeraet).ToList();
        var personen = geraete.Select(g => g.PersonId).Distinct().ToList();
        var zugabe = await db.Gueltig<Nachteilsausgleich>(heute).Where(n => personen.Contains(n.PersonId) && n.Art == Nachteilsausgleichsart.Zeit)
            .ToDictionaryAsync(n => n.PersonId, n => n.ZeitzugabeProzent, abbruch);
        return new Pruefungsvorschlag(nachweis.Id, nachweis.Titel, nachweis.Art,
            geraete.Select(g => new Vorschlagsgeraet(g.GeraetId, g.Bezeichnung, g.Person, zugabe.GetValueOrDefault(g.PersonId))).ToList());
    }
}
