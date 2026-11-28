using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using SchulPerfekt.Application.Zugang;

namespace SchulPerfekt.Web.Zugang;

/// <summary>
/// Letzter Schritt jeder Anmeldung (Passwort, Passkey, SAML, OIDC, Zugangslink, Test): Zugang aktiv und nicht gesperrt? Zweiter Faktor nötig
/// (Pflicht für Rollen mit Verwaltungs- oder Freigaberechten)? Dann Zwischen-Cookie von Identity und weiter zur Code-Abfrage, sonst Sitzung.
/// </summary>
public sealed class Anmeldeabschluss(SignInManager<Anmeldekonto> anmeldung, IAnmeldeBruecke bruecke, IOptions<AnmeldeOptionen> optionen,
    TimeProvider uhr, ILogger<Anmeldeabschluss> log)
{
    /// <returns>Ziel relativ zur Pfad-Basis (ohne führenden Schrägstrich).</returns>
    public async Task<string> AbschliessenAsync(HttpContext http, Anmeldekonto konto, Anmeldeart art, bool mfaNachgewiesen, string? ruecksprung)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(konto);
        if (!await anmeldung.CanSignInAsync(konto) || await anmeldung.UserManager.IsLockedOutAsync(konto)
            || await bruecke.KontoAsync(konto.Id) is not { Aktiv: true } fach)
        {
            await bruecke.ProtokollierenAsync("Anmeldung.Abgelehnt", konto.Id, $"{art}: Zugang gesperrt");
            return $"anmelden?fehler={Anmeldefehler.Gesperrt}";
        }

        var ziel = Lokal(ruecksprung, http.Request.PathBase.HasValue ? http.Request.PathBase.Value + "/" : "/");
        if (Anmelderegeln.BrauchtZweitenFaktor(fach.ZweiterFaktorPflicht, konto.TwoFactorEnabled, art, mfaNachgewiesen, optionen.Value.MfaBeiSsoVerlangen))
        {
            await ZwischenCookieAsync(http, konto, art);
            return "anmelden/zweiter-faktor" + (ziel == "./" ? "" : "?ReturnUrl=" + Uri.EscapeDataString("/" + ziel));
        }

        await AnmeldenAsync(konto, art, mfaNachgewiesen);
        return ziel;
    }

    /// <summary>Sitzung ausstellen (nach allen Prüfungen) und protokollieren.</summary>
    /// <param name="anpassen">Sitzung vor dem Ausstellen einschränken (z. B. nur die Rolle eines Portals).</param>
    public async Task AnmeldenAsync(Anmeldekonto konto, Anmeldeart art, bool mfa, Action<ClaimsIdentity>? anpassen = null)
    {
        ArgumentNullException.ThrowIfNull(konto);
        konto.LetzteAnmeldung = uhr.GetUtcNow();
        await anmeldung.UserManager.UpdateAsync(konto);
        if (anpassen is null)
        {
            await anmeldung.SignInWithClaimsAsync(konto, isPersistent: false, Claims(art, mfa));
        }
        else
        {
            var sitzung = await anmeldung.CreateUserPrincipalAsync(konto);
            var identitaet = (ClaimsIdentity)sitzung.Identity!;
            identitaet.AddClaims(Claims(art, mfa));
            anpassen(identitaet);
            await anmeldung.Context.SignInAsync(IdentityConstants.ApplicationScheme, sitzung, new AuthenticationProperties { IsPersistent = false });
        }

        await bruecke.ProtokollierenAsync("Anmeldung.Erfolgreich", konto.Id, $"Anmeldung mit {art}{(mfa ? " und zweitem Faktor" : "")}");
        log.LogInformation("Anmeldung ({Art}{Mfa}) Konto {Konto}", art, mfa ? ", MFA" : "", Pseudonym(konto.Id));
    }

    /// <summary>
    /// Wie SignInManager.StoreTwoFactorInfo: Konto-Id, Anmeldeart und Sicherheitsstempel im kurzlebigen Zwischen-Cookie (5 min). Identity prüft
    /// den Stempel; ändert er sich während der Einrichtung (neuer TOTP-Schlüssel), wird das Cookie neu ausgestellt.
    /// </summary>
    public async Task ZwischenCookieAsync(HttpContext http, Anmeldekonto konto, Anmeldeart art)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(konto);
        var zwischen = new ClaimsIdentity(IdentityConstants.TwoFactorUserIdScheme);
        zwischen.AddClaim(new Claim(ClaimTypes.Name, konto.Id.ToString("D")));
        zwischen.AddClaim(new Claim(ClaimTypes.AuthenticationMethod, art.ToString()));
        zwischen.AddClaim(new Claim(anmeldung.Options.ClaimsIdentity.SecurityStampClaimType, await anmeldung.UserManager.GetSecurityStampAsync(konto)));
        await http.SignInAsync(IdentityConstants.TwoFactorUserIdScheme, new ClaimsPrincipal(zwischen));
    }

    /// <summary>Nach dem zweiten Faktor (Identity hat schon angemeldet): protokollieren.</summary>
    public async Task ZweiterFaktorErledigtAsync(Anmeldekonto konto, Anmeldeart art)
    {
        ArgumentNullException.ThrowIfNull(konto);
        konto.LetzteAnmeldung = uhr.GetUtcNow();
        await anmeldung.UserManager.UpdateAsync(konto);
        await bruecke.ProtokollierenAsync("Anmeldung.Erfolgreich", konto.Id, $"Anmeldung mit {art} und zweitem Faktor");
        log.LogInformation("Anmeldung ({Art}, zweiter Faktor) Konto {Konto}", art, Pseudonym(konto.Id));
    }

    public static IEnumerable<Claim> Claims(Anmeldeart art, bool mfa)
    {
        yield return new Claim(ClaimTypes.AuthenticationMethod, art.ToString());
        if (mfa)
        {
            yield return new Claim("amr", "mfa");
        }
    }

    /// <summary>Rücksprungziele nur innerhalb der Anwendung (kein offener Redirect); die Pfad-Basis wird entfernt.</summary>
    public static string Lokal(string? ziel, string basis = "/")
    {
        if (string.IsNullOrEmpty(ziel) || !ziel.StartsWith('/') || ziel.StartsWith("//", StringComparison.Ordinal) || ziel.Contains('\\', StringComparison.Ordinal))
        {
            return "./";
        }

        if (basis.Length > 1 && ziel.StartsWith(basis, StringComparison.OrdinalIgnoreCase))
        {
            ziel = "/" + ziel[basis.Length..];
        }

        return ziel.StartsWith("/anmelden", StringComparison.OrdinalIgnoreCase) || ziel.StartsWith("/zugang", StringComparison.OrdinalIgnoreCase)
            ? "./"
            : ziel.TrimStart('/');
    }

    /// <summary>Kurzes Pseudonym statt Personendaten im Log.</summary>
    public static string Pseudonym(Guid id) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(id.ToByteArray()))[..10];
}
