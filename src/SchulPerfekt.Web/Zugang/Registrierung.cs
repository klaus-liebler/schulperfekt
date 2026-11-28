using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SchulPerfekt.Application.Zugang;

namespace SchulPerfekt.Web.Zugang;

/// <summary>Welche Anmeldeverfahren diese Instanz anbietet (aus der Konfiguration, beim Start festgelegt).</summary>
public sealed class Anmeldeangebot(IReadOnlySet<Anmeldeverfahren> verfahren, string samlName, string oidcName)
{
    public IReadOnlySet<Anmeldeverfahren> Verfahren { get; } = verfahren;

    public string SamlName { get; } = samlName;

    public string OidcName { get; } = oidcName;

    public bool Hat(Anmeldeverfahren v) => Verfahren.Contains(v);
}

/// <summary>Feste Fehlermeldungen der Anmeldung (per Code in der Adresse, damit niemand fremden Text auf die Anmeldeseite bringt).</summary>
public static class Anmeldefehler
{
    public const string NichtErreichbar = "nicht-erreichbar";
    public const string Antwort = "antwort";
    public const string Abgebrochen = "abgebrochen";
    public const string KeineKennung = "keine-kennung";
    public const string Zugehoerigkeit = "zugehoerigkeit";
    public const string Unbekannt = "unbekannt";
    public const string Gesperrt = "gesperrt";
    public const string Verfahren = "verfahren";
    public const string Verknuepfung = "verknuepfung";

    public static string? Text(string? code) => code switch
    {
        NichtErreichbar => "Der Identitätsdienst ist gerade nicht erreichbar. Bitte später erneut versuchen.",
        Antwort => "Die Antwort des Identitätsdienstes konnte nicht verarbeitet werden. Bitte erneut versuchen; besteht das Problem weiter, die Verwaltung informieren.",
        Abgebrochen => "Die Anmeldung über den Identitätsdienst ist fehlgeschlagen oder wurde abgebrochen.",
        KeineKennung => "Der Identitätsdienst hat keine dauerhafte Kennung übermittelt. Bitte beim Betreiber des Identitätsdienstes melden.",
        Zugehoerigkeit => "Mit diesem Konto ist die Anmeldung hier nicht vorgesehen.",
        Unbekannt => "Mit diesem Konto ist noch kein Zugang verknüpft. Bitte einmal mit Zugangslink, Passwort oder Passkey anmelden und unter "
                     + "„Anmeldung und Sicherheit“ verknüpfen – oder die Verwaltung um einen Zugangslink bitten.",
        Gesperrt => "Dieser Zugang ist gesperrt oder nach zu vielen Fehlversuchen vorübergehend gesperrt.",
        Verfahren => "Dieses Anmeldeverfahren ist hier nicht freigeschaltet.",
        Verknuepfung => "Die Verknüpfung war nicht möglich – vermutlich ist dieses Konto des Identitätsdienstes schon mit einem anderen Zugang verknüpft.",
        _ => null,
    };
}

/// <summary>Registrierung: ASP.NET Core Identity (Cookies, SignInManager, Passkeys, TOTP) und die freigeschalteten Verfahren.</summary>
public static class AnmeldeRegistrierung
{
    public const string OidcSchema = "oidc";

    /// <summary>Claim-Typ der Anmeldekonto-Id (der Typ NameIdentifier bleibt frei für die Kennung des Fachmodells).</summary>
    public const string KontoClaim = "anmeldung:konto";

    public const string KennungClaim = "anmeldung:kennung";

    /// <param name="praefix">Präfix der Cookie-Namen (z. B. „fraktionperfekt“).</param>
    /// <param name="oeffentlicheAdresse">Öffentliche Adresse mit Pfad (für SAML-Metadaten und -Rücksprung).</param>
    /// <param name="claimsUebernehmen">Beim Auffrischen der Sitzung (Sicherheitsstempel, Rollen geändert): Wahl der Person aus der alten Sitzung
    /// übernehmen, z. B. die aktive Rolle (alte Sitzung, neue Identität).</param>
    /// <param name="anwendungsCookie">Systemeigene Ergänzungen am Anmelde-Cookie (z. B. eigene Anmeldeseiten für Portale).</param>
    public static IServiceCollection AddAnmeldung<TKontext, TBruecke>(this IServiceCollection dienste, IConfiguration k, string schluesselOrdner,
        string praefix, string oeffentlicheAdresse, Action<ClaimsPrincipal, ClaimsIdentity>? claimsUebernehmen = null,
        Action<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>? anwendungsCookie = null)
        where TKontext : DbContext
        where TBruecke : class, IAnmeldeBruecke
    {
        var optionen = k.GetSection(AnmeldeOptionen.Abschnitt).Get<AnmeldeOptionen>() ?? new AnmeldeOptionen();
        dienste.Configure<AnmeldeOptionen>(k.GetSection(AnmeldeOptionen.Abschnitt));
        var oidc = !string.IsNullOrWhiteSpace(k["Oidc:Authority"]) && !string.IsNullOrWhiteSpace(k["Oidc:ClientId"]);
        var verfahren = optionen.Wirksam(Saml.Konfiguriert(k), oidc);
        dienste.AddSingleton(new Anmeldeangebot(verfahren, k["Saml:Anzeigename"] ?? "Organisationskonto", k["Oidc:Anzeigename"] ?? "Firmenkonto"));
        dienste.AddScoped<IAnmeldeBruecke, TBruecke>();

        dienste.AddIdentityCore<Anmeldekonto>(o =>
            {
                o.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyz0123456789._-@";
                o.Password.RequiredLength = AnmeldeOptionen.MinPasswortLaenge;
                o.Password.RequireDigit = o.Password.RequireLowercase = o.Password.RequireUppercase = o.Password.RequireNonAlphanumeric = false;
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = Math.Max(1, optionen.SperreNachFehlversuchen);
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(Math.Max(1, optionen.SperreMinuten));
                o.ClaimsIdentity.UserIdClaimType = KontoClaim;
                o.ClaimsIdentity.UserNameClaimType = KennungClaim;
                o.Stores.SchemaVersion = IdentitySchemaVersions.Version3;   // mit Passkeys
                o.Tokens.PasswordResetTokenProvider = TokenOptions.DefaultProvider;
            })
            .AddEntityFrameworkStores<TKontext>()
            .AddDefaultTokenProviders()
            .AddSignInManager()
            .AddClaimsPrincipalFactory<BrueckenClaims>()
            .AddErrorDescriber<DeutscheIdentityFehler>();
        dienste.AddScoped<IUserConfirmation<Anmeldekonto>, AktivesFachkonto>();
        // Zugangslinks (Passwort setzen) gelten einige Tage; neues Passwort = neuer Stempel = Link verbraucht
        dienste.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromDays(Math.Clamp(optionen.ZugangslinkTage, 1, 30)));
        dienste.Configure<IdentityPasskeyOptions>(o =>
        {
            o.UserVerificationRequirement = "required";   // Gerät prüft PIN/Biometrie: Passkey gilt als zweiter Faktor
            o.ResidentKeyRequirement = "required";         // Anmeldung ohne Kennung (auffindbarer Passkey)
            if (k["Anmeldung:PasskeyDomain"] is { Length: > 0 } domain)
            {
                o.ServerDomain = domain;
            }
        });
        // Rollen oder Sperre geändert: Sitzung binnen einer Minute neu gebildet (bzw. beendet), die Wahl der Person (aktive Rolle) bleibt
        dienste.Configure<SecurityStampValidatorOptions>(o =>
        {
            o.ValidationInterval = TimeSpan.FromMinutes(1);
            o.TimeProvider = TimeProvider.System;   // Anmeldung in Realzeit, auch wenn die Anwendung eine Spielzeit hat (Schulungsbetrieb)
            o.OnRefreshingPrincipal = ctx =>
            {
                // Identity bildet die Sitzung neu und verliert dabei, wie angemeldet wurde: Anmeldeart und MFA-Nachweis übernehmen
                if (ctx.CurrentPrincipal is { } bisher && ctx.NewPrincipal?.Identity is ClaimsIdentity frisch)
                {
                    foreach (var c in bisher.Claims.Where(c => c.Type is ClaimTypes.AuthenticationMethod or "amr").ToList())
                    {
                        if (!frisch.HasClaim(c.Type, c.Value))
                        {
                            frisch.AddClaim(new Claim(c.Type, c.Value));
                        }
                    }
                }

                if (claimsUebernehmen is not null && ctx.CurrentPrincipal is { } alt && ctx.NewPrincipal?.Identity is ClaimsIdentity neu)
                {
                    claimsUebernehmen(alt, neu);
                }

                return Task.CompletedTask;
            };
        });

        var anmeldung = dienste.AddAuthentication(o =>
        {
            o.DefaultScheme = IdentityConstants.ApplicationScheme;
            o.DefaultSignInScheme = IdentityConstants.ExternalScheme;
        });
        anmeldung.AddIdentityCookies(c =>
        {
            c.ApplicationCookie!.Configure(o =>
            {
                o.LoginPath = "/anmelden";
                o.AccessDeniedPath = "/anmelden";
                o.Cookie.Name = praefix + ".anmeldung";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.TimeProvider = TimeProvider.System;
                o.ExpireTimeSpan = TimeSpan.FromHours(12);
                o.SlidingExpiration = true;
                o.Events.OnValidatePrincipal = async ctx =>
                {
                    await SecurityStampValidator.ValidatePrincipalAsync(ctx);
                    // Fachkonto gesperrt oder ohne Rolle: Sitzung sofort beenden
                    if (ctx.Principal?.FindFirstValue(KontoClaim) is { } id && Guid.TryParse(id, out var kontoId)
                        && await ctx.HttpContext.RequestServices.GetRequiredService<IAnmeldeBruecke>().KontoAsync(kontoId, ctx.HttpContext.RequestAborted) is not { Aktiv: true })
                    {
                        ctx.RejectPrincipal();
                        await ctx.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                    }
                };
                anwendungsCookie?.Invoke(o);
            });
            c.ExternalCookie!.Configure(o =>
            {
                o.Cookie.Name = praefix + ".extern";
                o.Cookie.HttpOnly = true;
                o.TimeProvider = TimeProvider.System;
                o.Cookie.SameSite = SameSiteMode.Lax;   // kommt per Weiterleitung vom Identitätsdienst zurück
                o.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            });
            c.TwoFactorUserIdCookie!.Configure(o =>
            {
                o.Cookie.Name = praefix + ".zweiterfaktor";
                o.Cookie.HttpOnly = true;
                o.TimeProvider = TimeProvider.System;
                o.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            });
        });
        dienste.AddScoped<AuthenticationStateProvider, SitzungsPruefung>();

        if (verfahren.Contains(Anmeldeverfahren.Saml))
        {
            anmeldung.AddSaml(k, oeffentlicheAdresse, schluesselOrdner);
        }

        if (verfahren.Contains(Anmeldeverfahren.Oidc))
        {
            anmeldung.AddOpenIdConnect(OidcSchema, o =>
            {
                o.SignInScheme = IdentityConstants.ExternalScheme;
                o.Authority = k["Oidc:Authority"];
                o.ClientId = k["Oidc:ClientId"];
                o.ClientSecret = k["Oidc:ClientSecret"] is { Length: > 0 } geheim ? geheim : null;   // nur per Umgebung/Geheimnisablage
                o.ResponseType = "code";
                o.UsePkce = true;
                o.CallbackPath = "/signin-oidc";
                o.MapInboundClaims = false;
                o.SaveTokens = false;
                o.GetClaimsFromUserInfoEndpoint = k.GetValue("Oidc:UserInfo", false);
                o.RequireHttpsMetadata = k.GetValue("Oidc:HttpsMetadata", true);
                o.Scope.Clear();
                foreach (var s in ("openid profile email " + k["Oidc:Scopes"]).Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal))
                {
                    o.Scope.Add(s);
                }

                o.TokenValidationParameters.NameClaimType = "name";
                o.Events.OnTicketReceived = ctx =>
                {
                    // Zwischen-Cookie klein halten: nur die Claims, die die Anmeldung auswertet
                    if (ctx.Principal?.Identity is ClaimsIdentity quelle)
                    {
                        var schmal = new ClaimsIdentity(quelle.AuthenticationType, "name", "role");
                        schmal.AddClaims(quelle.Claims.Where(c => ExterneAntwort.OidcBenoetigt.Contains(c.Type)).Select(c => new Claim(c.Type, c.Value)));
                        ctx.Principal = new ClaimsPrincipal(schmal);
                    }

                    return Task.CompletedTask;
                };
                o.Events.OnRemoteFailure = ctx =>
                {
                    ctx.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Anmeldung.Oidc")
                        .LogWarning(ctx.Failure, "OIDC: Anmeldung fehlgeschlagen");
                    ctx.Response.Redirect($"{ctx.Request.PathBase}/anmelden?fehler={Anmeldefehler.Abgebrochen}");
                    ctx.HandleResponse();
                    return Task.CompletedTask;
                };
            });
        }

        dienste.AddScoped<Anmeldeabschluss>();
        dienste.AddScoped<Zugaenge>();
        dienste.AddScoped(d => new AnmeldeDatenbank(d.GetRequiredService<TKontext>()));
        dienste.AddSingleton<Anmeldebremse>();
        return dienste;
    }

    public static string Schema(Anmeldeverfahren v) => v == Anmeldeverfahren.Saml ? Saml.Schema : OidcSchema;

    /// <summary>Middleware vor UseAuthentication: Fehler am SAML-Rücksprung sichtbar machen statt einer leeren 500-Seite.</summary>
    public static void UseAnmeldung(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (app.Services.GetRequiredService<Anmeldeangebot>().Hat(Anmeldeverfahren.Saml))
        {
            app.UseSamlFehler();
        }
    }
}

/// <summary>Nur aktive Fachkonten dürfen sich anmelden – mit jedem Verfahren.</summary>
internal sealed class AktivesFachkonto(IAnmeldeBruecke bruecke) : IUserConfirmation<Anmeldekonto>
{
    public async Task<bool> IsConfirmedAsync(UserManager<Anmeldekonto> manager, Anmeldekonto user)
        => user is not null && await bruecke.KontoAsync(user.Id) is { Aktiv: true };
}

/// <summary>Claims der Sitzung: Anmeldekonto (Id, Kennung, Sicherheitsstempel) plus die Claims, die die Anwendung liest (Brücke).</summary>
internal sealed class BrueckenClaims(UserManager<Anmeldekonto> verwaltung, IOptions<IdentityOptions> optionen, IAnmeldeBruecke bruecke)
    : UserClaimsPrincipalFactory<Anmeldekonto>(verwaltung, optionen)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Anmeldekonto user)
    {
        var basis = await base.GenerateClaimsAsync(user);
        // Name der Identität = Anzeigename aus dem Fachmodell (ClaimTypes.Name), Rollen wie in der Anwendung (ClaimTypes.Role)
        var id = new ClaimsIdentity(basis.Claims, IdentityConstants.ApplicationScheme, ClaimTypes.Name, ClaimTypes.Role);
        if (await bruecke.KontoAsync(user.Id) is { Aktiv: true } konto)
        {
            id.AddClaims(bruecke.Claims(konto));
        }

        return id;
    }
}

/// <summary>Laufende Blazor-Verbindungen jede Minute nachprüfen: Sicherheitsstempel gleich und Fachkonto noch aktiv?</summary>
internal sealed class SitzungsPruefung(ILoggerFactory log, IServiceScopeFactory bereiche, IOptions<IdentityOptions> optionen)
    : RevalidatingServerAuthenticationStateProvider(log)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromMinutes(1);

    protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState zustand, CancellationToken abbruch)
    {
        ArgumentNullException.ThrowIfNull(zustand);
        if (zustand.User.Identity?.IsAuthenticated != true)
        {
            return true;
        }

        await using var bereich = bereiche.CreateAsyncScope();
        var verwaltung = bereich.ServiceProvider.GetRequiredService<UserManager<Anmeldekonto>>();
        if (await verwaltung.GetUserAsync(zustand.User) is not { } konto
            || await bereich.ServiceProvider.GetRequiredService<IAnmeldeBruecke>().KontoAsync(konto.Id, abbruch) is not { Aktiv: true })
        {
            return false;
        }

        return !verwaltung.SupportsUserSecurityStamp
               || zustand.User.FindFirstValue(optionen.Value.ClaimsIdentity.SecurityStampClaimType) == await verwaltung.GetSecurityStampAsync(konto);
    }
}

/// <summary>
/// Schutz gegen Passwort-Raten zusätzlich zur Sperre von Identity: je IP-Adresse und Kennung ab dem 5. Fehlversuch eine Wartezeit,
/// die sich verdoppelt (15 s, 30 s, … höchstens 5 min). Erfolgreiche Anmeldung setzt zurück.
/// </summary>
public sealed class Anmeldebremse(TimeProvider uhr)
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int Fehler, DateTimeOffset Bis)> stand = new(StringComparer.Ordinal);

    private static string Schluessel(string? ip, string kennung) => $"{ip}|{kennung.Trim().ToLowerInvariant()}";

    /// <summary>Verbleibende Wartezeit; <c>null</c> = darf versuchen.</summary>
    public TimeSpan? Wartezeit(string? ip, string kennung)
        => stand.TryGetValue(Schluessel(ip, kennung), out var s) && s.Bis > uhr.GetUtcNow() ? s.Bis - uhr.GetUtcNow() : null;

    public void Fehlversuch(string? ip, string kennung)
    {
        var jetzt = uhr.GetUtcNow();
        stand.AddOrUpdate(Schluessel(ip, kennung), _ => (1, DateTimeOffset.MinValue), (_, s) =>
        {
            var n = s.Fehler + 1;
            return (n, n >= 5 ? jetzt.AddSeconds(Math.Min(300, 15 * Math.Pow(2, n - 5))) : DateTimeOffset.MinValue);
        });
        if (stand.Count > 10_000)
        {
            foreach (var alt in stand.Where(x => x.Value.Bis < jetzt.AddHours(-1)).Select(x => x.Key).ToList())
            {
                stand.TryRemove(alt, out _);
            }
        }
    }

    public void Erfolg(string? ip, string kennung) => stand.TryRemove(Schluessel(ip, kennung), out _);
}

/// <summary>Meldungen von Identity auf Deutsch (nur die, die Personen zu sehen bekommen).</summary>
internal sealed class DeutscheIdentityFehler : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => new() { Code = nameof(PasswordTooShort), Description = $"Das Passwort braucht mindestens {length} Zeichen." };

    public override IdentityError PasswordMismatch() => new() { Code = nameof(PasswordMismatch), Description = "Das bisherige Passwort stimmt nicht." };

    public override IdentityError InvalidToken() => new() { Code = nameof(InvalidToken), Description = "Der Link ist abgelaufen oder wurde schon verwendet." };

    public override IdentityError DuplicateUserName(string userName) => new() { Code = nameof(DuplicateUserName), Description = $"Die Kennung „{userName}“ ist schon vergeben." };

    public override IdentityError InvalidUserName(string? userName) => new() { Code = nameof(InvalidUserName), Description = $"Die Kennung „{userName}“ enthält unzulässige Zeichen." };

    public override IdentityError UserAlreadyHasPassword() => new() { Code = nameof(UserAlreadyHasPassword), Description = "Es gibt schon ein Passwort." };

    public override IdentityError LoginAlreadyAssociated() => new() { Code = nameof(LoginAlreadyAssociated), Description = "Dieses Konto des Identitätsdienstes ist schon verknüpft." };

    public override IdentityError DefaultError() => new() { Code = nameof(DefaultError), Description = "Das hat nicht geklappt." };
}
