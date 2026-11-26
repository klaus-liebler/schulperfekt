using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;

namespace SchulPerfekt.Application.Dokumente;

/// <summary>Prüfwerte (SHA-256, hex) für Signaturen.</summary>
public static class Pruefwerte
{
    public static string Von(byte[] daten) => Convert.ToHexStringLower(SHA256.HashData(daten));

    public static string VonText(string titel, string inhalt) => Von(Encoding.UTF8.GetBytes($"{titel}\n{inhalt}"));

    public static string Code() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12));
}

/// <summary>Ergebnis der öffentlichen Prüfung (FK-09 R16): nur gültig ja/nein, Schule, Funktion, Zeitpunkt, unverändert.</summary>
public sealed record Signaturpruefung(bool Gueltig, string Schule, string Funktion, DateTimeOffset Zeitpunkt, bool Unveraendert, Signaturart Art, string Hinweis);

/// <summary>
/// Schuleigene CA, Nutzerzertifikate, Schulsiegel und Signaturen (architektur.md „Signatur und Zertifikate“, FK-09 R11–R17).
/// Der private Schlüssel einer Person entsteht im Browser (WebCrypto, nicht exportierbar) und verlässt ihn nie; der Browser schickt
/// den öffentlichen Schlüssel mit Besitznachweis (Signatur über eine Server-Herausforderung), SchulPerfekt stellt das Zertifikat aus.
/// </summary>
public sealed class Signaturdienst(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, ISchluesseldienst schluessel, Rechtepruefer rechte,
    Personenverzeichnis verzeichnis)
{
    private static readonly HashAlgorithmName Sha256 = HashAlgorithmName.SHA256;

    /// <summary>Legt CA und Schulsiegel der Schule an, falls sie fehlen (idempotent).</summary>
    public async Task SicherstellenAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        if (await db.Gueltig<Zertifizierungsstelle>(ausfuehrung.Heute).AnyAsync(z => z.SchuleId == schuleId, abbruch))
        {
            return;
        }

        var name = await db.Gueltig<Schulangaben>(ausfuehrung.Heute).Where(a => a.SchuleId == schuleId).Select(a => a.Name).FirstOrDefaultAsync(abbruch) ?? "Schule";
        var v = vorgaenge.Neu("Zertifizierungsstelle eingerichtet", Umkehrbarkeit.NurKorrigierbar, schuleId: schuleId);
        using var caSchluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var caAntrag = new CertificateRequest($"CN=SchulPerfekt-CA {Bereinigen(name)}, O={Bereinigen(name)}", caSchluessel, Sha256);
        caAntrag.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 1, true));
        caAntrag.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        using var ca = caAntrag.CreateSelfSigned(ausfuehrung.Jetzt.AddDays(-1), ausfuehrung.Jetzt.AddYears(10));
        db.Add(Zeitachse.Erfassen(new Zertifizierungsstelle
        {
            SchuleId = schuleId,
            Name = ca.Subject,
            Zertifikat = ca.RawData,
            SchluesselVerschluesselt = schluessel.Verschluesseln(caSchluessel.ExportPkcs8PrivateKey()),
        }, ausfuehrung.Heute, null, v));

        using var siegelSchluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var siegelAntrag = new CertificateRequest($"CN=Schulsiegel {Bereinigen(name)}, O={Bereinigen(name)}", siegelSchluessel, Sha256);
        siegelAntrag.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, true));
        using var siegel = siegelAntrag.Create(ca, ausfuehrung.Jetzt.AddDays(-1), ausfuehrung.Jetzt.AddYears(5), RandomNumberGenerator.GetBytes(12));
        db.Add(Zeitachse.Erfassen(new Schulsiegel
        {
            SchuleId = schuleId,
            Zertifikat = siegel.RawData,
            SchluesselVerschluesselt = schluessel.Verschluesseln(siegelSchluessel.ExportPkcs8PrivateKey()),
        }, ausfuehrung.Heute, null, v));
        await db.SaveChangesAsync(abbruch);
    }

    private static string Bereinigen(string text) => text.Replace(",", " ", StringComparison.Ordinal).Replace("=", " ", StringComparison.Ordinal);

    /// <summary>Herausforderung für den Besitznachweis (wird vom Browser signiert).</summary>
    public static string Herausforderung(Guid personId, DateOnly tag) => $"SchulPerfekt-Zertifikatsantrag:{personId:N}:{tag:yyyy-MM-dd}";

    /// <summary>Darf die angemeldete Person ein Zertifikat beantragen und automatisch erhalten? (R13)</summary>
    public async Task<Freigabe> DarfBeantragenAsync(CancellationToken abbruch = default)
    {
        var rollen = await rechte.EigeneRollenAsync(abbruch);
        return rollen.Any(r => r.Rolle is Rolle.Lehrkraft or Rolle.Paedagogik or Rolle.Beschaeftigt or Rolle.Schulleitung or Rolle.Sekretariat or Rolle.Klassenleitung)
            ? Freigabe.Ja
            : Freigabe.Nein("ZERTIFIKAT_NICHT_AUTOMATISCH", "Zertifikate für diese Rolle stellt die Schulleitung oder Systemverwaltung aus.",
                "Schulleitung, Systemverwaltung");
    }

    /// <summary>
    /// Stellt ein Nutzerzertifikat für den im Browser erzeugten öffentlichen Schlüssel aus (UC-2105), nachdem der Besitznachweis geprüft ist.
    /// </summary>
    public async Task<Ergebnis<Nutzerzertifikat>> AusstellenAsync(byte[] oeffentlicherSchluessel, byte[] besitznachweis, string geraet, CancellationToken abbruch = default)
    {
        (await DarfBeantragenAsync(abbruch)).Sicherstellen();
        var person = ausfuehrung.Person;
        var schule = ausfuehrung.Schule;
        await SicherstellenAsync(schule, abbruch);
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(oeffentlicherSchluessel, out _);
        if (!ecdsa.VerifyData(Encoding.UTF8.GetBytes(Herausforderung(person, ausfuehrung.Heute)), besitznachweis, Sha256,
                DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
        {
            throw new FachlicherFehler("BESITZNACHWEIS_UNGUELTIG", "Der Schlüssel konnte nicht bestätigt werden. Bitte die Seite neu laden und erneut versuchen.");
        }

        using var ca = await CaAsync(schule, abbruch);
        var name = await verzeichnis.NameAsync(person, ausfuehrung.Heute, abbruch);
        var antrag = new CertificateRequest(new X500DistinguishedName($"CN={Bereinigen(name)}, OU={Bereinigen(geraet)}, O=SchulPerfekt"), PublicKey.CreateFromSubjectPublicKeyInfo(oeffentlicherSchluessel, out _), Sha256);
        antrag.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, true));
        var seriennummer = RandomNumberGenerator.GetBytes(12);
        using var zert = antrag.Create(ca.SubjectName, X509SignatureGenerator.CreateForECDsa(ca.GetECDsaPrivateKey()!), ausfuehrung.Jetzt.AddMinutes(-5),
            ausfuehrung.Jetzt.AddYears(2), seriennummer);
        var v = vorgaenge.Neu("Signaturzertifikat ausgestellt", Umkehrbarkeit.NurKorrigierbar);
        var nz = new Nutzerzertifikat
        {
            SchuleId = schule,
            PersonId = person,
            Geraetebezeichnung = geraet,
            OeffentlicherSchluessel = oeffentlicherSchluessel,
            Zertifikat = zert.RawData,
            Seriennummer = Convert.ToHexString(seriennummer),
            GueltigVon = zert.NotBefore,
            GueltigBis = zert.NotAfter,
            Kontext = ausfuehrung.Kontext,
            VorgangId = v.Id,
        };
        db.Add(nz);
        vorgaenge.Bezug(v, "Nutzerzertifikat", nz.Id);
        await db.SaveChangesAsync(abbruch);
        return new(nz, NaechsteSchritte.Mit("Signaturzertifikat für dieses Gerät erzeugt.", new Folgeschritt("Probesignatur ausführen", "signatur?probe=1", true)));
    }

    /// <summary>
    /// Gerätezertifikat für den Schlüssel, den die Geräte-App im Android-Keystore erzeugt hat (architektur.md „Geräteverwaltung Android“).
    /// Den Besitznachweis prüft der Gerätedienst vorher.
    /// </summary>
    public async Task<(byte[] Zertifikat, byte[] Ca)> GeraetezertifikatAsync(Guid schuleId, Guid geraetId, string bezeichnung, byte[] oeffentlicherSchluessel,
        CancellationToken abbruch = default)
    {
        await SicherstellenAsync(schuleId, abbruch);
        using var ca = await CaAsync(schuleId, abbruch);
        var antrag = new CertificateRequest(new X500DistinguishedName($"CN={Bereinigen(bezeichnung)}, OU=Geraet {geraetId:N}, O=SchulPerfekt"),
            PublicKey.CreateFromSubjectPublicKeyInfo(oeffentlicherSchluessel, out _), Sha256);
        antrag.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        antrag.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.2")], false));
        using var zert = antrag.Create(ca.SubjectName, X509SignatureGenerator.CreateForECDsa(ca.GetECDsaPrivateKey()!), ausfuehrung.Jetzt.AddMinutes(-5),
            ausfuehrung.Jetzt.AddYears(3), RandomNumberGenerator.GetBytes(12));
        return (zert.RawData, ca.RawData);
    }

    private async Task<X509Certificate2> CaAsync(Guid schuleId, CancellationToken abbruch)
    {
        var stelle = await db.Gueltig<Zertifizierungsstelle>(ausfuehrung.Heute).SingleAsync(z => z.SchuleId == schuleId, abbruch);
        using var k = ECDsa.Create();
        k.ImportPkcs8PrivateKey(schluessel.Entschluesseln(stelle.SchluesselVerschluesselt), out _);
        using var zert = X509CertificateLoader.LoadCertificate(stelle.Zertifikat);
        return zert.CopyWithPrivateKey(k);
    }

    /// <summary>Aktive Zertifikate der angemeldeten Person (zum Abgleich mit dem Schlüssel im Browser).</summary>
    public async Task<IReadOnlyList<Nutzerzertifikat>> EigeneAsync(CancellationToken abbruch = default)
    {
        var gesperrt = db.Q<Zertifikatsperre>().Select(s => s.ZertifikatId);
        return await db.Q<Nutzerzertifikat>().Where(z => z.PersonId == ausfuehrung.Person && !gesperrt.Contains(z.Id) && z.GueltigBis > ausfuehrung.Jetzt)
            .OrderByDescending(z => z.GueltigVon).ToListAsync(abbruch);
    }

    /// <summary>Sperren (R13): die Person selbst, Schulleitung, Systemverwaltung. Frühere Signaturen bleiben gültig (R15).</summary>
    public async Task<NaechsteSchritte> SperrenAsync(Guid zertifikatId, string grund, CancellationToken abbruch = default)
    {
        var z = await db.Q<Nutzerzertifikat>().SingleAsync(x => x.Id == zertifikatId, abbruch);
        if (z.PersonId != ausfuehrung.PersonId && !await rechte.HatRolleAsync(Rolle.Schulleitung, Rolle.Systemverwaltung))
        {
            throw new FachlicherFehler("KEIN_RECHT", "Ein Zertifikat sperren dürfen die Person selbst, die Schulleitung und die Systemverwaltung.");
        }

        var v = vorgaenge.Neu("Signaturzertifikat gesperrt", Umkehrbarkeit.NurKorrigierbar, grund);
        db.Add(new Zertifikatsperre { ZertifikatId = z.Id, Zeitpunkt = v.Zeitpunkt, VorgangId = v.Id });
        vorgaenge.Bezug(v, "Nutzerzertifikat", z.Id);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Zertifikat gesperrt. Bereits signierte Dokumente bleiben gültig.", new Folgeschritt("Neues Zertifikat erzeugen", "signatur", true));
    }

    /// <summary>Persönliche Signatur aus dem Browser übernehmen (R11, R12): Signatur über den Prüfwert, geprüft mit dem Zertifikat.</summary>
    public async Task<Signatur> PersoenlichAsync(Guid zertifikatId, string gegenstandsart, Guid gegenstandId, string pruefwert, byte[] signaturwert, string funktion,
        CancellationToken abbruch = default)
    {
        var z = await db.Q<Nutzerzertifikat>().SingleOrDefaultAsync(x => x.Id == zertifikatId, abbruch)
                ?? throw new FachlicherFehler("ZERTIFIKAT_FEHLT", "Bitte zuerst auf diesem Gerät ein Signaturzertifikat erzeugen – 1 Minute.", null, new Sprungziel("Zertifikat erzeugen", "signatur"));
        if (z.PersonId != ausfuehrung.PersonId)
        {
            throw new FachlicherFehler("ZERTIFIKAT_FREMD", "Das Zertifikat gehört einer anderen Person.");
        }

        if (await db.Q<Zertifikatsperre>().AnyAsync(s => s.ZertifikatId == z.Id, abbruch) || z.GueltigBis <= ausfuehrung.Jetzt)
        {
            throw new FachlicherFehler("ZERTIFIKAT_UNGUELTIG", "Das Zertifikat ist gesperrt oder abgelaufen. Bitte ein neues erzeugen.", null, new Sprungziel("Zertifikat erzeugen", "signatur"));
        }

        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(z.OeffentlicherSchluessel, out _);
        if (!ecdsa.VerifyData(Convert.FromHexString(pruefwert), signaturwert, Sha256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation))
        {
            throw new FachlicherFehler("SIGNATUR_UNGUELTIG", "Die Signatur passt nicht zum Dokument. Bitte erneut signieren.");
        }

        var s = new Signatur
        {
            SchuleId = z.SchuleId,
            Gegenstandsart = gegenstandsart,
            GegenstandId = gegenstandId,
            Art = ausfuehrung.Kontext == Ausfuehrungskontext.Echtbetrieb ? Signaturart.Persoenlich : Signaturart.Uebung,
            NutzerzertifikatId = z.Id,
            Pruefwert = pruefwert,
            Signaturwert = signaturwert,
            Zeitpunkt = ausfuehrung.Jetzt,
            Funktion = funktion,
        };
        db.Add(s);
        return s;
    }

    /// <summary>Schulsiegel für automatische Ausgänge ohne handelnde Person (FA-2111); im Trockenlauf und in der Übung als Übungssignatur.</summary>
    public async Task<Signatur> SiegelnAsync(Guid schuleId, string gegenstandsart, Guid gegenstandId, string pruefwert, CancellationToken abbruch = default)
    {
        await SicherstellenAsync(schuleId, abbruch);
        var siegel = await db.Gueltig<Schulsiegel>(ausfuehrung.Heute).SingleAsync(s => s.SchuleId == schuleId, abbruch);
        using var k = ECDsa.Create();
        k.ImportPkcs8PrivateKey(schluessel.Entschluesseln(siegel.SchluesselVerschluesselt), out _);
        var s = new Signatur
        {
            SchuleId = schuleId,
            Gegenstandsart = gegenstandsart,
            GegenstandId = gegenstandId,
            Art = ausfuehrung.Kontext == Ausfuehrungskontext.Echtbetrieb ? Signaturart.Schulsiegel : Signaturart.Uebung,
            SchulsiegelId = siegel.Id,
            Pruefwert = pruefwert,
            Signaturwert = k.SignData(Convert.FromHexString(pruefwert), Sha256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation),
            Zeitpunkt = ausfuehrung.Jetzt,
            Funktion = "Schulsiegel",
        };
        db.Add(s);
        return s;
    }

    /// <summary>Zertifikat des Schulsiegels mit privatem Schlüssel (für die eingebettete PDF-Signatur) und das Zertifikat der Schul-CA.</summary>
    public async Task<(X509Certificate2 Siegel, X509Certificate2 Ca)> SiegelzertifikatAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        await SicherstellenAsync(schuleId, abbruch);
        var siegel = await db.Gueltig<Schulsiegel>(ausfuehrung.Heute).SingleAsync(s => s.SchuleId == schuleId, abbruch);
        using var k = ECDsa.Create();
        k.ImportPkcs8PrivateKey(schluessel.Entschluesseln(siegel.SchluesselVerschluesselt), out _);
        using var oeffentlich = X509CertificateLoader.LoadCertificate(siegel.Zertifikat);
        return (oeffentlich.CopyWithPrivateKey(k), await CaZertifikatAsync(schuleId, abbruch));
    }

    /// <summary>Zertifikat der Schul-CA (ohne Schlüssel) – Vertrauensanker für die Prüfung eingebetteter Signaturen.</summary>
    public async Task<X509Certificate2> CaZertifikatAsync(Guid schuleId, CancellationToken abbruch = default)
    {
        var stelle = await db.Q<Zertifizierungsstelle>().Where(z => z.SchuleId == schuleId).OrderBy(z => z.GueltigVon).FirstAsync(abbruch);
        return X509CertificateLoader.LoadCertificate(stelle.Zertifikat);
    }

    /// <summary>Probesignatur (Folgeschritt nach dem Erzeugen des Zertifikats): Dokument erzeugen, Prüfwert an den Browser geben.</summary>
    public async Task<(Guid DokumentId, string Pruefwert)> ProbeVorbereitenAsync(Dokumentdienst dokumente, CancellationToken abbruch = default)
    {
        var v = vorgaenge.Neu("Probesignatur vorbereitet");
        var name = await verzeichnis.NameAsync(ausfuehrung.Person, ausfuehrung.Heute, abbruch);
        var d = await dokumente.ErzeugenAsync(v, Dokumentart.Probesignatur, "Person", ausfuehrung.Person, ausfuehrung.Heute, "Probesignatur",
            $"Dieses Dokument prüft die Signatur von {name} auf diesem Gerät.\n\nEs hat keine rechtliche Wirkung.",
            "Persönlich signiert im Browser (ECDSA P-256). Keine qualifizierte elektronische Signatur, kein Ersatz der Schriftform (FA-2113).", abbruch: abbruch);
        await db.SaveChangesAsync(abbruch);
        return (d.Id, d.Pruefsumme);
    }

    /// <summary>Persönliche Signatur zu einem Dokument übernehmen und speichern.</summary>
    public async Task<NaechsteSchritte> DokumentSignierenAsync(Guid dokumentId, Guid zertifikatId, byte[] signaturwert, string funktion, CancellationToken abbruch = default)
    {
        var d = await db.Q<Dokument>().SingleAsync(x => x.Id == dokumentId, abbruch);
        await PersoenlichAsync(zertifikatId, "Dokument", d.Id, d.Pruefsumme, signaturwert, funktion, abbruch);
        await db.SaveChangesAsync(abbruch);
        return NaechsteSchritte.Mit("Signatur gespeichert und geprüft.", new Folgeschritt("Prüfseite öffnen", $"pruefen/{d.Pruefcode}", true));
    }

    /// <summary>Öffentliche Prüfung (R16) ohne Anmeldung: Signatur, Kette zur Schul-CA, Sperrstatus zum Signaturzeitpunkt, Unverändertheit.</summary>
    public async Task<Signaturpruefung?> PruefenAsync(Guid signaturId, string? aktuellerPruefwert, CancellationToken abbruch = default)
    {
        var s = await db.Q<Signatur>().SingleOrDefaultAsync(x => x.Id == signaturId, abbruch);
        if (s is null)
        {
            return null;
        }

        var schule = await db.Q<Schulangaben>().Where(a => a.SchuleId == s.SchuleId && a.ErsetztDurchId == null).OrderByDescending(a => a.GueltigVon)
            .Select(a => a.Name).FirstOrDefaultAsync(abbruch) ?? "Schule";
        byte[] zertifikat;
        var hinweis = string.Empty;
        if (s.NutzerzertifikatId is { } nz)
        {
            var z = await db.Q<Nutzerzertifikat>().SingleAsync(x => x.Id == nz, abbruch);
            zertifikat = z.Zertifikat;
            var sperre = await db.Q<Zertifikatsperre>().Where(x => x.ZertifikatId == nz).Select(x => (DateTimeOffset?)x.Zeitpunkt).FirstOrDefaultAsync(abbruch);
            if (sperre is { } sp)
            {
                hinweis = sp > s.Zeitpunkt ? $"Zertifikat wurde am {Schulzeit.Lokal(sp):dd.MM.yyyy} gesperrt, nach der Signatur – die Signatur bleibt gültig." : "Zertifikat war zum Zeitpunkt der Signatur gesperrt.";
            }
        }
        else
        {
            zertifikat = (await db.Q<Schulsiegel>().SingleAsync(x => x.Id == s.SchulsiegelId, abbruch)).Zertifikat;
        }

        var ca = await db.Q<Zertifizierungsstelle>().Where(c => c.SchuleId == s.SchuleId).OrderBy(c => c.GueltigVon).Select(c => c.Zertifikat).FirstAsync(abbruch);
        using var zert = X509CertificateLoader.LoadCertificate(zertifikat);
        using var caZert = X509CertificateLoader.LoadCertificate(ca);
        using var kette = new X509Chain();
        kette.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        kette.ChainPolicy.CustomTrustStore.Add(caZert);
        kette.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        kette.ChainPolicy.VerificationTime = s.Zeitpunkt.UtcDateTime;
        var ketteOk = kette.Build(zert);
        using var pub = zert.GetECDsaPublicKey()!;
        var signaturOk = pub.VerifyData(Convert.FromHexString(s.Pruefwert), s.Signaturwert, Sha256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var unveraendert = aktuellerPruefwert is null || string.Equals(aktuellerPruefwert, s.Pruefwert, StringComparison.OrdinalIgnoreCase);
        var gueltig = ketteOk && signaturOk && !hinweis.StartsWith("Zertifikat war", StringComparison.Ordinal) && s.Art != Signaturart.Uebung;
        if (s.Art == Signaturart.Uebung)
        {
            hinweis = "ÜBUNG – diese Signatur stammt aus der Übungsumgebung bzw. einem Trockenlauf und ist nicht gültig.";
        }

        return new Signaturpruefung(gueltig, schule, s.Funktion, s.Zeitpunkt, unveraendert, s.Art, hinweis);
    }
}
