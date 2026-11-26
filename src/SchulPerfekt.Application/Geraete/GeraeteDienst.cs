using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;

namespace SchulPerfekt.Application.Geraete;

/// <summary>Kennung der Geräte-App für die QR-Code-Einrichtung von Android Enterprise (Paket, Verwaltungs-Empfänger, Prüfsumme des Signaturzertifikats).</summary>
public sealed record GeraeteApp(
    string Paket = "de.schulperfekt.geraete",
    string Empfaenger = "de.schulperfekt.geraete/.Verwaltungsempfaenger",
    string? Downloadadresse = null,
    string? SignaturPruefsumme = null,
    bool ZertifikatPflicht = false);

public sealed record Einrichtungsauftrag(Guid CodeId, string Code, string QrInhalt, DateTimeOffset Ablauf);

public sealed record Einrichtungsanfrage(string Code, string OeffentlicherSchluessel, string Besitznachweis, string? Seriennummer, string? AndroidVersion, string? AppVersion);

/// <summary>Antwort an die Geräte-App nach der Einrichtung; das Token wird nur hier einmal im Klartext übertragen.</summary>
public sealed record Geraeteeinrichtung(Guid GeraetId, string Token, string Zertifikat, string CaZertifikat, string Bezeichnung);

public sealed record Befehlszeile(Guid BefehlId, Geraetebefehlsart Art, string? Parameter);

/// <summary>
/// Gültige Richtlinie eines Geräts, zur Laufzeit abgeleitet aus Eigentumsmodell und Befehlsfolge (nichts davon wird als Kopie gespeichert).
/// </summary>
public sealed record Geraeterichtlinie(Guid GeraetId, string Bezeichnung, Eigentumsmodell Eigentumsmodell, bool Gesperrt, string? Sperrtext, bool Pruefungsmodus,
    string? PruefungsApp, bool KameraAus, bool InstallierenAus, bool UsbDebuggingAus, int AbrufSekunden, IReadOnlyList<Befehlszeile> Befehle, string Pruefwert,
    string? Unterrichtsprofil = null, IReadOnlyList<string>? ErlaubteApps = null, string? FokusApp = null);

/// <summary>Ist-Stand, den die Geräte-App nach jedem Abruf zurückmeldet.</summary>
public sealed record Geraetebericht(string RichtlinienPruefwert, bool DeviceOwner, bool Gesperrt, bool Kiosk, string? AndroidVersion, string? AppVersion,
    IReadOnlyList<Guid> AusgefuehrteBefehle);

public sealed record Geraetezeile(Guid GeraetId, string Bezeichnung, Eigentumsmodell Eigentumsmodell, string? Seriennummer, Guid? PersonId, string? Person,
    DateTimeOffset? LetzterKontakt, bool Eingerichtet, bool Gesperrt, bool Pruefungsmodus, int OffeneBefehle, IReadOnlyList<string> Abweichungen);

/// <summary>
/// Eigene Geräteverwaltung für Android (FA-1501, FA-1504–FA-1507, FA-1515, FA-1517, FA-1521): Einrichtungscode für die QR-Einrichtung,
/// Gerätezertifikat aus der Schul-CA, Richtlinie und Befehle per Abruf, Ist-Stand-Meldung, Zuordnung und Rückgabe.
/// </summary>
public sealed class GeraeteDienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, Signaturdienst signatur,
    Personenverzeichnis verzeichnis, Oberflaechenadresse adresse, GeraeteApp app, Geraetesignal signal, Profilermittlung profile)
{
    /// <summary>Abrufabstand der Geräte-App, solange keine dauerhafte Verbindung besteht.</summary>
    public const int AbrufSekunden = 60;

    private static readonly TimeSpan OhneKontaktAb = TimeSpan.FromHours(24);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Herausforderung(string code) => $"SchulPerfekt-Geraeteeinrichtung:{code}";

    private Gegenstandsbereich Schule => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    public Task<Freigabe> DarfVerwaltenAsync(CancellationToken abbruch = default) =>
        rechte.PruefenAsync(Taetigkeit.Aendern, Datenkategorie.Geraete, Schule, abbruch);

    /// <summary>Fernlöschen außerhalb der Rückgabe ist eine Freigabe (zweiter Faktor, FK-01 R6).</summary>
    public Task<Freigabe> DarfLoeschenAsync(CancellationToken abbruch = default) =>
        rechte.PruefenAsync(Taetigkeit.Freigeben, Datenkategorie.Geraete, Schule, abbruch);

    /// <summary>Einmaligen Einrichtungscode erzeugen (24 Stunden gültig); der QR-Inhalt folgt dem Android-Enterprise-Format.</summary>
    public async Task<Einrichtungsauftrag> EinrichtungscodeAsync(string bezeichnung, Eigentumsmodell modell, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Geraete, Schule, abbruch);
        if (string.IsNullOrWhiteSpace(bezeichnung))
        {
            throw new FachlicherFehler("BEZEICHNUNG_FEHLT", "Bitte eine Bezeichnung angeben (z. B. „Tablet 3b-07“ oder die Inventarnummer).");
        }

        var code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(10));
        var v = vorgaenge.Neu("Geräte-Einrichtungscode erzeugt", Umkehrbarkeit.NurKorrigierbar);
        var e = new Einrichtungscode
        {
            SchuleId = ausfuehrung.Schule,
            Pruefwert = Pruefwerte.Von(Encoding.UTF8.GetBytes(code)),
            Bezeichnung = bezeichnung.Trim(),
            Eigentumsmodell = modell,
            Ablauf = ausfuehrung.Jetzt.AddHours(24),
            VorgangId = v.Id,
        };
        db.Add(e);
        await db.SaveChangesAsync(abbruch);
        return new(e.Id, code, QrInhalt(code), e.Ablauf);
    }

    /// <summary>
    /// Ein Einrichtungscode für eine ganze Lieferung (FA-1532, „Zero-Touch“ über einen QR-Code je Ziel): 14 Tage gültig, jedes erwartete Gerät richtet
    /// sich damit selbst ein – Inventarnummer, Koffer bzw. Lerngruppe und Profil folgen aus der Lieferung, ohne Einzelklicks.
    /// </summary>
    public async Task<Einrichtungsauftrag> LieferungscodeAsync(Guid lieferungId, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Geraete, Schule, abbruch);
        var l = await db.Q<Geraetelieferung>().SingleOrDefaultAsync(x => x.Id == lieferungId && x.SchuleId == ausfuehrung.Schule, abbruch)
                ?? throw new FachlicherFehler("UNBEKANNT", "Diese Lieferung gibt es nicht.");
        var code = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(10));
        var v = vorgaenge.Neu("Einrichtungscode für eine Lieferung erzeugt", Umkehrbarkeit.NurKorrigierbar);
        vorgaenge.Bezug(v, nameof(Geraetelieferung), l.Id);
        var e = new Einrichtungscode
        {
            SchuleId = ausfuehrung.Schule, Pruefwert = Pruefwerte.Von(Encoding.UTF8.GetBytes(code)), Bezeichnung = $"Lieferung {l.Lieferschein}",
            Eigentumsmodell = l.Eigentumsmodell, Ablauf = ausfuehrung.Jetzt.AddDays(14), VorgangId = v.Id, GeraetelieferungId = l.Id,
        };
        db.Add(e);
        await db.SaveChangesAsync(abbruch);
        return new(e.Id, code, QrInhalt(code), e.Ablauf);
    }

    /// <summary>QR-Inhalt für die Einrichtung nach Werkseinstellung (sechsmal auf den Startbildschirm tippen, dann QR scannen).</summary>
    public string QrInhalt(string code)
    {
        var inhalt = new Dictionary<string, object>
        {
            ["android.app.extra.PROVISIONING_DEVICE_ADMIN_COMPONENT_NAME"] = app.Empfaenger,
            ["android.app.extra.PROVISIONING_DEVICE_ADMIN_PACKAGE_DOWNLOAD_LOCATION"] = app.Downloadadresse ?? adresse.Absolut("geraete/schulperfekt-geraete.apk"),
            ["android.app.extra.PROVISIONING_LEAVE_ALL_SYSTEM_APPS_ENABLED"] = true,
            ["android.app.extra.PROVISIONING_ADMIN_EXTRAS_BUNDLE"] = new Dictionary<string, string> { ["server"] = adresse.Basis.ToString(), ["code"] = code },
        };
        if (app.SignaturPruefsumme is { } p)
        {
            inhalt["android.app.extra.PROVISIONING_DEVICE_ADMIN_SIGNATURE_CHECKSUM"] = p;
        }

        return JsonSerializer.Serialize(inhalt);
    }

    /// <summary>
    /// Einrichtung durch die Geräte-App (ohne Anmeldung, nur mit Einrichtungscode): Besitznachweis prüfen, Gerät anlegen, Zertifikat ausstellen,
    /// Token erzeugen. Der Code ist danach verbraucht.
    /// </summary>
    public async Task<Geraeteeinrichtung> EinrichtenAsync(Einrichtungsanfrage anfrage, CancellationToken abbruch = default)
    {
        var pruefwert = Pruefwerte.Von(Encoding.UTF8.GetBytes(anfrage.Code.Trim().ToLowerInvariant()));
        var code = await db.Q<Einrichtungscode>().SingleOrDefaultAsync(c => c.Pruefwert == pruefwert, abbruch)
                   ?? throw new FachlicherFehler("CODE_UNBEKANNT", "Dieser Einrichtungscode ist unbekannt. Bitte in SchulPerfekt unter „Geräte“ einen neuen erzeugen.");
        Geraeteerwartung? erwartet = null;
        Geraetelieferung? lieferung = null;
        if (code.GeraetelieferungId is { } lid)
        {
            // Massenaufnahme (FA-1532): ein Code für die ganze Lieferung; die Seriennummer muss zu einem erwarteten Gerät passen
            lieferung = await db.Q<Geraetelieferung>().SingleAsync(l => l.Id == lid, abbruch);
            var sn = anfrage.Seriennummer?.Trim() ?? "";
            erwartet = await db.Q<Geraeteerwartung>().FirstOrDefaultAsync(e => e.GeraetelieferungId == lid && e.Seriennummer == sn, abbruch)
                       ?? throw new FachlicherFehler("NICHT_ERWARTET", $"Die Seriennummer „{sn}“ gehört nicht zu dieser Lieferung. Bitte Lieferschein prüfen.");
            if (erwartet.GeraetId is not null)
            {
                throw new FachlicherFehler("SCHON_EINGERICHTET", $"Das Gerät „{erwartet.Inventarnummer}“ ist schon eingerichtet; zum Neueinrichten erst zurücksetzen.");
            }
        }
        else if (code.EingeloestFuerGeraetId is not null)
        {
            throw new FachlicherFehler("CODE_VERBRAUCHT", "Dieser Einrichtungscode wurde schon verwendet. Jeder Code gilt für genau ein Gerät.");
        }

        if (code.Ablauf < ausfuehrung.Jetzt)
        {
            throw new FachlicherFehler("CODE_ABGELAUFEN", "Dieser Einrichtungscode ist abgelaufen (24 Stunden). Bitte einen neuen erzeugen.");
        }

        byte[] spki, nachweis;
        try
        {
            spki = Convert.FromBase64String(anfrage.OeffentlicherSchluessel);
            nachweis = Convert.FromBase64String(anfrage.Besitznachweis);
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(spki, out _);
            if (!ecdsa.VerifyData(Encoding.UTF8.GetBytes(Herausforderung(anfrage.Code.Trim().ToLowerInvariant())), nachweis, HashAlgorithmName.SHA256,
                    DSASignatureFormat.Rfc3279DerSequence))
            {
                throw new FachlicherFehler("BESITZNACHWEIS_UNGUELTIG", "Der Geräteschlüssel konnte nicht bestätigt werden.");
            }
        }
        catch (Exception e) when (e is FormatException or CryptographicException)
        {
            throw new FachlicherFehler("SCHLUESSEL_UNGUELTIG", "Der Geräteschlüssel hat kein gültiges Format (erwartet: EC P-256, SPKI, Base64).");
        }

        ausfuehrung.SchuleId = code.SchuleId;
        ausfuehrung.Kanal = Kanal.Geraet;
        ausfuehrung.Regel = "Geräte-App";
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var g = new Geraet
        {
            SchuleId = code.SchuleId,
            Bezeichnung = erwartet?.Inventarnummer ?? code.Bezeichnung,
            Eigentumsmodell = lieferung?.Eigentumsmodell ?? code.Eigentumsmodell,
            Inventarnummer = erwartet?.Inventarnummer,
            Modell = lieferung?.Modell,
            Plattform = lieferung?.Plattform ?? Plattform.Android,
            Seriennummer = string.IsNullOrWhiteSpace(anfrage.Seriennummer) ? null : anfrage.Seriennummer.Trim(),
            TokenPruefwert = Pruefwerte.Von(Encoding.UTF8.GetBytes(token)),
            LetzterKontakt = ausfuehrung.Jetzt,
        };
        var (zert, ca) = await signatur.GeraetezertifikatAsync(code.SchuleId, g.Id, g.Bezeichnung, spki, abbruch);
        g.Zertifikat = zert;
        db.Add(g);
        var v = vorgaenge.Neu("Gerät eingerichtet", Umkehrbarkeit.NurKorrigierbar);
        vorgaenge.Bezug(v, nameof(Geraet), g.Id);
        if (erwartet is not null && lieferung is not null)
        {
            erwartet.GeraetId = g.Id;
            if (lieferung.GeraetepoolId is not null || lieferung.LerngruppeId is not null)
            {
                db.Add(Zeitachse.Erfassen(new Geraetezuordnung { GeraetId = g.Id, GeraetepoolId = lieferung.GeraetepoolId, LerngruppeId = lieferung.LerngruppeId },
                    ausfuehrung.Heute, null, v));
            }
        }
        else
        {
            code.EingeloestFuerGeraetId = g.Id;
        }
        db.Add(new Geraetemeldung
        {
            GeraetId = g.Id, Zeitpunkt = ausfuehrung.Jetzt, RichtlinienPruefwert = string.Empty, DeviceOwner = true, AndroidVersion = anfrage.AndroidVersion,
            AppVersion = anfrage.AppVersion,
        });
        await db.SaveChangesAsync(abbruch);
        return new(g.Id, $"{g.Id:N}.{token}", Convert.ToBase64String(zert), Convert.ToBase64String(ca), g.Bezeichnung);
    }

    /// <summary>
    /// Anmeldung der Geräte-App mit Token „GeraetId.Geheimnis“; setzt Schule und Kanal für die folgenden Aufrufe. Hat die TLS-Verbindung ein
    /// Gerätezertifikat (mTLS über nginx, Fahrplan I6), muss es das bei der Einrichtung ausgestellte dieses Geräts sein – ein gestohlenes Token
    /// allein reicht dann nicht. Mit „Geraete:ZertifikatPflicht“ ist das Zertifikat Pflicht.
    /// </summary>
    public async Task<Geraet> AnmeldenAsync(string? token, byte[]? vorgelegtesZertifikat = null, CancellationToken abbruch = default)
    {
        var teile = token?.Split('.', 2);
        if (teile is not { Length: 2 } || !Guid.TryParseExact(teile[0], "N", out var id))
        {
            throw new FachlicherFehler("GERAET_UNBEKANNT", "Gerät nicht angemeldet.");
        }

        var g = await db.Q<Geraet>().SingleOrDefaultAsync(x => x.Id == id, abbruch);
        var erwartet = g?.TokenPruefwert;
        var ist = Pruefwerte.Von(Encoding.UTF8.GetBytes(teile[1]));
        if (g is null || erwartet is null || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(erwartet), Encoding.ASCII.GetBytes(ist)))
        {
            throw new FachlicherFehler("GERAET_UNBEKANNT", "Gerät nicht angemeldet oder zurückgesetzt. Bitte neu einrichten.");
        }

        ZertifikatPruefen(g, vorgelegtesZertifikat).Sicherstellen();

        ausfuehrung.SchuleId = g.SchuleId;
        ausfuehrung.Kanal = Kanal.Geraet;
        ausfuehrung.Regel = "Geräte-App";
        return g;
    }

    /// <summary>Passt das vorgelegte Zertifikat zum Gerät? Verglichen wird das ganze Zertifikat (DER), ausgestellt bei der Einrichtung.</summary>
    public Freigabe ZertifikatPruefen(Geraet g, byte[]? vorgelegt)
    {
        if (vorgelegt is null)
        {
            return app.ZertifikatPflicht
                ? Freigabe.Nein("ZERTIFIKAT_FEHLT", "Die Verbindung trägt kein Gerätezertifikat. Die Geräte-App aktualisieren bzw. das Gerät neu einrichten.")
                : Freigabe.Ja;
        }

        return g.Zertifikat is { } z && CryptographicOperations.FixedTimeEquals(z, vorgelegt)
            ? Freigabe.Ja
            : Freigabe.Nein("ZERTIFIKAT_FREMD", "Das Gerätezertifikat gehört nicht zu diesem Gerät (Token und Zertifikat passen nicht zusammen).");
    }

    /// <summary>Zertifikate aller Schul-CAs als PEM (öffentlich): Vertrauensanker für nginx bei Gerätezertifikaten.</summary>
    public async Task<string> CaBuendelAsync(CancellationToken abbruch = default)
    {
        // jede Schule im Echtbetrieb braucht ihre CA, bevor nginx Gerätezertifikate prüfen kann (legt fehlende an, idempotent)
        var bisher = ausfuehrung.SchuleId;
        try
        {
            foreach (var schule in await db.Q<Domain.Mandanten.Schule>().Select(s => s.Id).ToListAsync(abbruch))
            {
                ausfuehrung.SchuleId = schule; // je Schule in deren Namen (Mandantentrennung)
                await signatur.SicherstellenAsync(schule, abbruch);
                await db.SaveChangesAsync(abbruch);
            }
        }
        finally
        {
            ausfuehrung.SchuleId = bisher;
        }

        var sb = new StringBuilder();
        foreach (var z in await db.Q<Domain.Dokumente.Zertifizierungsstelle>().Where(z => z.ErsetztDurchId == null).OrderBy(z => z.SchuleId).ThenBy(z => z.GueltigVon).Select(z => z.Zertifikat).ToListAsync(abbruch))
        {
            sb.Append(PemEncoding.WriteString("CERTIFICATE", z)).Append('\n');
        }

        return sb.ToString();
    }

    /// <summary>Richtlinie für das angemeldete Gerät; vermerkt den Kontakt.</summary>
    /// <summary>
    /// Richtlinie für das angemeldete Gerät; vermerkt den Kontakt. Mit <paramref name="wartenSekunden"/> wartet der Abruf (höchstens 30 s), bis ein Befehl
    /// vorliegt – so erreichen Sperre und Bildschirmübertragung das Gerät in Sekunden statt erst beim nächsten Abruf.
    /// </summary>
    public async Task<Geraeterichtlinie> RichtlinieAsync(Geraet g, int wartenSekunden = 0, CancellationToken abbruch = default)
    {
        g.LetzterKontakt = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
        var befehle = await BefehleAsync(g, abbruch);
        if (wartenSekunden > 0 && befehle.All(b => b.Ausgefuehrt is not null))
        {
            await signal.WartenAsync(g.Id, TimeSpan.FromSeconds(Math.Min(wartenSekunden, 30)), abbruch);
            befehle = await BefehleAsync(g, abbruch);
        }

        return Ableiten(g, befehle, await ProfilAsync(g, abbruch));
    }

    /// <summary>Befehle des Geräts; Bildschirmbefehle zu bereits beendeten Übertragungen gelten nicht mehr als offen.</summary>
    private async Task<List<Geraetebefehl>> BefehleAsync(Geraet g, CancellationToken abbruch)
    {
        var befehle = await db.Q<Geraetebefehl>().Where(b => b.GeraetId == g.Id).OrderBy(b => b.Erteilt).ToListAsync(abbruch);
        var bildschirm = befehle.Where(b => b.Ausgefuehrt is null && b.Art is Geraetebefehlsart.BildschirmSenden or Geraetebefehlsart.BildschirmZeigen)
            .Select(b => Guid.TryParse(b.Parameter, out var u) ? u : Guid.Empty).ToList();
        if (bildschirm.Count == 0)
        {
            return befehle;
        }

        var jetzt = ausfuehrung.Jetzt;
        var aktiv = await db.Q<Bildschirmuebertragung>().Where(u => bildschirm.Contains(u.Id) && u.BeendetUm == null && u.Ende > jetzt).Select(u => u.Id).ToListAsync(abbruch);
        return befehle.Where(b => !(b.Ausgefuehrt is null && b.Art is Geraetebefehlsart.BildschirmSenden or Geraetebefehlsart.BildschirmZeigen
                                    && !(Guid.TryParse(b.Parameter, out var u) && aktiv.Contains(u)))).ToList();
    }

    private async Task<Profilstand?> ProfilAsync(Geraet g, CancellationToken abbruch) =>
        (await profile.FuerGeraeteAsync([g], ausfuehrung.Heute, ausfuehrung.Jetzt, abbruch)).GetValueOrDefault(g.Id);

    /// <summary>
    /// Vorrang: Sperre, Prüfungsmodus, dann das Unterrichtsprofil (Bildschirme sperren, Fokus-App, freigegebene Apps). Ohne Profil keine
    /// App-Einschränkung (<see cref="Geraeterichtlinie.ErlaubteApps"/> leer = null).
    /// </summary>
    private static Geraeterichtlinie Ableiten(Geraet g, IReadOnlyList<Geraetebefehl> befehle, Profilstand? profil)
    {
        var sperre = befehle.LastOrDefault(b => b.Art is Geraetebefehlsart.Sperren or Geraetebefehlsart.Entsperren);
        var pruefung = befehle.LastOrDefault(b => b.Art is Geraetebefehlsart.Pruefungsmodus or Geraetebefehlsart.PruefungsmodusEnde);
        var verwaltet = g.Eigentumsmodell != Eigentumsmodell.Privatgeraet;
        profil = verwaltet ? profil : null;
        var gesperrt = sperre?.Art == Geraetebefehlsart.Sperren || profil?.BildschirmeSperren == true;
        var sperrtext = sperre?.Art == Geraetebefehlsart.Sperren ? sperre.Parameter : gesperrt ? "Bitte nach vorne schauen." : null;
        var imPruefungsmodus = pruefung?.Art == Geraetebefehlsart.Pruefungsmodus;
        var offen = befehle.Where(b => b.Ausgefuehrt is null).Select(b => new Befehlszeile(b.Id, b.Art, b.Parameter)).ToList();
        var zustand = new
        {
            gesperrt, sperrtext, imPruefungsmodus, app = imPruefungsmodus ? pruefung!.Parameter : null,
            kamera = imPruefungsmodus, installieren = verwaltet, usb = verwaltet, profil = profil?.Bezeichnung, apps = profil?.Pakete, fokus = profil?.FokusPaket,
        };
        var pruefwert = Pruefwerte.Von(JsonSerializer.SerializeToUtf8Bytes(zustand, Json))[..16];
        return new(g.Id, g.Bezeichnung, g.Eigentumsmodell, gesperrt, zustand.sperrtext, imPruefungsmodus, zustand.app, zustand.kamera, verwaltet, verwaltet,
            AbrufSekunden, offen, pruefwert, profil?.Bezeichnung, profil?.Pakete, profil?.FokusPaket);
    }

    /// <summary>Ist-Stand der App: ausgeführte Befehle quittieren; Meldung nur speichern, wenn sie sich vom letzten Stand unterscheidet.</summary>
    public async Task<Geraeterichtlinie> BerichtAsync(Geraet g, Geraetebericht bericht, CancellationToken abbruch = default)
    {
        var befehle = await BefehleAsync(g, abbruch);
        foreach (var b in befehle.Where(b => b.Ausgefuehrt is null && bericht.AusgefuehrteBefehle.Contains(b.Id)))
        {
            b.Ausgefuehrt = ausfuehrung.Jetzt;
            if (b.Art == Geraetebefehlsart.Zuruecksetzen)
            {
                // nach dem Zurücksetzen gilt das Token nicht mehr; das Gerät muss neu eingerichtet werden (FA-1507)
                g.TokenPruefwert = null;
                vorgaenge.Bezug(vorgaenge.Neu("Gerät zurückgesetzt", Umkehrbarkeit.NachAussenWirksam), nameof(Geraet), g.Id);
            }
        }

        var letzte = await db.Q<Geraetemeldung>().Where(m => m.GeraetId == g.Id).OrderByDescending(m => m.Zeitpunkt).FirstOrDefaultAsync(abbruch);
        if (letzte is null || letzte.RichtlinienPruefwert != bericht.RichtlinienPruefwert || letzte.DeviceOwner != bericht.DeviceOwner || letzte.Gesperrt != bericht.Gesperrt
            || letzte.Kiosk != bericht.Kiosk || letzte.AndroidVersion != bericht.AndroidVersion || letzte.AppVersion != bericht.AppVersion)
        {
            db.Add(new Geraetemeldung
            {
                GeraetId = g.Id, Zeitpunkt = ausfuehrung.Jetzt, RichtlinienPruefwert = bericht.RichtlinienPruefwert, DeviceOwner = bericht.DeviceOwner,
                Gesperrt = bericht.Gesperrt, Kiosk = bericht.Kiosk, AndroidVersion = bericht.AndroidVersion, AppVersion = bericht.AppVersion,
            });
        }

        g.LetzterKontakt = ausfuehrung.Jetzt;
        await db.SaveChangesAsync(abbruch);
        return Ableiten(g, befehle, await ProfilAsync(g, abbruch));
    }

    /// <summary>Ob ein Befehl für dieses Gerät möglich ist – mit Erklärung, wenn nicht (gesperrte Aktionen erklären).</summary>
    public async Task<Freigabe> DarfBefehlAsync(Geraet g, Geraetebefehlsart art, CancellationToken abbruch = default)
    {
        var recht = art == Geraetebefehlsart.Zuruecksetzen ? await DarfLoeschenAsync(abbruch) : await DarfVerwaltenAsync(abbruch);
        if (!recht.Erlaubt)
        {
            return recht;
        }

        if (g.AusgesondertAm is not null)
        {
            return Freigabe.Nein("AUSGESONDERT", $"Das Gerät ist seit {g.AusgesondertAm:dd.MM.yyyy} ausgesondert.");
        }

        if (g.TokenPruefwert is null)
        {
            return Freigabe.Nein("NICHT_EINGERICHTET", "Das Gerät ist nicht (mehr) eingerichtet; Befehle erreichen es nicht. Zuerst neu einrichten.");
        }

        if (g.Eigentumsmodell == Eigentumsmodell.Privatgeraet && art is Geraetebefehlsart.Sperren or Geraetebefehlsart.Pruefungsmodus)
        {
            return Freigabe.Nein("NUR_SCHULBEREICH", "Bei Privatgeräten verwaltet die Schule nur den Schulbereich (Arbeitsprofil); das ganze Gerät sperren oder in den "
                                                     + "Prüfungsmodus setzen geht nur bei Schul- und Leihgeräten (FA-1506).");
        }

        return Freigabe.Ja;
    }

    /// <summary>Befehl erteilen (Fernsperre, Prüfungsmodus, Zurücksetzen); das Gerät holt ihn beim nächsten Abruf (spätestens nach einer Minute).</summary>
    public async Task<NaechsteSchritte> BefehlAsync(Guid geraetId, Geraetebefehlsart art, string? parameter, string? grund, CancellationToken abbruch = default)
    {
        var g = await GeraetAsync(geraetId, abbruch);
        (await DarfBefehlAsync(g, art, abbruch)).Sicherstellen();
        var v = vorgaenge.Neu($"Gerätebefehl {art}", art == Geraetebefehlsart.Zuruecksetzen ? Umkehrbarkeit.NachAussenWirksam : Umkehrbarkeit.Umkehrbar, grund);
        vorgaenge.Bezug(v, nameof(Geraet), g.Id);
        db.Add(new Geraetebefehl { GeraetId = g.Id, Art = art, Parameter = string.IsNullOrWhiteSpace(parameter) ? null : parameter.Trim(), VorgangId = v.Id, Erteilt = v.Zeitpunkt });
        await db.SaveChangesAsync(abbruch);
        signal.Wecken([g.Id]);
        var text = art switch
        {
            Geraetebefehlsart.Sperren => $"„{g.Bezeichnung}“ wird beim nächsten Abruf gesperrt.",
            Geraetebefehlsart.Entsperren => $"„{g.Bezeichnung}“ wird beim nächsten Abruf entsperrt.",
            Geraetebefehlsart.Pruefungsmodus => $"„{g.Bezeichnung}“ wechselt in den Prüfungsmodus.",
            Geraetebefehlsart.PruefungsmodusEnde => $"Prüfungsmodus für „{g.Bezeichnung}“ endet.",
            _ => $"„{g.Bezeichnung}“ wird beim nächsten Abruf zurückgesetzt; danach muss es neu eingerichtet werden.",
        };
        return NaechsteSchritte.Mit(text, new Folgeschritt("Zur Geräteübersicht", "geraete", true));
    }

    /// <summary>Gerät einer Person zuordnen (Ausgabe) – bitemporal, ab einem Tag (FA-1504).</summary>
    public async Task<NaechsteSchritte> ZuordnenAsync(Guid geraetId, Guid personId, DateOnly ab, CancellationToken abbruch = default)
    {
        (await DarfVerwaltenAsync(abbruch)).Sicherstellen();
        var g = await GeraetAsync(geraetId, abbruch);
        var name = await verzeichnis.NameAsync(personId, ab, abbruch);
        var v = vorgaenge.Neu("Gerät zugeordnet");
        vorgaenge.Bezug(v, nameof(Geraet), g.Id);
        var versionen = await db.Q<Geraetezuordnung>().Where(z => z.GeraetId == g.Id).ToListAsync(abbruch);
        db.Anwenden(Zeitachse.Setzen(versionen, new Geraetezuordnung { GeraetId = g.Id, PersonId = personId }, ab, null, v, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit($"„{g.Bezeichnung}“ ist ab {ab:dd.MM.yyyy} {name} zugeordnet.",
            new Folgeschritt("Nutzungsvereinbarung über Nachrichten einholen", "nachrichten", true));
    }

    /// <summary>
    /// Rückgabe: Zuordnung endet heute; Schul- und Leihgeräte werden zurückgesetzt (bei Privatgeräten nur der Schulbereich).
    /// Das Zurücksetzen gehört zur Rückgabe und braucht deshalb keine eigene Freigabe.
    /// </summary>
    public async Task<NaechsteSchritte> RueckgabeAsync(Guid geraetId, CancellationToken abbruch = default)
    {
        (await DarfVerwaltenAsync(abbruch)).Sicherstellen();
        var g = await GeraetAsync(geraetId, abbruch);
        var versionen = await db.Q<Geraetezuordnung>().Where(z => z.GeraetId == g.Id).ToListAsync(abbruch);
        var heute = ausfuehrung.Heute;
        if (!versionen.AlsStichtag(heute).Any())
        {
            throw new FachlicherFehler("NICHT_AUSGEGEBEN", $"„{g.Bezeichnung}“ ist derzeit niemandem zugeordnet.");
        }

        var v = vorgaenge.Neu("Gerät zurückgegeben");
        vorgaenge.Bezug(v, nameof(Geraet), g.Id);
        db.Anwenden(Zeitachse.Setzen(versionen, null, heute, null, v, Erfassungsart.AenderungAbDatum));
        if (g.TokenPruefwert is not null)
        {
            db.Add(new Geraetebefehl
            {
                GeraetId = g.Id, Art = Geraetebefehlsart.Zuruecksetzen, VorgangId = v.Id, Erteilt = v.Zeitpunkt,
                Parameter = g.Eigentumsmodell == Eigentumsmodell.Privatgeraet ? "nur Arbeitsprofil" : null,
            });
        }

        await db.SaveChangesAsync(abbruch);
        signal.Wecken([g.Id]);
        return NaechsteSchritte.Mit($"„{g.Bezeichnung}“ ist zurückgegeben" + (g.TokenPruefwert is null ? "." : " und wird beim nächsten Abruf zurückgesetzt."),
            new Folgeschritt("Zustand mit Fotos festhalten (Dokumente)", "dokumente"));
    }

    /// <summary>Geräte-Dashboard (FA-1517): Zuordnung, Kontakt, Zustand und Abweichungen zwischen Soll und Ist.</summary>
    public async Task<IReadOnlyList<Geraetezeile>> UebersichtAsync(CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Geraete, Schule, abbruch);
        var schule = ausfuehrung.Schule;
        var heute = ausfuehrung.Heute;
        var geraete = await db.Q<Geraet>().Where(g => g.SchuleId == schule).OrderBy(g => g.Bezeichnung).ToListAsync(abbruch);
        var ids = geraete.Select(g => g.Id).ToList();
        var befehle = (await db.Q<Geraetebefehl>().Where(b => ids.Contains(b.GeraetId)).OrderBy(b => b.Erteilt).ToListAsync(abbruch)).ToLookup(b => b.GeraetId);
        var meldungen = (await db.Q<Geraetemeldung>().Where(m => ids.Contains(m.GeraetId)).ToListAsync(abbruch))
            .GroupBy(m => m.GeraetId).ToDictionary(x => x.Key, x => x.MaxBy(m => m.Zeitpunkt)!);
        var zuordnungen = await db.Gueltig<Geraetezuordnung>(heute).Where(z => ids.Contains(z.GeraetId)).ToListAsync(abbruch);
        var personen = await verzeichnis.KurzAsync(zuordnungen.Where(z => z.PersonId is not null).Select(z => z.PersonId!.Value), heute, abbruch);
        var profilstand = await profile.FuerGeraeteAsync(geraete, heute, ausfuehrung.Jetzt, abbruch);
        var zeilen = new List<Geraetezeile>();
        foreach (var g in geraete)
        {
            var soll = Ableiten(g, befehle[g.Id].ToList(), profilstand.GetValueOrDefault(g.Id));
            var ist = meldungen.GetValueOrDefault(g.Id);
            var z = zuordnungen.FirstOrDefault(x => x.GeraetId == g.Id);
            var abweichungen = new List<string>();
            var eingerichtet = g.TokenPruefwert is not null;
            if (eingerichtet)
            {
                if (g.LetzterKontakt is null || ausfuehrung.Jetzt - g.LetzterKontakt > OhneKontaktAb)
                {
                    abweichungen.Add("seit über 24 Stunden ohne Kontakt");
                }

                if (ist is not null && !ist.DeviceOwner && g.Eigentumsmodell != Eigentumsmodell.Privatgeraet)
                {
                    abweichungen.Add("Geräte-App ist nicht Device Owner");
                }

                if (ist is not null && ist.RichtlinienPruefwert.Length > 0 && ist.RichtlinienPruefwert != soll.Pruefwert && soll.Befehle.Count == 0)
                {
                    abweichungen.Add("Ist-Stand weicht von der Richtlinie ab");
                }

                if (soll.Befehle.Count > 0 && g.LetzterKontakt is { } k && ausfuehrung.Jetzt - k > TimeSpan.FromSeconds(3 * AbrufSekunden))
                {
                    abweichungen.Add("Befehl noch nicht abgeholt");
                }
            }

            zeilen.Add(new(g.Id, g.Bezeichnung, g.Eigentumsmodell, g.Seriennummer, z?.PersonId, z?.PersonId is { } p && personen.TryGetValue(p, out var pk) ? pk.Anzeigename : null,
                g.LetzterKontakt, eingerichtet, soll.Gesperrt, soll.Pruefungsmodus, soll.Befehle.Count, abweichungen));
        }

        return zeilen;
    }

    private async Task<Geraet> GeraetAsync(Guid id, CancellationToken abbruch) =>
        await db.Q<Geraet>().SingleOrDefaultAsync(g => g.Id == id && g.SchuleId == ausfuehrung.Schule, abbruch)
        ?? throw new FachlicherFehler("GERAET_UNBEKANNT", "Dieses Gerät gibt es an dieser Schule nicht.");
}
