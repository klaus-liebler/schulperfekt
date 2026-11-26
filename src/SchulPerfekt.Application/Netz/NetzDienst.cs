using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Netz;

namespace SchulPerfekt.Application.Netz;

public sealed record Netzfreigabezeile(Guid Id, Guid LerngruppeId, string Lerngruppe, DateTimeOffset Ende);

/// <summary>
/// Antwort an das Netz: wer gerade ins Internet darf und bis wann. Art „Konto“ = Benutzername der Schulanmeldung (Captive Portal), Art „Gerät“ =
/// Organisationseinheit im Gerätezertifikat der Schul-CA („Geraet &lt;id&gt;“, WLAN mit EAP-TLS) für ausgegebene Geräte.
/// </summary>
public sealed record Netzzulassung(string Art, string Kennung, DateTimeOffset Bis);

/// <summary>Adresse eines Mailkontos, abgeleitet aus dem Schulkonto (FA-1403): nichts wird kopiert, der Mailserver gleicht ab.</summary>
public sealed record Mailkonto(string Benutzername, string Adresse, string Anzeigename, bool Aktiv);

/// <summary>Anbindung des Netzes und des Mailservers (Betrieb): gemeinsamer Schlüssel für die Abfrage, Maildomäne der Schule.</summary>
public sealed class Netzoptionen
{
    /// <summary>Schlüssel im Kopf „X-Netzschluessel“ für Captive Portal, RADIUS bzw. Mailserver; ohne Schlüssel sind die Abfragen aus.</summary>
    public string? Schluessel { get; set; }

    /// <summary>Maildomäne der Schule, z. B. „lindenhof.example“; ohne Domäne gibt es keine Mailkonten.</summary>
    public string? Maildomaene { get; set; }
}

/// <summary>
/// Netz und Mail (Phase 4, FA-1514, FA-1403): Lehrkräfte schalten das Internet für ihre Lerngruppe in der eigenen Stunde frei (endet mit der
/// Stunde, ohne Plan mit Begründung höchstens 45 Minuten, NFA-21); das Netz fragt die aktuell zugelassenen Schulkonten und Geräte ab. Mailkonten der
/// Beschäftigten werden aus den Schulkonten abgeleitet und vom Mailserver abgeglichen. Durchsetzung und Postfächer liegen beim jeweiligen
/// Dienst (⚑ Anbindung an das konkrete Netz bzw. den Mailserver des Trägers).
/// </summary>
public sealed class NetzDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, BildschirmDienst bildschirm, StundenplanDienst plan,
    Netzoptionen optionen)
{
    public async Task<NaechsteSchritte> FreischaltenAsync(Guid lerngruppe, string? grundOhnePlan = null, CancellationToken abbruch = default)
    {
        if (!await rechte.HatRolleAsync(Rolle.Lehrkraft, Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Das Internet für eine Lerngruppe schalten Lehrkräfte frei.", "Lehrkraft");
        }

        var stunde = (await bildschirm.StundenJetztAsync(abbruch)).FirstOrDefault(s => s.LerngruppeId == lerngruppe)
                     ?? await bildschirm.OhnePlanAsync(lerngruppe, grundOhnePlan ?? "", abbruch);
        var v = vorgaenge.Neu($"Internet für {stunde.Lerngruppe} freigeschaltet", Umkehrbarkeit.NachAussenWirksam, stunde.GrundOhnePlan);
        var f = new Netzfreigabe
        {
            SchuleId = ausfuehrung.Schule, LerngruppeId = lerngruppe, PersonId = ausfuehrung.Person, StundeninstanzId = stunde.GrundOhnePlan is null ? stunde.StundeninstanzId : null,
            GrundOhnePlan = stunde.GrundOhnePlan, Beginn = v.Zeitpunkt, Ende = stunde.Ende, VorgangId = v.Id,
        };
        if (stunde.GrundOhnePlan is null)
        {
            await plan.InstanzSicherstellenAsync(stunde.StundeninstanzId, ausfuehrung.Heute, abbruch);
        }

        db.Add(f);
        vorgaenge.Bezug(v, nameof(Netzfreigabe), f.Id);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"Internet für {stunde.Lerngruppe} bis {Schulzeit.Lokal(f.Ende):HH:mm} Uhr freigeschaltet.");
    }

    public async Task BeendenAsync(Guid freigabe, CancellationToken abbruch = default)
    {
        var f = await db.Q<Netzfreigabe>().SingleOrDefaultAsync(x => x.Id == freigabe && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Freischaltung gibt es nicht.");
        if (f.PersonId != ausfuehrung.Person && !await rechte.HatRolleAsync(Rolle.Schulleitung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Beenden kann die Lehrkraft, die freigeschaltet hat, oder die Schulleitung.");
        }

        if (f.BeendetUm is null && f.Ende > ausfuehrung.Jetzt)
        {
            var v = vorgaenge.Neu("Internetfreischaltung beendet", Umkehrbarkeit.NachAussenWirksam);
            vorgaenge.Bezug(v, nameof(Netzfreigabe), f.Id);
            f.BeendetUm = v.Zeitpunkt;
            await db.SaveChangesAsync(abbruch);
        }
    }

    public async Task<IReadOnlyList<Netzfreigabezeile>> LaufendeAsync(CancellationToken abbruch = default)
    {
        var jetzt = ausfuehrung.Jetzt;
        return await (from f in db.Q<Netzfreigabe>().Where(f => f.PersonId == ausfuehrung.Person && f.BeendetUm == null && f.Ende > jetzt)
                      join l in db.Gueltig<Domain.Stundenplan.Lerngruppenangaben>(ausfuehrung.Heute) on f.LerngruppeId equals l.LerngruppeId
                      select new Netzfreigabezeile(f.Id, f.LerngruppeId, l.Name, f.Ende)).ToListAsync(abbruch);
    }

    /// <summary>Für das Netz (ohne Anmeldung, mit Schlüssel): Schulkonten der Mitglieder laufender Freischaltungen einer Schule.</summary>
    public async Task<IReadOnlyList<Netzzulassung>> ZulassungenAsync(Guid schule, CancellationToken abbruch = default)
    {
        var jetzt = ausfuehrung.Jetzt;
        var heute = ausfuehrung.Heute;
        var freigaben = await db.Q<Netzfreigabe>().Where(f => f.SchuleId == schule && f.BeendetUm == null && f.Beginn <= jetzt && f.Ende > jetzt).ToListAsync(abbruch);
        var bis = new Dictionary<Guid, DateTimeOffset>();
        foreach (var f in freigaben)
        {
            foreach (var p in await plan.MitgliederAsync(f.LerngruppeId, heute, abbruch))
            {
                bis[p] = bis.TryGetValue(p, out var b) && b > f.Ende ? b : f.Ende;
            }
        }

        var personen = bis.Keys.ToList();
        var konten = await db.Q<Konto>().Where(k => personen.Contains(k.PersonId) && k.Art == Kontoart.Schueler).Select(k => new { k.PersonId, k.Benutzername }).ToListAsync(abbruch);
        var geraete = await (from z in db.Gueltig<Domain.Geraete.Geraetezuordnung>(heute).Where(z => z.PersonId != null && personen.Contains(z.PersonId.Value))
                             join g in db.Q<Domain.Geraete.Geraet>().Where(g => g.SchuleId == schule && g.TokenPruefwert != null) on z.GeraetId equals g.Id
                             select new { g.Id, PersonId = z.PersonId!.Value }).ToListAsync(abbruch);
        return konten.Select(k => new Netzzulassung("Konto", k.Benutzername, bis[k.PersonId]))
            .Concat(geraete.Select(g => new Netzzulassung("Gerät", $"Geraet {g.Id:N}", bis[g.PersonId])))
            .OrderBy(z => z.Art, StringComparer.Ordinal).ThenBy(z => z.Kennung, StringComparer.Ordinal).ToList();
    }

    /// <summary>Soll-Liste der Mailkonten (Beschäftigte mit aktivem Schulkonto); ohne Maildomäne leer.</summary>
    public async Task<IReadOnlyList<Mailkonto>> MailkontenAsync(Guid schule, CancellationToken abbruch = default)
    {
        if (string.IsNullOrWhiteSpace(optionen.Maildomaene))
        {
            return [];
        }

        var heute = ausfuehrung.Heute;
        var liste = await (from k in db.Q<Konto>().Where(k => k.Art == Kontoart.Beschaeftigte)
                           join b in db.Gueltig<Domain.Personen.Beschaeftigung>(heute).Where(b => b.SchuleId == schule) on k.PersonId equals b.PersonId
                           join n in db.Gueltig<Domain.Personen.Personenname>(heute) on k.PersonId equals n.PersonId
                           join s in db.Gueltig<KontoStatusVersion>(heute) on k.Id equals s.KontoId
                           select new { k.Benutzername, n.Vorname, n.Nachname, s.Status }).ToListAsync(abbruch);
        return liste.DistinctBy(x => x.Benutzername).Select(x => new Mailkonto(x.Benutzername, $"{x.Benutzername}@{optionen.Maildomaene.Trim()}", $"{x.Vorname} {x.Nachname}",
            x.Status == Kontostatus.Aktiv)).OrderBy(m => m.Adresse, StringComparer.Ordinal).ToList();
    }

    /// <summary>Für die Systemverwaltung: die Soll-Liste als CSV für den Mailserver (protokolliert über die Rechteprüfung).</summary>
    public async Task<string> MailkontenExportAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Exportieren, Datenkategorie.Betrieb, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var zeilen = await MailkontenAsync(ausfuehrung.Schule, abbruch);
        return "Adresse;Anzeigename;Aktiv\n" + string.Join("\n", zeilen.Select(z => $"{z.Adresse};{z.Anzeigename};{(z.Aktiv ? "ja" : "nein")}"));
    }

    /// <summary>Abfragen für Netz und Mailserver sind nur mit einem Schlüssel (mindestens 16 Zeichen) eingeschaltet.</summary>
    public bool Angebunden => optionen.Schluessel is { Length: >= 16 };

    public bool Schluesselgueltig(string? schluessel) =>
        optionen.Schluessel is { Length: >= 16 } s && schluessel is not null
        && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(s), System.Text.Encoding.UTF8.GetBytes(schluessel));
}
