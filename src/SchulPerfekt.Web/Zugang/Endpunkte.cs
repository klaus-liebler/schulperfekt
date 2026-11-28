using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Sustainsys.Saml2.AspNetCore2;
using SchulPerfekt.Application.Zugang;

namespace SchulPerfekt.Web.Zugang;

/// <summary>Endpunkte der Anmeldung außerhalb der Razor-Seiten: Identitätsdienste, Passkey-Optionen, Abmelden.</summary>
public static class AnmeldeEndpunkte
{
    public static void MapAnmeldung(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Start beim Identitätsdienst (GET-Link statt Formular: die CSP form-action 'self' verböte die Weiterleitung nach außen)
        app.MapGet("/anmelden/extern/{verfahren}", async (string verfahren, string? returnUrl, string? zweck, HttpContext http, Anmeldeangebot angebot,
            IServiceProvider dienste, IConfiguration k, ILogger<Anmeldeangebot> log) =>
        {
            if (!Enum.TryParse<Anmeldeverfahren>(verfahren, ignoreCase: true, out var v) || v is not (Anmeldeverfahren.Saml or Anmeldeverfahren.Oidc) || !angebot.Hat(v))
            {
                return Zurueck(http, "anmelden", Anmeldefehler.Verfahren);
            }

            if (v == Anmeldeverfahren.Saml && !await Saml.IdpSicherstellenAsync(dienste.GetRequiredService<IOptionsMonitor<Saml2Options>>().Get(Saml.Schema), k, log))
            {
                return Zurueck(http, "anmelden", Anmeldefehler.NichtErreichbar);
            }

            var eigenschaften = new AuthenticationProperties { RedirectUri = http.Request.PathBase + "/anmelden/extern/fertig" };
            eigenschaften.Items["verfahren"] = v.ToString();
            eigenschaften.Items["ruecksprung"] = returnUrl;
            if (zweck == "verknuepfen")
            {
                if (http.User.FindFirstValue(AnmeldeRegistrierung.KontoClaim) is not { } id)
                {
                    return Results.Redirect(http.Request.PathBase + "/anmelden");
                }

                eigenschaften.Items["zweck"] = "verknuepfen";
                eigenschaften.Items["konto"] = id;
            }

            return Results.Challenge(eigenschaften, [AnmeldeRegistrierung.Schema(v)]);
        }).AllowAnonymous();

        // Rückkehr vom Identitätsdienst: Kennung und MFA-Nachweis auswerten, Zugang finden bzw. verknüpfen
        app.MapGet("/anmelden/extern/fertig", async (HttpContext http, IConfiguration k, UserManager<Anmeldekonto> identitaet,
            SignInManager<Anmeldekonto> anmeldung, Zugaenge zugaenge, IAnmeldeBruecke bruecke, IOptions<AnmeldeOptionen> optionen,
            Anmeldeabschluss abschluss, ILogger<Anmeldeangebot> log) =>
        {
            var ergebnis = await http.AuthenticateAsync(IdentityConstants.ExternalScheme);
            await http.SignOutAsync(IdentityConstants.ExternalScheme);
            if (!ergebnis.Succeeded || ergebnis.Principal is not { } p || ergebnis.Properties?.Items is not { } items
                || !Enum.TryParse<Anmeldeverfahren>(Wert(items, "verfahren"), out var v))
            {
                return Zurueck(http, "anmelden", Anmeldefehler.Abgebrochen);
            }

            var ext = v == Anmeldeverfahren.Saml
                ? ExterneAntwort.AusSaml(p.Claims, Saml.MfaKontexte(k))
                : ExterneAntwort.AusOidc(p.Claims, (k["Oidc:MfaAcr"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            if (ext is null)
            {
                log.LogWarning("{Verfahren}-Antwort ohne verwendbare Kennung; erhaltene Attribute: {Attribute}", v, string.Join(", ", p.Claims.Select(c => c.Type).Distinct()));
                return Zurueck(http, "anmelden", Anmeldefehler.KeineKennung);
            }

            if (v == Anmeldeverfahren.Saml && !Anmelderegeln.ZugehoerigkeitErlaubt(Saml.Zugehoerigkeiten(k), ext.Zugehoerigkeiten))
            {
                await bruecke.ProtokollierenAsync("Anmeldung.Abgelehnt", null, "SAML: Zugehörigkeit nicht erlaubt");
                return Zurueck(http, "anmelden", Anmeldefehler.Zugehoerigkeit);
            }

            var art = v == Anmeldeverfahren.Saml ? Anmeldeart.Saml : Anmeldeart.Oidc;
            if (Wert(items, "zweck") == "verknuepfen")
            {
                var eigenes = await identitaet.GetUserAsync(http.User);
                if (eigenes is null || eigenes.Id.ToString("D") != Wert(items, "konto"))
                {
                    return Results.Redirect(http.Request.PathBase + "/anmelden");
                }

                if (!await zugaenge.VerknuepfenAsync(eigenes, ext))
                {
                    return Zurueck(http, "konto/sicherheit", Anmeldefehler.Verknuepfung);
                }

                await anmeldung.RefreshSignInAsync(eigenes);
                return Results.Redirect(http.Request.PathBase + "/konto/sicherheit?ok=verknuepft");
            }

            var konto = await identitaet.FindByLoginAsync(ext.Anbieter, ext.Schluessel);
            if (konto is null && optionen.Value.SsoPerMailZuordnen && ext.Email is { Length: > 0 } mail && await bruecke.KontoNachMailAsync(mail) is { Aktiv: true } fach)
            {
                konto = await zugaenge.SicherstellenAsync(fach);
                await zugaenge.VerknuepfenAsync(konto, ext);
                log.LogInformation("{Verfahren}: Zugang {Konto} über die Mailadresse zugeordnet und verknüpft", v, Anmeldeabschluss.Pseudonym(konto.Id));
            }

            if (konto is null)
            {
                await bruecke.ProtokollierenAsync("Anmeldung.Abgelehnt", null, $"{v}: Kennung nicht verknüpft");
                return Zurueck(http, "anmelden", Anmeldefehler.Unbekannt);
            }

            return Results.Redirect(http.Request.PathBase + "/" + await abschluss.AbschliessenAsync(http, konto, art, ext.MfaNachgewiesen, Wert(items, "ruecksprung")));
        }).AllowAnonymous();

        // Passkey: Optionen für die Anmeldung (auffindbarer Passkey, ohne Kennung). Der Browser schickt das Ergebnis per Formular an /anmelden.
        app.MapPost("/anmelden/passkey/optionen", async (HttpContext http, IAntiforgery antiforgery, Anmeldeangebot angebot, SignInManager<Anmeldekonto> anmeldung) =>
        {
            if (!angebot.Hat(Anmeldeverfahren.Passkey))
            {
                return Results.NotFound();
            }

            if (!await GueltigAsync(antiforgery, http))
            {
                return Results.BadRequest();
            }

            http.Response.Headers.CacheControl = "no-store";
            return Results.Content(await anmeldung.MakePasskeyRequestOptionsAsync(null), "application/json");
        }).AllowAnonymous();

        // Passkey: Optionen zum Hinzufügen (nur angemeldet, nur für das eigene Konto)
        app.MapPost("/konto/sicherheit/passkey/optionen", async (HttpContext http, IAntiforgery antiforgery, Anmeldeangebot angebot,
            UserManager<Anmeldekonto> identitaet, SignInManager<Anmeldekonto> anmeldung, IAnmeldeBruecke bruecke) =>
        {
            if (!angebot.Hat(Anmeldeverfahren.Passkey))
            {
                return Results.NotFound();
            }

            if (!await GueltigAsync(antiforgery, http) || await identitaet.GetUserAsync(http.User) is not { } konto)
            {
                return Results.BadRequest();
            }

            http.Response.Headers.CacheControl = "no-store";
            var name = (await bruecke.KontoAsync(konto.Id))?.Name ?? konto.UserName ?? "";
            return Results.Content(await anmeldung.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
            {
                Id = konto.Id.ToString("D"),
                Name = konto.UserName ?? konto.Id.ToString("D"),
                DisplayName = name,
            }), "application/json");
        }).RequireAuthorization();

        app.MapPost("/abmelden", async (SignInManager<Anmeldekonto> anmeldung) =>
        {
            await anmeldung.SignOutAsync();
            return Results.LocalRedirect("~/anmelden");
        });
    }

    /// <summary>Einen Claim der laufenden Sitzung ersetzen (z. B. die aktive Rolle) – Sicherheitsstempel und Anmeldekonto bleiben.</summary>
    public static async Task ClaimsErsetzenAsync(HttpContext http, string typ, IEnumerable<string> werte)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (http.User.Identity is not ClaimsIdentity alt || !alt.IsAuthenticated)
        {
            return;
        }

        var neu = new ClaimsIdentity(alt.Claims.Where(c => c.Type != typ), alt.AuthenticationType, alt.NameClaimType, alt.RoleClaimType);
        neu.AddClaims(werte.Select(w => new Claim(typ, w)));
        var ergebnis = await http.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        await http.SignInAsync(IdentityConstants.ApplicationScheme, new ClaimsPrincipal(neu), ergebnis.Properties);
    }

    private static string? Wert(IDictionary<string, string?> items, string schluessel) => items.TryGetValue(schluessel, out var w) ? w : null;

    private static IResult Zurueck(HttpContext http, string seite, string fehler) => Results.Redirect($"{http.Request.PathBase}/{seite}?fehler={fehler}");

    private static async Task<bool> GueltigAsync(IAntiforgery antiforgery, HttpContext http)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(http);
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }
}

/// <summary>QR-Code als SVG-Daten-URI (für &lt;img&gt;; die CSP erlaubt img-src data:).</summary>
public static class QrCode
{
    public static string SvgDatenUri(string inhalt)
    {
        using var daten = QRCoder.QRCodeGenerator.GenerateQrCode(inhalt, QRCoder.QRCodeGenerator.ECCLevel.M);
        var svg = new QRCoder.SvgQRCode(daten).GetGraphic(4);
        return "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(svg));
    }
}
