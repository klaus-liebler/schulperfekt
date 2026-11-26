using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Lernen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Lernen;

public sealed record Lernappzeile(Lernapp App, bool Freigegeben, bool Auftragsverarbeitung, bool VornameErlaubt, int AbJahrgang, IReadOnlyList<string> Lerngruppen);

/// <summary>
/// Lern-Apps (UC-1412, Fahrplan I9): Katalog der Schule, Freigabe durch Systemverwaltung bzw. Schulleitung mit Prüfung der Auftragsverarbeitung,
/// Freischaltung je Lerngruppe durch die Lehrkraft und Klassenliste für die App. Datensparsam: ohne Vertrag zur Auftragsverarbeitung kein Export;
/// übermittelt werden Pseudonym und Klasse, der Vorname nur, wenn die Freigabe es erlaubt. Jeder Export steht im Protokoll (FA-1705).
/// Eine direkte Anbindung (SSO, Abgleich über die Schnittstelle des Anbieters) folgt mit den Anbietern ⚑.
/// </summary>
public sealed class LernappDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, IProtokoll protokoll)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public async Task<Guid> AufnehmenAsync(string name, string anbieter, string adresse, string? androidPaket = null, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Lernapps, Schulbereich, abbruch);
        if (string.IsNullOrWhiteSpace(name) || !Uri.TryCreate(adresse, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Name und eine https-Adresse der App angeben.");
        }

        androidPaket = string.IsNullOrWhiteSpace(androidPaket) ? null : androidPaket.Trim();
        if (androidPaket is not null && !System.Text.RegularExpressions.Regex.IsMatch(androidPaket, @"^[a-zA-Z][\w]*(\.[a-zA-Z][\w]*)+$"))
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Der Android-Paketname hat die Form „org.anbieter.app“.");
        }

        var v = vorgaenge.Neu("Lern-App in den Katalog aufgenommen");
        var app = new Lernapp { SchuleId = ausfuehrung.Schule, Name = name.Trim(), Anbieter = anbieter.Trim(), Adresse = adresse, AndroidPaket = androidPaket };
        db.Add(app);
        vorgaenge.Bezug(v, "Lernapp", app.Id);
        await db.SaveChangesAsync(abbruch);
        return app.Id;
    }

    /// <summary>Einbindung festlegen (FA-1413): gehostete Werkzeuge (GeoGebra, H5P, Excalidraw) oder Link; LTI über <see cref="WerkzeugDienst.LtiEinrichtenAsync"/>.</summary>
    public async Task EinbindenAsync(Guid appId, Einbindung einbindung, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Lernapps, Schulbereich, abbruch);
        if (einbindung == Einbindung.Lti13)
        {
            throw new FachlicherFehler("LTI_ANGABEN", "Für LTI 1.3 bitte Client-Kennung und Adressen des Werkzeugs angeben.");
        }

        var app = await db.Q<Lernapp>().SingleAsync(a => a.Id == appId && a.SchuleId == ausfuehrung.Schule, abbruch);
        app.Einbindung = einbindung;
        vorgaenge.Bezug(vorgaenge.Neu("Einbindung der Lern-App geändert"), "Lernapp", appId);
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Freigabe (Systemverwaltung bzw. Schulleitung): Vertrag zur Auftragsverarbeitung liegt vor, was übermittelt wird, ab welchem Jahrgang.</summary>
    public async Task FreigebenAsync(Guid appId, bool auftragsverarbeitung, bool vornameErlaubt, int abJahrgang, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Lernapps, Schulbereich, abbruch);
        var v = vorgaenge.Neu("Lern-App freigegeben");
        vorgaenge.Bezug(v, "Lernapp", appId);
        var alt = await db.Q<Lernappfreigabe>().Where(f => f.LernappId == appId).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(alt, new Lernappfreigabe { LernappId = appId, AuftragsverarbeitungLiegtVor = auftragsverarbeitung, VornameErlaubt = vornameErlaubt, AbJahrgang = abJahrgang },
            ausfuehrung.Heute, null, v, alt.Count == 0 ? Erfassungsart.Ersterfassung : Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
    }

    private async Task<Freigabe> NutzbarAsync(Guid appId, Guid lerngruppe, CancellationToken abbruch)
    {
        var f = await db.Gueltig<Lernappfreigabe>(ausfuehrung.Heute).FirstOrDefaultAsync(x => x.LernappId == appId, abbruch);
        if (f is null)
        {
            return Freigabe.Nein("NICHT_FREIGEGEBEN", "Die App ist noch nicht freigegeben (Systemverwaltung bzw. Schulleitung prüfen Datenschutz und Kosten).", "Systemverwaltung");
        }

        if (!f.AuftragsverarbeitungLiegtVor)
        {
            return Freigabe.Nein("KEIN_AV_VERTRAG", "Ohne Vertrag zur Auftragsverarbeitung werden keine Schülerdaten übermittelt.", "Schulleitung");
        }

        var jahrgang = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => a.LerngruppeId == lerngruppe).Select(a => a.Jahrgang).FirstOrDefaultAsync(abbruch);
        return jahrgang < f.AbJahrgang ? Freigabe.Nein("ALTER", $"Die App ist erst ab Jahrgang {f.AbJahrgang} freigegeben.") : Freigabe.Ja;
    }

    public async Task FreischaltenAsync(Guid appId, Guid lerngruppe, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Lernapps, new Gegenstandsbereich(ausfuehrung.Schule, [lerngruppe]), abbruch);
        (await NutzbarAsync(appId, lerngruppe, abbruch)).Sicherstellen();
        if (await db.Gueltig<Lernappnutzung>(ausfuehrung.Heute).AnyAsync(n => n.LernappId == appId && n.LerngruppeId == lerngruppe, abbruch))
        {
            return;
        }

        var v = vorgaenge.Neu("Lern-App für Lerngruppe freigeschaltet");
        vorgaenge.Bezug(v, "Lernapp", appId);
        db.Add(Zeitachse.Erfassen(new Lernappnutzung { LernappId = appId, LerngruppeId = lerngruppe }, ausfuehrung.Heute, null, v));
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Klassenliste für die App (CSV): Benutzername aus dem Pseudonym, Klasse, Vorname nur mit Erlaubnis. Wird protokolliert.</summary>
    public async Task<string> KlassenlisteAsync(Guid appId, Guid lerngruppe, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Exportieren, Datenkategorie.Lernapps, new Gegenstandsbereich(ausfuehrung.Schule, [lerngruppe]), abbruch);
        (await NutzbarAsync(appId, lerngruppe, abbruch)).Sicherstellen();
        if (!await db.Gueltig<Lernappnutzung>(ausfuehrung.Heute).AnyAsync(n => n.LernappId == appId && n.LerngruppeId == lerngruppe, abbruch))
        {
            throw new FachlicherFehler("NICHT_FREIGESCHALTET", "Die App ist für diese Lerngruppe noch nicht freigeschaltet.");
        }

        var f = await db.Gueltig<Lernappfreigabe>(ausfuehrung.Heute).SingleAsync(x => x.LernappId == appId, abbruch);
        var app = await db.Q<Lernapp>().SingleAsync(a => a.Id == appId, abbruch);
        var kinder = await plan.MitgliederAsync(lerngruppe, ausfuehrung.Heute, abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, ausfuehrung.Heute, abbruch);
        var klasse = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => a.LerngruppeId == lerngruppe).Select(a => a.Name).FirstAsync(abbruch);
        var sb = new StringBuilder(f.VornameErlaubt ? "Benutzername;Vorname;Klasse\n" : "Benutzername;Klasse\n");
        foreach (var k in kinder.OrderBy(k => namen[k].Vorname, StringComparer.CurrentCulture))
        {
            // Pseudonym je App: dasselbe Kind hat in verschiedenen Apps verschiedene Namen (keine Verknüpfung über Anbieter hinweg)
            var benutzer = "sc-" + Pseudonym.Kurz(k, app.Id);
            sb.AppendLine(f.VornameErlaubt ? $"{benutzer};{namen[k].Vorname};{klasse}" : $"{benutzer};{klasse}");
        }

        await protokoll.SchreibenAsync(Protokollart.Lesezugriff, ausfuehrung.Schule, ausfuehrung.KontoId, "Lernapp", appId,
            $"Klassenliste für Lern-App exportiert ({kinder.Count} Einträge, {(f.VornameErlaubt ? "mit Vorname" : "nur Pseudonym")})", abbruch);
        return sb.ToString();
    }

    public async Task<IReadOnlyList<Lernappzeile>> KatalogAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Lernapps, Schulbereich, abbruch);
        var apps = await db.Q<Lernapp>().Where(a => a.SchuleId == ausfuehrung.Schule).OrderBy(a => a.Name).ToListAsync(abbruch);
        var freigaben = await db.Gueltig<Lernappfreigabe>(ausfuehrung.Heute).ToDictionaryAsync(f => f.LernappId, abbruch);
        var nutzung = await (from n in db.Gueltig<Lernappnutzung>(ausfuehrung.Heute)
                             join a in db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute) on n.LerngruppeId equals a.LerngruppeId
                             select new { n.LernappId, a.Name }).ToListAsync(abbruch);
        return apps.Select(a => new Lernappzeile(a, freigaben.ContainsKey(a.Id), freigaben.GetValueOrDefault(a.Id)?.AuftragsverarbeitungLiegtVor ?? false,
            freigaben.GetValueOrDefault(a.Id)?.VornameErlaubt ?? false, freigaben.GetValueOrDefault(a.Id)?.AbJahrgang ?? 1,
            nutzung.Where(n => n.LernappId == a.Id).Select(n => n.Name).Order(StringComparer.CurrentCulture).ToList())).ToList();
    }
}
