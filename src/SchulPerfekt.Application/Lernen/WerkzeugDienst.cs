using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dateien;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Dateien;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Lernen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Lernen;

public sealed record Werkzeugzeile(Guid Id, string Titel, string Auftrag, string App, Einbindung Einbindung, string? Lerngruppe, DateTimeOffset Beginn, bool Offen,
    int Abgaben, int Mitglieder);

/// <summary>Was ein Kind bzw. die Lehrkraft zum Öffnen braucht: Werkzeug, Auftrag, Vorlage und eigener letzter Stand.</summary>
public sealed record Werkzeugstart(Guid Id, string Titel, string Auftrag, Einbindung Einbindung, bool Lehrkraft, bool Offen, bool HatVorlage, bool HatStand,
    decimal? Punkte, decimal? Hoechstpunkte);

public sealed record Abgabezeile(Guid PersonId, string Name, DateTimeOffset? Zeitpunkt, decimal? Punkte, decimal? Hoechstpunkte, Guid? DateiversionId);

/// <summary>Start über LTI 1.3: Formular an den Anmeldestart des Werkzeugs (third-party initiated login).</summary>
public sealed record Ltistart(string LoginAdresse, IReadOnlyDictionary<string, string> Felder);

/// <summary>Antwort der Plattform auf die Authentifizierungsanfrage: id_token per form_post an die Rücksprungadresse.</summary>
public sealed record Ltiantwort(string Ziel, string IdToken, string? State);

/// <summary>
/// Werkzeug-Rahmen für den Unterricht (FA-1413, FA-1427 bis FA-1430): Die Lehrkraft startet ein freigegebenes Werkzeug (GeoGebra, H5P, Excalidraw
/// selbst gehostet oder eine App über LTI 1.3) aus der Stunde für ihre Lerngruppe. Kinder treten mit ihrem Konto bei; an LTI-Werkzeuge geht nur
/// ein Pseudonym je App (Vorname nur mit Freigabe). Der Stand jedes Kindes wird in seinem persönlichen Ordner gespeichert („Werkzeuge“), die
/// Lehrkraft sieht die Abgaben ihrer Lerngruppe. Freigabe im App-Katalog wie bei Lern-Apps; gehostete Werkzeuge übermitteln nichts an Dritte.
/// </summary>
public sealed class WerkzeugDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, StundenplanDienst plan,
    Personenverzeichnis verzeichnis, DateiDienst dateien, ISchluesseldienst schluessel, Oberflaechenadresse adresse, IProtokoll protokoll)
{
    public const string Ordnername = "Werkzeuge";
    public const int HoechstGroesse = 20 * 1024 * 1024;
    private static readonly TimeSpan Anmeldefrist = TimeSpan.FromMinutes(5);

    public static bool Gehostet(Einbindung e) => e is Einbindung.GeoGebra or Einbindung.H5P or Einbindung.Excalidraw;

    // ---------- Lehrkraft ----------

    /// <summary>Werkzeuge, die die Lehrkraft für eine Lerngruppe einsetzen kann (freigegeben; LTI nur mit Vertrag zur Auftragsverarbeitung).</summary>
    public async Task<IReadOnlyList<(Guid Id, string Name, Einbindung Einbindung)>> VerfuegbarAsync(CancellationToken abbruch = default)
    {
        var freigaben = await db.Gueltig<Lernappfreigabe>(ausfuehrung.Heute).ToListAsync(abbruch);
        var apps = await db.Q<Lernapp>().Where(a => a.SchuleId == ausfuehrung.Schule && a.Einbindung != Einbindung.Link).OrderBy(a => a.Name).ToListAsync(abbruch);
        return apps.Where(a => freigaben.FirstOrDefault(f => f.LernappId == a.Id) is { } f && (Gehostet(a.Einbindung) || f.AuftragsverarbeitungLiegtVor))
            .Select(a => (a.Id, a.Name, a.Einbindung)).ToList();
    }

    public async Task<Guid> EinsetzenAsync(Guid appId, Guid lerngruppe, string titel, string auftrag, (string Name, byte[] Daten)? vorlage = null,
        CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Lernapps, new Gegenstandsbereich(ausfuehrung.Schule, [lerngruppe]), abbruch);
        if (!(await VerfuegbarAsync(abbruch)).Any(a => a.Id == appId))
        {
            throw new FachlicherFehler("NICHT_FREIGEGEBEN", "Dieses Werkzeug ist nicht freigegeben („App-Katalog“ der Unterrichts-Apps: Freigabe, bei externen Apps mit Vertrag zur Auftragsverarbeitung).");
        }

        var app = await db.Q<Lernapp>().SingleAsync(a => a.Id == appId, abbruch);
        if (app.Einbindung == Einbindung.H5P && vorlage is null)
        {
            throw new FachlicherFehler("VORLAGE_FEHLT", "Für H5P bitte ein H5P-Paket (.h5p) als Vorlage hochladen.");
        }

        if (string.IsNullOrWhiteSpace(titel))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Bitte einen Titel angeben.");
        }

        var v = vorgaenge.Neu("Werkzeug eingesetzt");
        Guid? inhalt = null;
        if (vorlage is { } x)
        {
            inhalt = await InhaltAsync(x.Daten, abbruch);
        }

        var e = new Werkzeugeinsatz
        {
            SchuleId = ausfuehrung.Schule, LernappId = appId, LerngruppeId = lerngruppe, PersonId = ausfuehrung.Person, Titel = titel.Trim(),
            Auftrag = (auftrag ?? "").Trim(), VorlageInhaltId = inhalt, Beginn = ausfuehrung.Jetzt, VorgangId = v.Id,
        };
        db.Add(e);
        vorgaenge.Bezug(v, nameof(Werkzeugeinsatz), e.Id);
        if (!await db.Gueltig<Lernappnutzung>(ausfuehrung.Heute).AnyAsync(n => n.LernappId == appId && n.LerngruppeId == lerngruppe, abbruch))
        {
            db.Add(Zeitachse.Erfassen(new Lernappnutzung { LernappId = appId, LerngruppeId = lerngruppe }, ausfuehrung.Heute, null, v));
        }

        await db.SaveChangesAsync(abbruch);
        return e.Id;
    }

    private async Task<Guid> InhaltAsync(byte[] daten, CancellationToken abbruch)
    {
        if (daten.Length is 0 or > HoechstGroesse)
        {
            throw new FachlicherFehler("ZU_GROSS", $"Vorlagen sind höchstens {HoechstGroesse / 1024 / 1024} MB groß und nicht leer.");
        }

        var pruefsumme = Convert.ToHexStringLower(SHA256.HashData(daten));
        var inhalt = await db.Q<Dateiinhalt>().FirstOrDefaultAsync(i => i.SchuleId == ausfuehrung.Schule && i.Pruefsumme == pruefsumme, abbruch);
        if (inhalt is null)
        {
            inhalt = new Dateiinhalt { SchuleId = ausfuehrung.Schule, Pruefsumme = pruefsumme, Groesse = daten.Length, Daten = daten };
            db.Add(inhalt);
        }

        return inhalt.Id;
    }

    public async Task BeendenAsync(Guid einsatzId, CancellationToken abbruch = default)
    {
        var e = await EigenerAsync(einsatzId, abbruch);
        if (e.Ende is null)
        {
            e.Ende = ausfuehrung.Jetzt;
            vorgaenge.Bezug(vorgaenge.Neu("Werkzeug beendet"), nameof(Werkzeugeinsatz), e.Id);
            await db.SaveChangesAsync(abbruch);
        }
    }

    private async Task<Werkzeugeinsatz> EigenerAsync(Guid id, CancellationToken abbruch)
    {
        var e = await db.Q<Werkzeugeinsatz>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Einsatz gibt es nicht.");
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Lernapps, new Gegenstandsbereich(ausfuehrung.Schule, [e.LerngruppeId]), abbruch);
        return e;
    }

    /// <summary>Einsätze: für Lehrkräfte die eigenen, für Kinder die offenen ihrer Lerngruppen.</summary>
    public async Task<IReadOnlyList<Werkzeugzeile>> EinsaetzeAsync(CancellationToken abbruch = default)
    {
        var ich = ausfuehrung.Person;
        var gruppen = await plan.LerngruppenVonAsync(ich, ausfuehrung.Heute, abbruch);
        var liste = await db.Q<Werkzeugeinsatz>().Where(e => e.SchuleId == ausfuehrung.Schule && (e.PersonId == ich || e.Ende == null && gruppen.Contains(e.LerngruppeId)))
            .OrderByDescending(e => e.Beginn).Take(50).ToListAsync(abbruch);
        var apps = await db.Q<Lernapp>().Where(a => a.SchuleId == ausfuehrung.Schule).ToDictionaryAsync(a => a.Id, abbruch);
        var namen = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).ToDictionaryAsync(a => a.LerngruppeId, a => a.Name, abbruch);
        var ids = liste.Select(e => e.Id).ToList();
        var abgaben = await db.Q<Werkzeugabgabe>().Where(a => ids.Contains(a.WerkzeugeinsatzId)).GroupBy(a => a.WerkzeugeinsatzId)
            .Select(g => new { g.Key, N = g.Select(a => a.PersonId).Distinct().Count() }).ToDictionaryAsync(x => x.Key, x => x.N, abbruch);
        var zeilen = new List<Werkzeugzeile>();
        foreach (var e in liste)
        {
            var eigen = e.PersonId == ich;
            var mitglieder = eigen ? (await plan.MitgliederAsync(e.LerngruppeId, ausfuehrung.Heute, abbruch)).Count : 0;
            zeilen.Add(new(e.Id, e.Titel, e.Auftrag, apps[e.LernappId].Name, apps[e.LernappId].Einbindung, namen.GetValueOrDefault(e.LerngruppeId), e.Beginn, e.Ende is null,
                eigen ? abgaben.GetValueOrDefault(e.Id) : 0, mitglieder));
        }

        return zeilen;
    }

    // ---------- Öffnen und speichern ----------

    private async Task<(Werkzeugeinsatz E, Lernapp App, bool Lehrkraft)> ZugangAsync(Guid id, CancellationToken abbruch)
    {
        var e = await db.Q<Werkzeugeinsatz>().SingleOrDefaultAsync(x => x.Id == id && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diesen Einsatz gibt es nicht.");
        var app = await db.Q<Lernapp>().SingleAsync(a => a.Id == e.LernappId, abbruch);
        var lehrkraft = (await rechte.PruefenAsync(Taetigkeit.Erfassen, Datenkategorie.Lernapps, new Gegenstandsbereich(ausfuehrung.Schule, [e.LerngruppeId]), abbruch)).Erlaubt;
        if (!lehrkraft && !(await plan.MitgliederAsync(e.LerngruppeId, ausfuehrung.Heute, abbruch)).Contains(ausfuehrung.Person))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Dieses Werkzeug ist für eine andere Lerngruppe.");
        }

        return (e, app, lehrkraft);
    }

    public async Task<Werkzeugstart> OeffnenAsync(Guid id, CancellationToken abbruch = default)
    {
        var (e, app, lehrkraft) = await ZugangAsync(id, abbruch);
        var letzte = await LetzteAbgabeAsync(e.Id, ausfuehrung.Person, abbruch);
        return new Werkzeugstart(e.Id, e.Titel, e.Auftrag, app.Einbindung, lehrkraft, e.Ende is null, e.VorlageInhaltId is not null, letzte is not null,
            letzte?.Punkte, letzte?.Hoechstpunkte);
    }

    private Task<Werkzeugabgabe?> LetzteAbgabeAsync(Guid einsatz, Guid person, CancellationToken abbruch) =>
        (from a in db.Q<Werkzeugabgabe>().Where(a => a.WerkzeugeinsatzId == einsatz && a.PersonId == person)
         join v in db.Q<Dateiversion>() on a.DateiversionId equals v.Id
         orderby a.Zeitpunkt descending, v.Nummer descending
         select a).FirstOrDefaultAsync(abbruch);

    public async Task<byte[]?> VorlageAsync(Guid id, CancellationToken abbruch = default)
    {
        var (e, _, _) = await ZugangAsync(id, abbruch);
        return e.VorlageInhaltId is { } i ? await db.Q<Dateiinhalt>().Where(x => x.Id == i).Select(x => x.Daten).SingleAsync(abbruch) : null;
    }

    /// <summary>Eigener letzter Stand (zum Weiterarbeiten); die Lehrkraft holt Stände der Kinder über <see cref="AbgabeAsync"/>.</summary>
    public async Task<byte[]?> StandAsync(Guid id, CancellationToken abbruch = default)
    {
        var (e, _, _) = await ZugangAsync(id, abbruch);
        return await LetzteAbgabeAsync(e.Id, ausfuehrung.Person, abbruch) is { } a ? await DatenAsync(a.DateiversionId, abbruch) : null;
    }

    private async Task<byte[]> DatenAsync(Guid versionId, CancellationToken abbruch) =>
        await (from v in db.Q<Dateiversion>().Where(v => v.Id == versionId)
               join i in db.Q<Dateiinhalt>() on v.DateiinhaltId equals i.Id
               select i.Daten).SingleAsync(abbruch);

    /// <summary>
    /// Stand speichern (FA-1428): als Datei im persönlichen Ordner des Kindes („Werkzeuge/Titel“, jede Speicherung eine neue Version) und als
    /// Abgabe für die Lehrkraft; bei H5P mit Punkten. Nach dem Ende des Einsatzes nur noch für die eigene Ablage, nicht als Abgabe.
    /// </summary>
    public async Task SpeichernAsync(Guid id, byte[] daten, string inhaltstyp, decimal? punkte = null, decimal? hoechstpunkte = null, CancellationToken abbruch = default)
    {
        var (e, app, _) = await ZugangAsync(id, abbruch);
        if (daten.Length is 0 or > HoechstGroesse)
        {
            throw new FachlicherFehler("ZU_GROSS", "Der Stand ist leer oder zu groß.");
        }

        if (punkte is < 0 || hoechstpunkte is < 0 || punkte > hoechstpunkte)
        {
            throw new FachlicherFehler("ANGABE_UNGUELTIG", "Punkte zwischen 0 und Höchstpunktzahl.");
        }

        var wurzel = (await dateien.WurzelnAsync(abbruch)).First(o => o.Art == Ordnerart.Persoenlich).Id;
        var ordner = await db.Q<Ordner>().Where(o => o.ElternordnerId == wurzel && o.Name == Ordnername).Select(o => (Guid?)o.Id).FirstOrDefaultAsync(abbruch)
                     ?? await dateien.UnterordnerAsync(wurzel, Ordnername, abbruch);
        var endung = app.Einbindung switch { Einbindung.GeoGebra => ".ggb", Einbindung.Excalidraw => ".excalidraw", Einbindung.H5P => ".h5p-ergebnis.json", _ => ".dat" };
        var name = string.Concat(e.Titel.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' ? c : '_')).Trim() + endung;
        var datei = await dateien.HochladenAsync(ordner, name, daten, inhaltstyp, abbruch);
        if (e.Ende is not null)
        {
            return;
        }

        var version = await db.Q<Dateiversion>().Where(v => v.DateiId == datei).OrderByDescending(v => v.Nummer).Select(v => v.Id).FirstAsync(abbruch);
        db.Add(new Werkzeugabgabe
        {
            WerkzeugeinsatzId = e.Id, PersonId = ausfuehrung.Person, DateiversionId = version, Punkte = punkte, Hoechstpunkte = hoechstpunkte, Zeitpunkt = ausfuehrung.Jetzt,
        });
        await db.SaveChangesAsync(abbruch);
    }

    /// <summary>Abgaben der Lerngruppe für die Lehrkraft (letzter Stand je Kind); Kinder ohne Abgabe stehen mit leerem Zeitpunkt da.</summary>
    public async Task<IReadOnlyList<Abgabezeile>> AbgabenAsync(Guid id, CancellationToken abbruch = default)
    {
        var e = await EigenerAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, new Gegenstandsbereich(ausfuehrung.Schule, [e.LerngruppeId]), abbruch);
        var kinder = await plan.MitgliederAsync(e.LerngruppeId, ausfuehrung.Heute, abbruch);
        var namen = await verzeichnis.KurzAsync(kinder, ausfuehrung.Heute, abbruch);
        var abgaben = (await (from a in db.Q<Werkzeugabgabe>().Where(a => a.WerkzeugeinsatzId == e.Id)
                              join v in db.Q<Dateiversion>() on a.DateiversionId equals v.Id
                              select new { a, v.Nummer }).ToListAsync(abbruch))
            .GroupBy(x => x.a.PersonId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.a.Zeitpunkt).ThenByDescending(x => x.Nummer).First().a);
        return kinder.Select(k => abgaben.TryGetValue(k, out var a)
                ? new Abgabezeile(k, namen[k].Anzeigename, a.Zeitpunkt, a.Punkte, a.Hoechstpunkte, a.DateiversionId)
                : new Abgabezeile(k, namen[k].Anzeigename, null, null, null, null))
            .OrderBy(z => z.Name, StringComparer.CurrentCulture).ToList();
    }

    public async Task<byte[]> AbgabeAsync(Guid id, Guid versionId, CancellationToken abbruch = default)
    {
        var e = await EigenerAsync(id, abbruch);
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Leistung, new Gegenstandsbereich(ausfuehrung.Schule, [e.LerngruppeId]), abbruch);
        if (!await db.Q<Werkzeugabgabe>().AnyAsync(a => a.WerkzeugeinsatzId == e.Id && a.DateiversionId == versionId, abbruch))
        {
            throw new FachlicherFehler("UNBEKANNT", "Diese Abgabe gehört nicht zu diesem Einsatz.");
        }

        return await DatenAsync(versionId, abbruch);
    }

    // ---------- LTI 1.3 (SchulPerfekt als Plattform) ----------

    public async Task<Ltiwerkzeug?> LtiAsync(Guid appId, CancellationToken abbruch = default) =>
        await db.Q<Ltiwerkzeug>().FirstOrDefaultAsync(l => l.LernappId == appId, abbruch);

    /// <summary>LTI-Angaben einer App setzen (Systemverwaltung bzw. wer den Katalog pflegt); nur https.</summary>
    public async Task LtiEinrichtenAsync(Guid appId, string clientId, string deploymentId, string login, string ziel, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Aendern, Datenkategorie.Lernapps, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        if (string.IsNullOrWhiteSpace(clientId) || !Https(login) || !Https(ziel))
        {
            throw new FachlicherFehler("ANGABE_FEHLT", "Client-Kennung sowie Anmeldestart und Startadresse (https) des Werkzeugs angeben.");
        }

        var app = await db.Q<Lernapp>().SingleAsync(a => a.Id == appId && a.SchuleId == ausfuehrung.Schule, abbruch);
        app.Einbindung = Einbindung.Lti13;
        var l = await LtiAsync(appId, abbruch);
        if (l is null)
        {
            l = new Ltiwerkzeug { LernappId = appId };
            db.Add(l);
        }

        (l.ClientId, l.DeploymentId, l.LoginAdresse, l.ZielAdresse) = (clientId.Trim(), string.IsNullOrWhiteSpace(deploymentId) ? "1" : deploymentId.Trim(), login.Trim(), ziel.Trim());
        vorgaenge.Bezug(vorgaenge.Neu("LTI-Anbindung eingerichtet"), nameof(Lernapp), appId);
        await db.SaveChangesAsync(abbruch);
    }

    private static bool Https(string s) => Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;

    public string Aussteller => adresse.Basis.ToString().TrimEnd('/');

    /// <summary>Schritt 1 (FA-1429): Anmeldestart beim Werkzeug; login_hint bindet den Start an diese Person und diesen Einsatz (signiert, 5 Minuten).</summary>
    public async Task<Ltistart> LtiStartenAsync(Guid id, CancellationToken abbruch = default)
    {
        var (e, app, _) = await ZugangAsync(id, abbruch);
        var lti = await LtiAsync(app.Id, abbruch) ?? throw new FachlicherFehler("NICHT_EINGERICHTET", "Für diese App fehlt die LTI-Anbindung („App-Katalog“ der Unterrichts-Apps).");
        var hinweis = await HinweisAsync($"{ausfuehrung.Person:N}.{e.Id:N}.{ausfuehrung.Jetzt.ToUnixTimeSeconds()}", abbruch);
        return new Ltistart(lti.LoginAdresse, new Dictionary<string, string>
        {
            ["iss"] = Aussteller, ["login_hint"] = hinweis, ["lti_message_hint"] = e.Id.ToString("N"), ["target_link_uri"] = lti.ZielAdresse,
            ["client_id"] = lti.ClientId, ["lti_deployment_id"] = lti.DeploymentId,
        });
    }

    private async Task<string> HinweisAsync(string inhalt, CancellationToken abbruch)
    {
        var rsa = await SchluesselAsync(abbruch);
        var sig = rsa.Schluessel.SignData(Encoding.UTF8.GetBytes(inhalt), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{inhalt}.{B64(sig)}";
    }

    /// <summary>
    /// Schritt 2 (FA-1429): Authentifizierungsanfrage des Werkzeugs beantworten. Prüft Client, Rücksprungadresse, login_hint (gleiche Person,
    /// nicht abgelaufen) und Rechte; liefert ein signiertes id_token (RS256) mit Pseudonym, Rolle, Kontext und Ressourcen-Link.
    /// </summary>
    public async Task<Ltiantwort> LtiAntwortenAsync(IReadOnlyDictionary<string, string> anfrage, CancellationToken abbruch = default)
    {
        string Feld(string n) => anfrage.TryGetValue(n, out var w) && !string.IsNullOrEmpty(w) ? w : throw new FachlicherFehler("LTI_ANFRAGE", $"LTI: „{n}“ fehlt.");
        if (Feld("scope") != "openid" || Feld("response_type") != "id_token" || Feld("response_mode") != "form_post")
        {
            throw new FachlicherFehler("LTI_ANFRAGE", "LTI: ungültige Anfrage (scope, response_type, response_mode).");
        }

        var teile = Feld("login_hint").Split('.');
        if (teile.Length != 4 || !Guid.TryParse(teile[0], out var person) || !Guid.TryParse(teile[1], out var einsatz) || !long.TryParse(teile[2], out var zeit))
        {
            throw new FachlicherFehler("LTI_ANFRAGE", "LTI: login_hint ungültig.");
        }

        var rsa = await SchluesselAsync(abbruch);
        if (!rsa.Schluessel.VerifyData(Encoding.UTF8.GetBytes(string.Join('.', teile[..3])), Entb64(teile[3]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            || person != ausfuehrung.Person || ausfuehrung.Jetzt - DateTimeOffset.FromUnixTimeSeconds(zeit) > Anmeldefrist)
        {
            throw new FachlicherFehler("LTI_ANMELDUNG", "LTI: Anmeldung abgelaufen oder für eine andere Person – bitte das Werkzeug neu starten.");
        }

        var (e, app, lehrkraft) = await ZugangAsync(einsatz, abbruch);
        var lti = await LtiAsync(app.Id, abbruch) ?? throw new FachlicherFehler("NICHT_EINGERICHTET", "LTI nicht eingerichtet.");
        if (Feld("client_id") != lti.ClientId || Feld("redirect_uri") != lti.ZielAdresse)
        {
            throw new FachlicherFehler("LTI_ANFRAGE", "LTI: Client oder Rücksprungadresse stimmt nicht mit der Anbindung überein.");
        }

        var freigabe = await db.Gueltig<Lernappfreigabe>(ausfuehrung.Heute).FirstOrDefaultAsync(f => f.LernappId == app.Id, abbruch);
        if (freigabe is not { AuftragsverarbeitungLiegtVor: true })
        {
            throw new FachlicherFehler("KEIN_AV_VERTRAG", "Ohne Vertrag zur Auftragsverarbeitung werden keine Angaben an die App übermittelt.");
        }

        var vorname = freigabe.VornameErlaubt ? (await verzeichnis.KurzAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch)).Vorname : null;
        var gruppe = await db.Gueltig<Lerngruppenangaben>(ausfuehrung.Heute).Where(a => a.LerngruppeId == e.LerngruppeId).Select(a => a.Name).FirstAsync(abbruch);
        var jetzt = Realzeit.Jetzt; // Gültigkeit prüft das Werkzeug gegen die echte Uhr (FK-14 R6)
        var claims = Ltitoken.Claims(Aussteller, lti.ClientId, lti.DeploymentId, "sc-" + Pseudonym.Kurz(ausfuehrung.Person, app.Id), vorname, Feld("nonce"), lehrkraft,
            Pseudonym.Kurz(e.LerngruppeId, app.Id), gruppe, e.Id.ToString("N"), e.Titel, lti.ZielAdresse, jetzt);
        var token = Ltitoken.Signieren(claims, rsa.Kennung, rsa.Schluessel);
        await protokoll.SchreibenAsync(Domain.Betrieb.Protokollart.Lesezugriff, ausfuehrung.Schule, ausfuehrung.KontoId, nameof(Lernapp), app.Id,
            $"LTI-Start „{app.Name}“ ({(lehrkraft ? "Lehrkraft" : "Lernende")}, {(vorname is null ? "nur Pseudonym" : "mit Vorname")})", abbruch);
        return new Ltiantwort(lti.ZielAdresse, token, anfrage.GetValueOrDefault("state"));
    }

    /// <summary>Öffentliche Schlüssel der Schule als JWKS (für Werkzeuge, die das id_token prüfen).</summary>
    public async Task<object> JwksAsync(CancellationToken abbruch = default)
    {
        var (kennung, rsa) = await SchluesselAsync(abbruch);
        var p = rsa.ExportParameters(false);
        return new { keys = new[] { new { kty = "RSA", alg = "RS256", use = "sig", kid = kennung, n = B64(p.Modulus!), e = B64(p.Exponent!) } } };
    }

    private async Task<(string Kennung, RSA Schluessel)> SchluesselAsync(CancellationToken abbruch)
    {
        var k = await db.Q<Ltischluessel>().Where(x => x.SchuleId == ausfuehrung.Schule).OrderByDescending(x => x.Erstellt).FirstOrDefaultAsync(abbruch);
        var rsa = RSA.Create(2048);
        if (k is null)
        {
            k = new Ltischluessel
            {
                SchuleId = ausfuehrung.Schule, Kennung = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8)), OeffentlicherSchluessel = rsa.ExportSubjectPublicKeyInfo(),
                SchluesselVerschluesselt = schluessel.Verschluesseln(rsa.ExportPkcs8PrivateKey()), Erstellt = ausfuehrung.Jetzt,
            };
            db.Add(k);
            vorgaenge.Neu("LTI-Schlüssel der Schule erzeugt", Umkehrbarkeit.NurKorrigierbar);
            await db.SaveChangesAsync(abbruch);
            return (k.Kennung, rsa);
        }

        rsa.ImportPkcs8PrivateKey(schluessel.Entschluesseln(k.SchluesselVerschluesselt), out _);
        return (k.Kennung, rsa);
    }

    internal static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal static byte[] Entb64(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}

/// <summary>id_token für LTI 1.3 (Resource Link Launch): Claims nach IMS-Spezifikation, Signatur RS256. Rein und testbar.</summary>
public static class Ltitoken
{
    private const string Lti = "https://purl.imsglobal.org/spec/lti/claim/";

    public static Dictionary<string, object> Claims(string iss, string aud, string deployment, string sub, string? vorname, string nonce, bool lehrkraft,
        string kontextId, string kontext, string linkId, string titel, string ziel, DateTimeOffset jetzt)
    {
        var c = new Dictionary<string, object>
        {
            ["iss"] = iss, ["aud"] = aud, ["sub"] = sub, ["nonce"] = nonce, ["iat"] = jetzt.ToUnixTimeSeconds(), ["exp"] = jetzt.AddMinutes(5).ToUnixTimeSeconds(),
            [Lti + "message_type"] = "LtiResourceLinkRequest", [Lti + "version"] = "1.3.0", [Lti + "deployment_id"] = deployment, [Lti + "target_link_uri"] = ziel,
            [Lti + "roles"] = new[] { lehrkraft ? "http://purl.imsglobal.org/vocab/lis/v2/membership#Instructor" : "http://purl.imsglobal.org/vocab/lis/v2/membership#Learner" },
            [Lti + "resource_link"] = new Dictionary<string, string> { ["id"] = linkId, ["title"] = titel },
            [Lti + "context"] = new Dictionary<string, object> { ["id"] = kontextId, ["label"] = kontext, ["type"] = new[] { "http://purl.imsglobal.org/vocab/lis/v2/course#CourseOffering" } },
            [Lti + "launch_presentation"] = new Dictionary<string, string> { ["document_target"] = "window", ["locale"] = "de-DE" },
        };
        if (vorname is not null)
        {
            c["given_name"] = vorname;
        }

        return c;
    }

    public static string Signieren(IReadOnlyDictionary<string, object> claims, string kid, RSA schluessel)
    {
        var kopf = WerkzeugDienst.B64(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT", kid }));
        var inhalt = WerkzeugDienst.B64(JsonSerializer.SerializeToUtf8Bytes(claims));
        var sig = schluessel.SignData(Encoding.ASCII.GetBytes($"{kopf}.{inhalt}"), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return $"{kopf}.{inhalt}.{WerkzeugDienst.B64(sig)}";
    }

    /// <summary>Prüft Signatur und liest die Claims (für Tests und Selbstprüfung).</summary>
    public static JsonElement? Pruefen(string token, RSA oeffentlich)
    {
        var t = token.Split('.');
        if (t.Length != 3 || !oeffentlich.VerifyData(Encoding.ASCII.GetBytes($"{t[0]}.{t[1]}"), WerkzeugDienst.Entb64(t[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
        {
            return null;
        }

        return JsonDocument.Parse(WerkzeugDienst.Entb64(t[1])).RootElement;
    }
}
