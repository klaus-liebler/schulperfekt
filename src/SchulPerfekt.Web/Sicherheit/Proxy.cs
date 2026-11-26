using System.Net;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace SchulPerfekt.Web.Sicherheit;

/// <summary>
/// Betrieb hinter nginx (Fahrplan I6): Nur Anfragen aus den Netzen in „Proxy:Netze“ (z. B. das Docker-Netz, über das nginx auf dem Host kommt)
/// dürfen X-Forwarded-* und das Gerätezertifikat im Kopf X-Client-Zertifikat setzen. Ohne Eintrag gilt keinem Kopf etwas.
/// </summary>
public sealed class Proxyvertrauen
{
    public const string Zertifikatkopf = "X-Client-Zertifikat";

    public const string Verbindungsadresse = "sc.verbindungsadresse";

    public Proxyvertrauen(IConfiguration konfiguration)
    {
        Netze = (konfiguration["Proxy:Netze"] ?? "").Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Select(IPNetwork.Parse).ToList();
    }

    public IReadOnlyList<IPNetwork> Netze { get; }

    public bool Vertraut(IPAddress? adresse) =>
        adresse is not null && Netze.Any(n => n.Contains(adresse.IsIPv4MappedToIPv6 ? adresse.MapToIPv4() : adresse));

    /// <summary>Gerätezertifikat der Anfrage (DER): direkt aus der TLS-Verbindung oder vom vertrauten Proxy (URL-kodiertes PEM).</summary>
    public async Task<byte[]?> GeraetezertifikatAsync(HttpContext http)
    {
        if (await http.Connection.GetClientCertificateAsync(http.RequestAborted) is { } direkt)
        {
            return direkt.RawData;
        }

        // Adresse der Verbindung selbst (vor UseForwardedHeaders gemerkt, siehe Startkonfiguration), nicht die weitergereichte des Clients
        var quelle = http.Items[Verbindungsadresse] as IPAddress ?? http.Connection.RemoteIpAddress;
        if (http.Request.Headers[Zertifikatkopf].ToString() is { Length: > 0 } pem && Vertraut(quelle))
        {
            try
            {
                return X509CertificateLoader.LoadCertificate(System.Text.Encoding.ASCII.GetBytes(Uri.UnescapeDataString(pem))).RawData;
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                return []; // vorhanden, aber unlesbar: passt zu keinem Gerät
            }
        }

        return null;
    }

    public ForwardedHeadersOptions Optionen()
    {
        var o = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, ForwardLimit = 1 };
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
        foreach (var n in Netze)
        {
            o.KnownIPNetworks.Add(n);
        }

        return o;
    }
}
