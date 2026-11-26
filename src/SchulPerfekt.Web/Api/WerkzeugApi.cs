using System.IO.Compression;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Lernen;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Web.Api;

/// <summary>
/// Werkzeug-Rahmen (FA-1427 ff.): JSON-Endpunkte für die gehosteten Werkzeuge (GeoGebra, H5P, Excalidraw unter <c>/werkzeuge/</c>) und die
/// LTI-1.3-Plattform (<c>/lti/jwks/{schule}</c>, <c>/lti/auth</c>, Start <c>/werkzeug/{id}/lti</c>). Alles im Namen der angemeldeten Person.
/// </summary>
public static class WerkzeugApi
{
    public static void Abbilden(WebApplication app, IConfiguration konfiguration)
    {
        // GeoGebra-Bundle der Schule (Lizenz: nicht kommerziell frei, „Made with GeoGebra®“ ⚑) – nicht im Repository, Ordner per Konfiguration
        var geogebra = konfiguration["Werkzeuge:GeoGebraOrdner"];
        var geogebraDa = !string.IsNullOrWhiteSpace(geogebra) && File.Exists(Path.Combine(geogebra, "deployggb.js"));
        if (geogebraDa)
        {
            app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(Path.GetFullPath(geogebra!)), RequestPath = "/geogebra" });
        }

        var api = app.MapGroup("/api/werkzeug").RequireAuthorization();
        api.MapGet("/konfiguration", () => Results.Ok(new { geogebra = geogebraDa ? "/geogebra/" : null }));
        api.MapGet("", (WerkzeugDienst d) => Ausfuehren(async () => Results.Ok(await d.EinsaetzeAsync())));
        api.MapGet("/{id:guid}", (Guid id, WerkzeugDienst d) => Ausfuehren(async () => Results.Ok(await d.OeffnenAsync(id))));
        api.MapGet("/{id:guid}/vorlage", (Guid id, WerkzeugDienst d) => Ausfuehren(async () =>
            await d.VorlageAsync(id) is { } b ? Results.File(b, "application/octet-stream") : Results.NoContent()));
        api.MapGet("/{id:guid}/stand", (Guid id, WerkzeugDienst d) => Ausfuehren(async () =>
            await d.StandAsync(id) is { } b ? Results.File(b, "application/octet-stream") : Results.NoContent()));
        api.MapPost("/{id:guid}/stand", (Guid id, HttpRequest anfrage, WerkzeugDienst d, decimal? punkte, decimal? hoechstpunkte) => Ausfuehren(async () =>
        {
            using var ms = new MemoryStream();
            await anfrage.Body.CopyToAsync(ms);
            await d.SpeichernAsync(id, ms.ToArray(), anfrage.ContentType ?? "application/octet-stream", punkte, hoechstpunkte);
            return Results.NoContent();
        })).DisableAntiforgery();
        api.MapGet("/{id:guid}/abgabe/{version:guid}", (Guid id, Guid version, WerkzeugDienst d) => Ausfuehren(async () =>
            Results.File(await d.AbgabeAsync(id, version), "application/octet-stream", "abgabe-" + version.ToString("N")[..8])));

        // H5P: Dateien aus dem hochgeladenen Paket (.h5p ist ein ZIP mit h5p.json, content/ und Bibliotheken)
        api.MapGet("/{id:guid}/h5p/{**pfad}", (Guid id, string pfad, WerkzeugDienst d) => Ausfuehren(async () =>
        {
            if (await d.VorlageAsync(id) is not { } paket)
            {
                return Results.NotFound();
            }

            using var zip = new ZipArchive(new MemoryStream(paket), ZipArchiveMode.Read);
            var eintrag = zip.GetEntry(pfad.Replace('\\', '/'));
            if (eintrag is null || pfad.Contains("..", StringComparison.Ordinal))
            {
                return Results.NotFound();
            }

            using var ms = new MemoryStream();
            await using (var s = eintrag.Open())
            {
                await s.CopyToAsync(ms);
            }

            var typ = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider().TryGetContentType(pfad, out var t) ? t : "application/octet-stream";
            return Results.File(ms.ToArray(), typ);
        }));

        // LTI 1.3: öffentlicher Schlüssel je Schule
        app.MapGet("/lti/jwks/{schule:guid}", async (Guid schule, IServiceProvider sp) =>
        {
            sp.GetRequiredService<Ausfuehrung>().AlsAutomatik(schule, "LTI-Schlüssel");
            return Results.Ok(await sp.GetRequiredService<WerkzeugDienst>().JwksAsync());
        }).AllowAnonymous();

        // Schritt 1: Start aus SchulPerfekt → Anmeldestart des Werkzeugs (GET mit Parametern)
        app.MapGet("/werkzeug/{id:guid}/lti", (Guid id, WerkzeugDienst d) => Ausfuehren(async () =>
        {
            var s = await d.LtiStartenAsync(id);
            var abfrage = string.Join('&', s.Felder.Select(f => $"{Uri.EscapeDataString(f.Key)}={Uri.EscapeDataString(f.Value)}"));
            return Results.Redirect(s.LoginAdresse + (s.LoginAdresse.Contains('?') ? '&' : '?') + abfrage);
        })).RequireAuthorization();

        // Schritt 2: Authentifizierungsanfrage des Werkzeugs (GET oder POST) → id_token per form_post
        app.MapMethods("/lti/auth", ["GET", "POST"], (HttpRequest anfrage, WerkzeugDienst d) => Ausfuehren(async () =>
        {
            var felder = anfrage.HasFormContentType
                ? (await anfrage.ReadFormAsync()).ToDictionary(f => f.Key, f => f.Value.ToString())
                : anfrage.Query.ToDictionary(f => f.Key, f => f.Value.ToString());
            var a = await d.LtiAntwortenAsync(felder);
            var html = new StringBuilder("<!doctype html><html lang=\"de\"><head><meta charset=\"utf-8\"><title>Weiter zum Werkzeug</title></head><body>");
            html.Append($"<form id=\"f\" method=\"post\" action=\"{WebUtility.HtmlEncode(a.Ziel)}\">");
            html.Append($"<input type=\"hidden\" name=\"id_token\" value=\"{WebUtility.HtmlEncode(a.IdToken)}\">");
            if (a.State is { } st)
            {
                html.Append($"<input type=\"hidden\" name=\"state\" value=\"{WebUtility.HtmlEncode(st)}\">");
            }

            html.Append("<noscript><button>Weiter zum Werkzeug</button></noscript></form><script>document.getElementById('f').submit()</script></body></html>");
            return Results.Content(html.ToString(), "text/html; charset=utf-8");
        })).RequireAuthorization().DisableAntiforgery();
    }

    /// <summary>Fachliche Fehler als 400 mit Erklärung (gesperrte Aktionen erklären), statt Ausnahme.</summary>
    private static async Task<IResult> Ausfuehren(Func<Task<IResult>> aktion)
    {
        try
        {
            return await aktion();
        }
        catch (FachlicherFehler f)
        {
            return Results.Json(new { fehler = f.AlsFreigabe.Erklaerung, code = f.Grundcode }, statusCode: f.Grundcode == "KEIN_RECHT" ? 403 : 400);
        }
    }
}
