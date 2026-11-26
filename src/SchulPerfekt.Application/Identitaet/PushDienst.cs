using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Application.Identitaet;

/// <summary>
/// Benachrichtigungen auf dem Gerät (Web-Push, Fahrplan I6): jedes angemeldete Konto kann für den eigenen Browser ein Abo anlegen und
/// beenden. Prüft Form und Herkunft der Angaben (nur https-Endpunkte, Schlüssellängen nach RFC 8291), bevor sie gespeichert werden.
/// </summary>
public sealed class PushDienst(Datenbank db, Ausfuehrung ausfuehrung)
{
    public async Task AbonnierenAsync(string endpunkt, string p256dh, string auth, CancellationToken abbruch = default)
    {
        var konto = ausfuehrung.KontoId ?? throw new FachlicherFehler("NICHT_ANGEMELDET", "Bitte zuerst anmelden.");
        Pruefen(endpunkt, p256dh, auth).Sicherstellen();
        var vorhanden = await db.Q<Pushabonnement>().Where(a => a.Endpunkt == endpunkt && a.BeendetUm == null).ToListAsync(abbruch);
        if (vorhanden.Any(a => a.KontoId == konto && a.P256dh == p256dh && a.Auth == auth))
        {
            return;
        }

        foreach (var alt in vorhanden)
        {
            // derselbe Browser, anderes Konto oder neue Schlüssel: das alte Abo endet (ein Endpunkt gehört genau einem Konto)
            alt.BeendetUm = ausfuehrung.Jetzt;
            alt.Endegrund = alt.KontoId == konto ? "erneuert" : "anderes Konto auf diesem Gerät";
        }

        db.Add(new Pushabonnement { KontoId = konto, Endpunkt = endpunkt, P256dh = p256dh, Auth = auth, Angelegt = ausfuehrung.Jetzt });
        await db.SaveChangesAsync(abbruch);
    }

    public async Task AbmeldenAsync(string endpunkt, CancellationToken abbruch = default)
    {
        var konto = ausfuehrung.KontoId ?? throw new FachlicherFehler("NICHT_ANGEMELDET", "Bitte zuerst anmelden.");
        foreach (var a in await db.Q<Pushabonnement>().Where(a => a.Endpunkt == endpunkt && a.KontoId == konto && a.BeendetUm == null).ToListAsync(abbruch))
        {
            a.BeendetUm = ausfuehrung.Jetzt;
            a.Endegrund = "abgemeldet";
        }

        await db.SaveChangesAsync(abbruch);
    }

    public async Task<int> AnzahlAsync(CancellationToken abbruch = default) =>
        ausfuehrung.KontoId is { } k ? await db.Q<Pushabonnement>().CountAsync(a => a.KontoId == k && a.BeendetUm == null, abbruch) : 0;

    public static Freigabe Pruefen(string endpunkt, string p256dh, string auth)
    {
        if (!Uri.TryCreate(endpunkt, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || endpunkt.Length > 1000)
        {
            return Freigabe.Nein("ENDPUNKT_UNGUELTIG", "Der Push-Endpunkt muss eine https-Adresse des Browser-Push-Dienstes sein.");
        }

        return Base64Url(p256dh) is { Length: 65 } k && k[0] == 4 && Base64Url(auth) is { Length: 16 }
            ? Freigabe.Ja
            : Freigabe.Nein("SCHLUESSEL_UNGUELTIG", "Die Schlüssel des Browsers haben nicht die erwartete Form (P-256, 16 Byte Geheimnis).");
    }

    public static byte[]? Base64Url(string wert)
    {
        try
        {
            var s = wert.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(s.PadRight(s.Length + ((4 - (s.Length % 4)) % 4), '='));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
