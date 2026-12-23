using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Radzen;
using Serilog;
using SchulPerfekt.Adapters.Mocks;
using SchulPerfekt.Application;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Infrastructure;
using SchulPerfekt.Infrastructure.Persistenz;
using SchulPerfekt.Infrastructure.Startdaten;
using SchulPerfekt.Web.Sicherheit;

using SchulPerfekt.Web.Zugang;
using CorePerfect.Sicherheit;

namespace SchulPerfekt.Web;

/// <summary>Dienste und Pipeline des Servers (Verwaltung, REST-API, PWA-Auslieferung, Monitore).</summary>
public static class Startkonfiguration
{
    public static void DiensteEinrichten(WebApplicationBuilder builder)
    {
        var datenverzeichnis = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Speicher:Daten"] ?? "data");
        builder.Services.AddSerilog((dienste, log) => log
            .ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .WriteTo.Console(formatProvider: System.Globalization.CultureInfo.GetCultureInfo("de-DE"))
            .WriteTo.File(Path.Combine(datenverzeichnis, "logs", "schulperfekt-.log"), rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30,
                formatProvider: System.Globalization.CultureInfo.GetCultureInfo("de-DE")));

        // Schulungsbetrieb (FK-14): Instanz mit Spielzeit, Sprungmarken und eigener Datenbank
        var schulung = builder.Configuration.GetSection("Schulung").Get<Schulung.Schulungsoptionen>() ?? new Schulung.Schulungsoptionen();
        builder.Services.AddSingleton(schulung);

        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddRadzenComponents();
        // Anmeldung (seit 28.11.2026): ASP.NET Core Identity, Baustein Zugang wie in VhsPerfekt und FraktionPerfekt – Passwort + zweiter Faktor
        // (Pflicht für Rollen mit Freigaben, FK-01 R6), Passkeys, SAML/OIDC der Schulträger per Konfiguration; Klick-Anmeldung nur im
        // Testsystem, im Schulungsbetrieb und in einer Lerninstanz. Cookie je Schulungsinstanz (FK-14 R8), Sitzung in Realzeit (FK-14 R6).
        builder.Services.AddAnmeldeOberflaeche<Components.Layout.LeeresLayout, Components.Zugang.AnmeldeKopf>();
        builder.Services.AddAnmeldung<Application.Daten.Datenbank, Zugang.SchulPerfektBruecke>(builder.Configuration,
            Path.Combine(datenverzeichnis, "schluessel"), schulung.Aktiv ? "schulperfekt." + schulung.Instanz : "schulperfekt",
            builder.Configuration["OeffentlicheAdresse"] ?? "http://localhost:5300/", Zugang.SchulPerfektBruecke.SitzungUebernehmen, o =>
            {
                o.ExpireTimeSpan = TimeSpan.FromHours(10);
                // Anmeldung aus einer inzwischen neu aufgebauten Datenbank (Schule gibt es nicht mehr, z. B. nach Vorlagen-Neubau oder Sprung im
                // Schulungsbetrieb): verwerfen statt Fehler 500 – die Person landet auf der Anmeldeseite. Das Konto prüft der Baustein.
                var baustein = o.Events.OnValidatePrincipal;
                o.Events.OnValidatePrincipal = async k =>
                {
                    await baustein(k);
                    if (k.Principal is { } p && Anspruch.Wert(p, Anspruch.SchuleId) is { } sid)
                    {
                        var db = k.HttpContext.RequestServices.GetRequiredService<Application.Daten.Datenbank>();
                        if (!await db.Q<Domain.Mandanten.Schule>().AnyAsync(x => x.Id == sid))
                        {
                            k.RejectPrincipal();
                            await Microsoft.AspNetCore.Authentication.AuthenticationHttpContextExtensions.SignOutAsync(k.HttpContext, Microsoft.AspNetCore.Identity.IdentityConstants.ApplicationScheme);
                        }
                    }
                };
                // REST-API: 401 statt Umleitung (PWA)
                o.Events.OnRedirectToLogin = k =>
                {
                    if (k.Request.Path.StartsWithSegments("/api"))
                    {
                        k.Response.StatusCode = 401;
                    }
                    else
                    {
                        k.Response.Redirect(k.RedirectUri);
                    }

                    return Task.CompletedTask;
                };
            });
        // Mehrsprachige Oberfläche (coreperfect, WK-701 ff.): Sprachpakete dieses Systems vor denen von coreperfect.
        CorePerfect.Oberflaeche.Sprache.SprachenErweiterungen.AddCorePerfectSprachen(builder.Services, builder.Configuration, typeof(Components.App).Assembly);
        builder.Services.AddAuthorization();
        if (schulung.Aktiv)
        {
            builder.Services.AddAntiforgery(o => o.Cookie.Name = ".schulperfekt.formschutz." + schulung.Instanz);
        }

        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<Arbeitsbereich>();
        builder.Services.AddScoped<Application.Bedienhilfen.Allessuche>();
        CorePerfect.Oberflaeche.BefehleErweiterungen.AddBefehle(builder.Services, SchulPerfektBefehle.Registrieren);   // Befehlssuche, Tastaturbefehle (coreperfect)
        builder.Services.AddScoped<Application.Bedienhilfen.Schnellmeldung>();
        builder.Services.AddScoped<Application.Notfall.HilferufDienst>();
        builder.Services.AddSingleton<Proxyvertrauen>();
        builder.Services.AddScoped<BrowserSignatur>();
        builder.Services.AddScoped<Application.Vertretung.IPlanmelder, Echtzeit.PlanmelderPort>();
        builder.Services.AddDataProtection().SetApplicationName("SchulPerfekt")
            .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(datenverzeichnis, "schluessel")));
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<Echtzeit.Planmelder>();
        builder.Services.AddSingleton<Podium.GameManager>();

        var adresse = new Uri(builder.Configuration["OeffentlicheAdresse"] ?? "http://localhost:5300/");
        builder.Services.AddSchulPerfektAnwendung(adresse);
        builder.Services.AddSingleton<Application.Bedienhilfen.ITourverzeichnis, Api.Tourverzeichnis>();

        // Spielzeit (FK-14): im Schulungsbetrieb immer (angehalten bis zur Startmarke), in der Entwicklung mit „Entwicklung:Zeitpunkt“
        // (Vorführungen und Emulator-Test zur Unterrichtszeit, z. B. „Montag 08:05“); sonst die echte Uhr
        Spielzeit? spielzeit = null;
        if (schulung.Aktiv)
        {
            spielzeit = new Spielzeit(Schulung.Drehbuch.Beginn, tempo: 0);
        }
        else if (builder.Environment.IsDevelopment() && builder.Configuration["Entwicklung:Zeitpunkt"] is { } zeitpunkt
            && DateTimeOffset.TryParse(zeitpunkt, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var start))
        {
            spielzeit = new Spielzeit(start);
        }

        if (spielzeit is not null)
        {
            builder.Services.AddSingleton(spielzeit);
            builder.Services.AddSingleton<TimeProvider>(spielzeit);
        }

        Spieluhr.Uhr = (TimeProvider?)spielzeit ?? TimeProvider.System;
        var verbindung = builder.Configuration.GetConnectionString("SchulPerfekt") ?? Infrastructure.Registrierung.StandardVerbindung;
        builder.Services.AddSingleton(new Schulungsdatenbanken(verbindung));
        if (schulung.Aktiv)
        {
            builder.Services.AddSingleton<Schulung.Schulungsbetrieb>();
        }
        builder.Services.AddSchulPerfektInfrastruktur(builder.Configuration, datenverzeichnis);
        builder.Services.AddSchulPerfektMocks();
        builder.Services.AddSchulPerfektZustellung(builder.Configuration, datenverzeichnis);
        builder.Services.AddSingleton(builder.Configuration.GetSection("Betrieb").Get<Application.Betrieb.BetriebOptionen>() ?? new Application.Betrieb.BetriebOptionen());
        builder.Services.AddSingleton(builder.Configuration.GetSection("Geraete").Get<Application.Geraete.GeraeteApp>() ?? new Application.Geraete.GeraeteApp());
        builder.Services.AddSingleton(builder.Configuration.GetSection("Video").Get<Application.Video.Videooptionen>() ?? new Application.Video.Videooptionen());
        builder.Services.AddSingleton(builder.Configuration.GetSection("Netz").Get<Application.Netz.Netzoptionen>() ?? new Application.Netz.Netzoptionen());
        if (!builder.Configuration.GetValue("Hintergrund:Aus", false) && !schulung.VorlagenBauen)
        {
            builder.Services.AddSchulPerfektHintergrund();
            if (spielzeit is not null)
            {
                // Zeitplaner nach Spielzeit statt nach der echten Uhr (FK-14 R5)
                foreach (var quartz in builder.Services.Where(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(Quartz.QuartzHostedService)).ToList())
                {
                    builder.Services.Remove(quartz);
                }

                builder.Services.AddHostedService<Infrastructure.Hintergrund.Spielzeitplaner>();
            }

            if (schulung.Aktiv)
            {
                // Drehbuch der Woche und Alltag jedes Schultags nach Spielzeit (FK-14 A4)
                builder.Services.AddHostedService<Schulung.Drehbuchtakt>();
            }
            else if (builder.Configuration.GetValue("Startdaten:Demoschule", true) && builder.Configuration.GetValue("Startdaten:Alltag", true))
            {
                // Alltag der Demoschule relativ zu heute (nicht für die Vorführung „Schulwoche“, die ihre Woche selbst erzählt)
                builder.Services.AddHostedService<Startdaten.AlltagTakt>();
            }
        }
    }

    public static async Task<int> StartenAsync(WebApplication app)
    {
        var schulung = app.Services.GetRequiredService<Schulung.Schulungsoptionen>();
        try
        {
            if (schulung.Aktiv)
            {
                // FK-14 A1/A2: Bau-Datenbank leer anlegen bzw. Instanzdatenbank aus der Vorlage der Startmarke kopieren und Kennzeichnung prüfen
                if (schulung.VorlagenBauen)
                {
                    await Schulung.Vorlagenbau.VorbereitenAsync(app.Services.GetRequiredService<Schulungsdatenbanken>());
                }
                else
                {
                    await app.Services.GetRequiredService<Schulung.Schulungsbetrieb>().VorbereitenAsync();
                }
            }

            await using var scope = app.Services.CreateAsyncScope();
            var fabrik = scope.ServiceProvider.GetRequiredService<IDbContextFactory<PostgresDatenbank>>();
            await using var db = await fabrik.CreateDbContextAsync();
            await DatenbankInitialisierung.InitialisierenAsync(db, !schulung.Aktiv && app.Configuration.GetValue("Datenbank:BeiAbweichungNeuAnlegen", false));
            if (app.Configuration.GetValue("Startdaten:Demoschule", true))
            {
                var profil = scope.ServiceProvider.GetRequiredService<ILandesprofile>().Profil(app.Configuration["Startdaten:Landesprofil"] ?? "nrw");
                var demo = await Startdatenlader.LadenAsync(db, profil, scope.ServiceProvider.GetRequiredService<TimeProvider>());
                if (demo is not null)
                {
                    app.Logger.LogInformation("Demodaten der Grundschule am Lindenhof angelegt");
                    await Startdaten.Ergaenzungen.AnlegenAsync(app.Services, demo);
                    var gymnasium = await Startdatenlader.GymnasiumAsync(db, profil, scope.ServiceProvider.GetRequiredService<TimeProvider>());
                    app.Logger.LogInformation("Demodaten des Gymnasiums Lindenbrück (Oberstufe) angelegt");
                    try
                    {
                        await Startdaten.Ergaenzungen.OberstufeAsync(app.Services, gymnasium);
                    }
                    catch (Domain.Gemeinsam.FachlicherFehler fehler)
                    {
                        // Demodaten dürfen den Start nie verhindern; der Fehler steht im Log
                        app.Logger.LogWarning("Oberstufen-Demodaten unvollständig: {Meldung}", fehler.Message);
                    }
                }
            }
        }
        catch (DatenbankschemaVeraltetException fehler)
        {
            app.Logger.LogCritical("{Meldung}{Hinweis}", fehler.Message, schulung.Aktiv
                ? " Schulungsbetrieb: Die Vorlagen gehören zu einem anderen Softwarestand – bitte neu bauen (werkzeuge/instanzen.ps1 vorlagen) und die Instanzen neu anlegen (FK-14 R4)."
                : "");
            return 2;
        }
        catch (Exception fehler) when (schulung.Aktiv && fehler is InvalidOperationException or Npgsql.PostgresException)
        {
            app.Logger.LogCritical("Schulungsbetrieb: {Meldung}", fehler.Message);
            return 3;
        }

        if (schulung.VorlagenBauen)
        {
            return await Schulung.Vorlagenbau.BauenAsync(app.Services, schulung, app.Logger);
        }

        // Ersten Zugang auf einem neuen Server erzeugen (ohne Oberfläche): Link zum Passwort-Setzen für einen Benutzernamen
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "--zugangslink") is var stelle and >= 0)
        {
            await using var bereich = app.Services.CreateAsyncScope();
            var kennung = stelle + 1 < args.Length ? args[stelle + 1] : "";
            if (await bereich.ServiceProvider.GetRequiredService<IAnmeldeBruecke>().KontoNachKennungAsync(kennung) is not { Aktiv: true } fach)
            {
                Console.Error.WriteLine($"Kein aktives Konto mit dem Benutzernamen „{kennung}“.");
                return 2;
            }

            var link = await bereich.ServiceProvider.GetRequiredService<Zugaenge>().ZugangslinkAsync(fach.Id);
            Console.WriteLine(new Uri(new Uri(app.Configuration["OeffentlicheAdresse"] ?? "http://localhost:5300/"), link));
            return 0;
        }

        // hinter nginx: Verbindungsadresse merken (für den Zertifikatkopf), dann X-Forwarded-* nur aus vertrauten Netzen übernehmen
        var proxy = app.Services.GetRequiredService<Proxyvertrauen>();
        app.Use(async (http, weiter) =>
        {
            http.Items[Proxyvertrauen.Verbindungsadresse] = http.Connection.RemoteIpAddress;
            await weiter(http);
        });
        if (proxy.Netze.Count > 0)
        {
            app.UseForwardedHeaders(proxy.Optionen());
        }

        // Betrieb unter einem Pfad (z. B. https://liebler…/schulperfekt): Links, Umleitungen und Cookies beziehen sich auf die Pfad-Basis
        if (app.Configuration["PathBase"] is { Length: > 1 } pfad)
        {
            app.UsePathBase(pfad);
        }

        // Routing ausdrücklich NACH der Pfad-Basis: sonst ordnet das automatisch vorangestellte Routing den Pfad mit Pfad-Basis zu und
        // beantwortet POST-Formulare (z. B. die Anmeldeseite) mit 405
        app.UseRouting();

        if (schulung.Aktiv)
        {
            Schulung.SchulungApi.Wartung(app);
        }

        app.UseStatusCodePagesWithReExecute("/nicht-gefunden");
        app.UseStaticFiles();
        app.UseAnmeldung();
        app.UseAuthentication();
        CorePerfect.Oberflaeche.Sprache.SprachenErweiterungen.UseCorePerfectSprachen(app);   // Sprache je Anfrage (Konto, Cookie, Browser); Formate bleiben deutsch
        app.UseAuthorization();
        // nach der Anmeldung: Formular-Token gehören zur angemeldeten Person (sonst schlagen Formulare angemeldeter Personen fehl)
        app.UseAntiforgery();
        app.Use(async (http, weiter) =>
        {
            if (http.User.Identity?.IsAuthenticated == true)
            {
                var kanal = !http.Request.Path.StartsWithSegments("/api") ? Domain.Gemeinsam.Kanal.Verwaltung
                    : http.User.IsInRole("Eltern") ? Domain.Gemeinsam.Kanal.Elternportal : Domain.Gemeinsam.Kanal.LehrkraefteApp;
                Anspruch.Uebertragen(http.User, http.RequestServices.GetRequiredService<Application.Kern.Ausfuehrung>(), kanal);
                // Eltern und Kinder arbeiten in der App: Startseite nach der Anmeldung dorthin (wie vor dem Baustein Zugang)
                if (HttpMethods.IsGet(http.Request.Method) && http.Request.Path == "/" && (http.User.IsInRole("Eltern") || http.User.IsInRole("Schueler")))
                {
                    http.Response.Redirect($"{http.Request.PathBase}/app/");
                    return;
                }
            }

            await weiter(http);
        });
        app.MapGet("/gesund", () => Results.Text("gesund"));
        // Uhr des Servers für die App (im Schulungsbetrieb die Spielzeit, FK-14 R5)
        app.MapGet("/api/uhr", (TimeProvider uhr) => Results.Ok(new { Jetzt = uhr.GetUtcNow(), Tempo = uhr is Spielzeit s ? s.Tempo : 1.0 })).AllowAnonymous();
        app.MapAnmeldung();
        CorePerfect.Oberflaeche.Sprache.SprachenErweiterungen.MapCorePerfectSprachen(app);
        Sicherheit.AnmeldeEndpunkte.Abbilden(app);
        Api.Endpunkte.Abbilden(app);
        Api.Oeffentlich.Abbilden(app);
        Api.GeraeteApi.Abbilden(app, app.Configuration);
        Api.NotfallApi.Abbilden(app, app.Configuration);
        Api.DateienApi.Abbilden(app);
        Api.NetzApi.Abbilden(app);
        Api.WerkzeugApi.Abbilden(app, app.Configuration);
        Api.McpApi.Abbilden(app);
        Api.WohlbefindenApi.Abbilden(app);
        Api.PortfolioApi.Abbilden(app);
        Api.MensaApi.Abbilden(app);
        Api.OeffentlichkeitApi.Abbilden(app);
        if (schulung.Aktiv)
        {
            Schulung.SchulungApi.Abbilden(app);
        }

        if (app.Environment.IsDevelopment() && !schulung.Aktiv && app.Services.GetRequiredService<TimeProvider>() is Spielzeit uhr)
        {
            // nur Entwicklung mit verschobener Uhr: Vorführung „Eine turbulente Schulwoche“ (Bildschirmfotos für die Präsentation)
            app.MapPost("/entwicklung/uhr", (DateTimeOffset zeit) => { uhr.Stellen(zeit); return Results.Ok(zeit); }).AllowAnonymous().DisableAntiforgery();
            app.MapPost("/entwicklung/schulwoche/{tag}", async (string tag) => Results.Text(await Startdaten.Schulwoche.TagAsync(app.Services, tag)))
                .AllowAnonymous().DisableAntiforgery();
            // Vorführung Podium: Leinwand und Auswertung der zuletzt gestarteten Runde
            app.MapGet("/entwicklung/podium/leinwand", () => Startdaten.PodiumRunde.Letzte is { } g
                ? Results.LocalRedirect($"~/podium/#/host/{g.Pin}/{g.HostKey}") : Results.NotFound()).AllowAnonymous();
            app.MapGet("/entwicklung/werkzeug", () => Results.LocalRedirect($"~/werkzeuge/oeffnen.html?id={Startdaten.Schulwoche.LetzterWerkzeugeinsatz}")).AllowAnonymous();
            app.MapGet("/entwicklung/podium/auswertung", () => Startdaten.PodiumRunde.Letzte is { } g
                ? Results.LocalRedirect($"~/quiz/runde/{g.RundeId}") : Results.NotFound()).AllowAnonymous();
        }
        app.MapHub<Echtzeit.PlanHub>("/hubs/plan");
        Podium.PodiumApi.Abbilden(app);
        app.MapStaticAssets();
        app.MapRazorComponents<Components.App>().AddInteractiveServerRenderMode().AddAdditionalAssemblies(AnmeldeOberflaeche.Seiten);
        app.MapGet("/app/{*pfad:nonfile}", PortalIndex.AusliefernAsync).AllowAnonymous();
        await app.RunAsync();
        return 0;
    }
}
