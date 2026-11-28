using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Zugang;

namespace SchulPerfekt.Web.Zugang;

/// <summary>Ein Zugang in der Übersicht der Verwaltung.</summary>
public sealed record Zugangsstand(Fachkonto Konto, bool HatPasswort, int Passkeys, bool ZweiterFaktor, IReadOnlyList<string> Verknuepfungen,
    DateTimeOffset? GesperrtBis, DateTimeOffset? LetzteAnmeldung);

/// <summary>Einrichtung der Authenticator-App: Schlüssel (zum Abtippen) und otpauth-Adresse (für den QR-Code).</summary>
public sealed record AuthenticatorEinrichtung(string Schluessel, string OtpauthUri);

/// <summary>Ein Passkey in der Übersicht (Id = Base64Url der Credential-Id).</summary>
public sealed record PasskeyEintrag(string Id, string Name, DateTimeOffset Angelegt);

/// <summary>Konten und Faktoren der Anmeldung (über ASP.NET Core Identity); Rechte prüft die Brücke bzw. die Seite.</summary>
/// <summary>Der Datenbankkontext mit den Identity-Tabellen (für die Übersicht in einer Abfrage statt je Konto).</summary>
public sealed record AnmeldeDatenbank(DbContext Kontext);

public sealed class Zugaenge(UserManager<Anmeldekonto> identitaet, IAnmeldeBruecke bruecke, AnmeldeDatenbank datenbank, TimeProvider uhr)
{
    /// <summary>Anmeldekonto zum Fachkonto holen bzw. anlegen; Kennung und Mail werden nachgezogen.</summary>
    public async Task<Anmeldekonto> SicherstellenAsync(Fachkonto konto)
    {
        ArgumentNullException.ThrowIfNull(konto);
        var vorhanden = await identitaet.FindByIdAsync(konto.Id.ToString("D"));
        if (vorhanden is null)
        {
            var neu = new Anmeldekonto { Id = konto.Id, UserName = konto.Kennung, Email = konto.Email, EmailConfirmed = konto.Email is not null };
            Pruefen(await identitaet.CreateAsync(neu));
            return neu;
        }

        if (!string.Equals(vorhanden.UserName, konto.Kennung, StringComparison.Ordinal) || !string.Equals(vorhanden.Email, konto.Email, StringComparison.Ordinal))
        {
            vorhanden.UserName = konto.Kennung;
            vorhanden.Email = konto.Email;
            Pruefen(await identitaet.UpdateAsync(vorhanden));
        }

        return vorhanden;
    }

    public async Task<Anmeldekonto?> NachKennungAsync(string kennung)
        => string.IsNullOrWhiteSpace(kennung) || await bruecke.KontoNachKennungAsync(kennung.Trim().ToLowerInvariant()) is not { } fach
            ? null
            : await SicherstellenAsync(fach);

    // ---------- Zugangslink (Passwort setzen; einmal gültig, verfällt nach AnmeldeOptionen.ZugangslinkTage) ----------

    /// <summary>Link relativ zur Pfad-Basis. Das Token steht hinter „#“ und erreicht so nie ein Server-Log.</summary>
    public async Task<string> ZugangslinkAsync(Guid kontoId)
    {
        var fach = await bruecke.KontoAsync(kontoId) ?? throw new InvalidOperationException("Konto nicht gefunden.");
        var konto = await SicherstellenAsync(fach);
        var token = await identitaet.GeneratePasswordResetTokenAsync(konto);
        await bruecke.ProtokollierenAsync("Anmeldung.Zugangslink", kontoId, "Zugangslink erzeugt");
        return $"zugang?konto={konto.Id:D}#{Base64Url(token)}";
    }

    public async Task<IdentityResult> PasswortMitLinkSetzenAsync(Guid kontoId, string tokenBase64Url, string passwort)
    {
        if (await identitaet.FindByIdAsync(kontoId.ToString("D")) is not { } konto)
        {
            return IdentityResult.Failed(new IdentityError { Description = "Der Link ist ungültig." });
        }

        string token;
        try
        {
            token = Encoding.UTF8.GetString(Convert.FromBase64String(Auffuellen(tokenBase64Url.Replace('-', '+').Replace('_', '/'))));
        }
        catch (FormatException)
        {
            return IdentityResult.Failed(new IdentityError { Description = "Der Link ist ungültig." });
        }

        var ergebnis = await identitaet.ResetPasswordAsync(konto, token, passwort);
        if (ergebnis.Succeeded)
        {
            await identitaet.ResetAccessFailedCountAsync(konto);
            await bruecke.ProtokollierenAsync("Anmeldung.PasswortGesetzt", kontoId, "Passwort über Zugangslink gesetzt");
        }

        return ergebnis;
    }

    // ---------- Passwort ----------

    public async Task<IdentityResult> PasswortAendernAsync(Anmeldekonto konto, string? alt, string neu)
    {
        var ergebnis = await identitaet.HasPasswordAsync(konto)
            ? await identitaet.ChangePasswordAsync(konto, alt ?? "", neu)
            : await identitaet.AddPasswordAsync(konto, neu);
        if (ergebnis.Succeeded)
        {
            await bruecke.ProtokollierenAsync("Anmeldung.PasswortGeaendert", konto.Id, "Passwort geändert");
        }

        return ergebnis;
    }

    // ---------- Zweiter Faktor (TOTP) ----------

    public async Task<AuthenticatorEinrichtung> AuthenticatorAsync(Anmeldekonto konto)
    {
        var schluessel = await identitaet.GetAuthenticatorKeyAsync(konto);
        if (string.IsNullOrEmpty(schluessel))
        {
            await identitaet.ResetAuthenticatorKeyAsync(konto);
            schluessel = await identitaet.GetAuthenticatorKeyAsync(konto) ?? throw new InvalidOperationException("Kein Schlüssel.");
        }

        var aussteller = Uri.EscapeDataString(bruecke.Produkt);
        var uri = $"otpauth://totp/{aussteller}:{Uri.EscapeDataString(konto.UserName ?? "")}?secret={schluessel}&issuer={aussteller}&digits=6&period=30";
        return new AuthenticatorEinrichtung(Gruppiert(schluessel), uri);
    }

    /// <summary>Code prüfen und TOTP einschalten; liefert die Wiederherstellungscodes oder <c>null</c> bei falschem Code.</summary>
    public async Task<IReadOnlyList<string>?> ZweitenFaktorAktivierenAsync(Anmeldekonto konto, string? code)
    {
        var sauber = new string((code ?? "").Where(char.IsAsciiDigit).ToArray());
        if (!await identitaet.VerifyTwoFactorTokenAsync(konto, identitaet.Options.Tokens.AuthenticatorTokenProvider, sauber))
        {
            return null;
        }

        await identitaet.SetTwoFactorEnabledAsync(konto, true);
        var codes = (await identitaet.GenerateNewTwoFactorRecoveryCodesAsync(konto, 10))?.ToList() ?? [];
        await bruecke.ProtokollierenAsync("Anmeldung.ZweiterFaktorEingerichtet", konto.Id, "zweiter Faktor (TOTP) eingerichtet");
        return codes;
    }

    public async Task<IReadOnlyList<string>> WiederherstellungscodesNeuAsync(Anmeldekonto konto)
        => (await identitaet.GenerateNewTwoFactorRecoveryCodesAsync(konto, 10))?.ToList() ?? [];

    /// <summary>TOTP abschalten (eigenes Konto) bzw. zurücksetzen (Verwaltung: Telefon verloren); neuer Schlüssel beim nächsten Einrichten.</summary>
    public async Task ZweitenFaktorZuruecksetzenAsync(Anmeldekonto konto, string grund)
    {
        await identitaet.SetTwoFactorEnabledAsync(konto, false);
        await identitaet.ResetAuthenticatorKeyAsync(konto);
        await identitaet.GenerateNewTwoFactorRecoveryCodesAsync(konto, 0);
        await bruecke.ProtokollierenAsync("Anmeldung.ZweiterFaktorZurueckgesetzt", konto.Id, grund);
    }

    // ---------- Passkeys ----------

    public async Task<IReadOnlyList<PasskeyEintrag>> PasskeysAsync(Anmeldekonto konto)
        => (await identitaet.GetPasskeysAsync(konto)).Select(p => new PasskeyEintrag(Base64Url(p.CredentialId), p.Name ?? "Passkey", p.CreatedAt))
            .OrderBy(p => p.Angelegt).ToList();

    public async Task PasskeyHinzufuegenAsync(Anmeldekonto konto, UserPasskeyInfo passkey, string? bezeichnung)
    {
        ArgumentNullException.ThrowIfNull(passkey);
        passkey.Name = string.IsNullOrWhiteSpace(bezeichnung) ? "Passkey" : bezeichnung.Trim()[..Math.Min(bezeichnung.Trim().Length, 60)];
        Pruefen(await identitaet.AddOrUpdatePasskeyAsync(konto, passkey));
        await bruecke.ProtokollierenAsync("Anmeldung.PasskeyHinzugefuegt", konto.Id, "Passkey hinzugefügt");
    }

    public async Task PasskeyEntfernenAsync(Anmeldekonto konto, string id)
    {
        var credentialId = Convert.FromBase64String(Auffuellen(id.Replace('-', '+').Replace('_', '/')));
        Pruefen(await identitaet.RemovePasskeyAsync(konto, credentialId));
        await bruecke.ProtokollierenAsync("Anmeldung.PasskeyEntfernt", konto.Id, "Passkey entfernt");
    }

    // ---------- Verknüpfte Identitätsdienste ----------

    /// <returns>false, wenn diese externe Kennung schon mit einem anderen Zugang verknüpft ist.</returns>
    public async Task<bool> VerknuepfenAsync(Anmeldekonto konto, ExterneIdentitaet ext)
    {
        ArgumentNullException.ThrowIfNull(ext);
        if (await identitaet.FindByLoginAsync(ext.Anbieter, ext.Schluessel) is { } anderes)
        {
            return anderes.Id == konto.Id;
        }

        Pruefen(await identitaet.AddLoginAsync(konto, new UserLoginInfo(ext.Anbieter, ext.Schluessel, ext.Anzeigename ?? ext.Email ?? ext.Anbieter)));
        await bruecke.ProtokollierenAsync("Anmeldung.Verknuepft", konto.Id, $"{ext.Anbieter} verknüpft");
        return true;
    }

    public async Task<IList<UserLoginInfo>> VerknuepfungenAsync(Anmeldekonto konto) => await identitaet.GetLoginsAsync(konto);

    public async Task TrennenAsync(Anmeldekonto konto, string anbieter, string schluessel)
    {
        Pruefen(await identitaet.RemoveLoginAsync(konto, anbieter, schluessel));
        await bruecke.ProtokollierenAsync("Anmeldung.Getrennt", konto.Id, $"{anbieter} getrennt");
    }

    // ---------- Verwaltung ----------

    public async Task<IReadOnlyList<Zugangsstand>> UebersichtAsync()
    {
        var db = datenbank.Kontext;
        var konten = await db.Set<Anmeldekonto>().AsNoTracking().ToDictionaryAsync(k => k.Id);
        var passkeys = await db.Set<IdentityUserPasskey<Guid>>().AsNoTracking().GroupBy(p => p.UserId).Select(g => new { g.Key, Anzahl = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Anzahl);
        var logins = (await db.Set<IdentityUserLogin<Guid>>().AsNoTracking().ToListAsync()).ToLookup(l => l.UserId, l => l.LoginProvider);
        return (await bruecke.KontenAsync()).Select(f =>
        {
            konten.TryGetValue(f.Id, out var k);
            return new Zugangsstand(f, k?.PasswordHash is not null, passkeys.GetValueOrDefault(f.Id), k?.TwoFactorEnabled == true, logins[f.Id].ToList(),
                k?.LockoutEnd is { } e && e > uhr.GetUtcNow() ? e : null, k?.LetzteAnmeldung);
        }).ToList();
    }

    public async Task SperrenAsync(Guid kontoId, bool sperren)
    {
        var fach = await bruecke.KontoAsync(kontoId) ?? throw new InvalidOperationException("Konto nicht gefunden.");
        var konto = await SicherstellenAsync(fach);
        await identitaet.SetLockoutEndDateAsync(konto, sperren ? DateTimeOffset.MaxValue : null);
        await identitaet.UpdateSecurityStampAsync(konto);   // offene Sitzungen enden
        await bruecke.ProtokollierenAsync(sperren ? "Anmeldung.Gesperrt" : "Anmeldung.Entsperrt", kontoId, sperren ? "Zugang gesperrt" : "Zugang entsperrt");
    }

    private static void Pruefen(IdentityResult ergebnis)
    {
        if (!ergebnis.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", ergebnis.Errors.Select(e => e.Description)));
        }
    }

    private static string Gruppiert(string schluessel)
        => string.Join(' ', Enumerable.Range(0, (schluessel.Length + 3) / 4).Select(i => schluessel.Substring(i * 4, Math.Min(4, schluessel.Length - (i * 4))))).ToLowerInvariant();

    public static string Base64Url(string text) => Base64Url(Encoding.UTF8.GetBytes(text));

    public static string Base64Url(byte[] daten) => Convert.ToBase64String(daten).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Auffuellen(string s) => s.PadRight(s.Length + ((4 - (s.Length % 4)) % 4), '=');
}
