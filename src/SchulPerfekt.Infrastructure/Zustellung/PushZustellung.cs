using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Identitaet;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Mandanten;

namespace SchulPerfekt.Infrastructure.Zustellung;

/// <summary>
/// Schlüssel des Servers für Web-Push (VAPID, RFC 8292): P-256, liegt neben den übrigen Server-Schlüsseln im Datenverzeichnis
/// (nie in der Datenbank, nie im Repository). Der öffentliche Teil geht als applicationServerKey an den Browser.
/// </summary>
public sealed class VapidSchluessel : IDisposable
{
    private readonly ECDsa schluessel;

    public VapidSchluessel(string datenverzeichnis)
    {
        var pfad = Path.Combine(datenverzeichnis, "schluessel", "vapid.pem");
        schluessel = ECDsa.Create();
        if (File.Exists(pfad))
        {
            schluessel.ImportFromPem(File.ReadAllText(pfad));
        }
        else
        {
            schluessel.GenerateKey(ECCurve.NamedCurves.nistP256);
            Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
            File.WriteAllText(pfad, schluessel.ExportPkcs8PrivateKeyPem());
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(pfad, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
        }

        var p = schluessel.ExportParameters(false).Q;
        Oeffentlich = [0x04, .. p.X!, .. p.Y!];
    }

    /// <summary>Für Tests: Schlüssel im Speicher.</summary>
    public VapidSchluessel(ECDsa schluessel)
    {
        this.schluessel = schluessel;
        var p = schluessel.ExportParameters(false).Q;
        Oeffentlich = [0x04, .. p.X!, .. p.Y!];
    }

    /// <summary>Unkomprimierter öffentlicher Punkt (65 Byte).</summary>
    public byte[] Oeffentlich { get; }

    public string OeffentlichBase64Url => Webpush.B64(Oeffentlich);

    /// <summary>JWT (ES256) für den Push-Dienst: aud = Ursprung des Endpunkts, gültig 12 Stunden, sub = Kontakt des Betreibers.</summary>
    public string Token(Uri endpunkt, string kontakt, DateTimeOffset jetzt)
    {
        var kopf = Webpush.B64(Encoding.UTF8.GetBytes("""{"typ":"JWT","alg":"ES256"}"""));
        var inhalt = Webpush.B64(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = endpunkt.GetLeftPart(UriPartial.Authority),
            ["exp"] = jetzt.AddHours(12).ToUnixTimeSeconds(),
            ["sub"] = kontakt,
        }));
        var signatur = schluessel.SignData(Encoding.ASCII.GetBytes($"{kopf}.{inhalt}"), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{kopf}.{inhalt}.{Webpush.B64(signatur)}";
    }

    public bool TokenPruefen(string token)
    {
        var teile = token.Split('.');
        return teile.Length == 3 && schluessel.VerifyData(Encoding.ASCII.GetBytes($"{teile[0]}.{teile[1]}"), PushDienst.Base64Url(teile[2])!,
            HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
    }

    public void Dispose() => schluessel.Dispose();
}

/// <summary>Verschlüsselung der Nutzlast nach RFC 8291 (aes128gcm, RFC 8188), ohne Fremdbibliothek.</summary>
public static class Webpush
{
    public static string B64(ReadOnlySpan<byte> b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Verschlüsselt für den Browser mit dessen öffentlichem Schlüssel und Geheimnis; Salz und Absenderschlüssel sind für Tests vorgebbar.</summary>
    public static byte[] Verschluesseln(byte[] klartext, byte[] uaOeffentlich, byte[] authGeheimnis, ECDiffieHellman? absender = null, byte[]? salz = null)
    {
        using var asSchluessel = absender ?? ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        salz ??= RandomNumberGenerator.GetBytes(16);
        var q = asSchluessel.ExportParameters(false).Q;
        byte[] asOeffentlich = [0x04, .. q.X!, .. q.Y!];
        using var ua = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = uaOeffentlich[1..33], Y = uaOeffentlich[33..65] },
        });
        var ecdh = asSchluessel.DeriveRawSecretAgreement(ua.PublicKey);

        // RFC 8291 3.4: IKM aus dem gemeinsamen Geheimnis und dem Auth-Geheimnis, gebunden an beide öffentlichen Schlüssel
        byte[] info = [.. "WebPush: info\0"u8, .. uaOeffentlich, .. asOeffentlich];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdh, 32, authGeheimnis, info);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salz);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, "Content-Encoding: nonce\0"u8.ToArray());

        byte[] block = [.. klartext, 0x02]; // ein einziger (letzter) Datensatz
        var geheim = new byte[block.Length];
        var tag = new byte[16];
        using (var gcm = new AesGcm(cek, 16))
        {
            gcm.Encrypt(nonce, block, geheim, tag);
        }

        var kopf = new byte[16 + 4 + 1 + 65];
        salz.CopyTo(kopf, 0);
        BinaryPrimitives.WriteUInt32BigEndian(kopf.AsSpan(16), 4096);
        kopf[20] = 65;
        asOeffentlich.CopyTo(kopf, 21);
        return [.. kopf, .. geheim, .. tag];
    }

    /// <summary>Gegenstück des Browsers (für Tests und zur Selbstprüfung): entschlüsselt mit dessen privatem Schlüssel.</summary>
    public static byte[] Entschluesseln(byte[] nachricht, ECDiffieHellman ua, byte[] authGeheimnis)
    {
        var salz = nachricht[..16];
        var idlen = nachricht[20];
        var asOeffentlich = nachricht[21..(21 + idlen)];
        var q = ua.ExportParameters(false).Q;
        byte[] uaOeffentlich = [0x04, .. q.X!, .. q.Y!];
        using var asKey = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = asOeffentlich[1..33], Y = asOeffentlich[33..65] },
        });
        var ecdh = ua.DeriveRawSecretAgreement(asKey.PublicKey);
        byte[] info = [.. "WebPush: info\0"u8, .. uaOeffentlich, .. asOeffentlich];
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, ecdh, 32, authGeheimnis, info);
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm, salz);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, "Content-Encoding: nonce\0"u8.ToArray());
        var rest = nachricht[(21 + idlen)..];
        var klar = new byte[rest.Length - 16];
        using (var gcm = new AesGcm(cek, 16))
        {
            gcm.Decrypt(nonce, rest[..^16], rest[^16..], klar);
        }

        var ende = Array.LastIndexOf(klar, (byte)0x02);
        return klar[..ende];
    }
}

public sealed class Pushoptionen
{
    /// <summary>Kontakt für die Push-Dienste (mailto: oder https:), Pflicht nach RFC 8292. Leer: Push bleibt Mock.</summary>
    public string? Kontakt { get; set; }

    public bool Aktiv => !string.IsNullOrWhiteSpace(Kontakt);
}

/// <summary>
/// Web-Push an alle aktiven Abos der Konten des Empfängers (Fahrplan I6). Die Mitteilung selbst steht im Portal; der Push nennt nur die Schule
/// und dass es etwas Neues gibt – nichts über Kinder auf dem Sperrbildschirm. Kennt der Push-Dienst ein Abo nicht mehr (404/410), endet es.
/// </summary>
public sealed class PushZustellung(Pushoptionen optionen, VapidSchluessel vapid, IHttpClientFactory http, IServiceScopeFactory bereiche, TimeProvider zeit,
    ILogger<PushZustellung> log) : IZustellkanal
{
    public Ausgangskanal Kanal => Ausgangskanal.Push;

    public string Beschreibung => "Web-Push (VAPID) an die SchulPerfekt-App, Mitteilung im Portal";

    public bool Echt => true;

    public async Task SendenAsync(Postausgangseintrag eintrag, CancellationToken abbruch)
    {
        if (eintrag.EmpfaengerPersonId is not { } person)
        {
            return;
        }

        await using var scope = bereiche.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
        var abos = await (from a in db.Q<Pushabonnement>().Where(a => a.BeendetUm == null)
                          join k in db.Q<Konto>() on a.KontoId equals k.Id
                          where k.PersonId == person
                          select a).ToListAsync(abbruch);
        if (abos.Count == 0)
        {
            log.LogInformation("Push: Ausgang {Id} an {Empfaenger} – kein Abo, Mitteilung nur im Portal", eintrag.Id, eintrag.Adresse);
            return;
        }

        var schule = eintrag.SchuleId is { } s
            ? await db.Q<Schulangaben>().Where(a => a.SchuleId == s && a.ErsetztDurchId == null).Select(a => a.Name).FirstOrDefaultAsync(abbruch)
            : null;
        var nutzlast = JsonSerializer.SerializeToUtf8Bytes(new { titel = schule ?? "SchulPerfekt", text = "Neue Mitteilung in SchulPerfekt", ziel = "/app/" });
        var zugestellt = 0;
        foreach (var abo in abos)
        {
            var status = await SendenAnAsync(abo, nutzlast, abbruch);
            if (status is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                abo.BeendetUm = zeit.GetUtcNow();
                abo.Endegrund = "vom Push-Dienst nicht mehr gekannt";
            }
            else if ((int)status is >= 200 and < 300)
            {
                zugestellt++;
            }
            else
            {
                log.LogWarning("Push: Abo {Abo} antwortet {Status}", abo.Id, (int)status);
            }
        }

        await db.SaveChangesAsync(abbruch);
        if (zugestellt == 0 && abos.Any(a => a.BeendetUm is null))
        {
            throw new HttpRequestException("Kein Push-Dienst hat die Mitteilung angenommen");
        }

        log.LogInformation("Push: Ausgang {Id} an {Empfaenger} auf {Anzahl} Gerät(e)", eintrag.Id, eintrag.Adresse, zugestellt);
    }

    public async Task<HttpStatusCode> SendenAnAsync(Pushabonnement abo, byte[] nutzlast, CancellationToken abbruch)
    {
        var endpunkt = new Uri(abo.Endpunkt);
        var koerper = Webpush.Verschluesseln(nutzlast, PushDienst.Base64Url(abo.P256dh)!, PushDienst.Base64Url(abo.Auth)!);
        using var anfrage = new HttpRequestMessage(HttpMethod.Post, endpunkt) { Content = new ByteArrayContent(koerper) };
        anfrage.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        anfrage.Content.Headers.ContentEncoding.Add("aes128gcm");
        anfrage.Headers.Add("TTL", "86400");
        anfrage.Headers.Add("Urgency", "normal");
        anfrage.Headers.TryAddWithoutValidation("Authorization", $"vapid t={vapid.Token(endpunkt, optionen.Kontakt!, Application.Kern.Realzeit.Jetzt)}, k={vapid.OeffentlichBase64Url}");
        using var antwort = await http.CreateClient("webpush").SendAsync(anfrage, abbruch);
        return antwort.StatusCode;
    }
}
