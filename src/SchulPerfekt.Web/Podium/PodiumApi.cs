using QRCoder;
using SchulPerfekt.Web.Sicherheit;

namespace SchulPerfekt.Web.Podium;

/// <summary>
/// Endpunkte der Podium-Oberfläche (FA-1407, FA-1421 ff.) unter <c>/podium</c>: SignalR-Hub, QR-Code für den Beitritt, Musik (ohne eigene Uploads),
/// laufende Runden mit Konto für die angemeldete Person („Jetzt mitmachen“ in der Schüler-App).
/// </summary>
public static class PodiumApi
{
    public static void Abbilden(WebApplication app)
    {
        app.MapHub<GameHub>("/podium/hub").AllowAnonymous();
        var api = app.MapGroup("/podium/api");

        // QR-Code nur für Beitrittsadressen dieser Anwendung (kein offener QR-Dienst)
        api.MapGet("/qr", (string data, HttpContext http) =>
        {
            if (!data.Contains("/podium/#/", StringComparison.Ordinal) || data.Length > 300)
            {
                return Results.BadRequest();
            }

            using var gen = new QRCodeGenerator();
            using var qr = gen.CreateQrCode(data, QRCodeGenerator.ECCLevel.M);
            var svg = new SvgQRCode(qr).GetGraphic(10, "#1b1340", "#ffffff", drawQuietZones: true);
            http.Response.Headers.CacheControl = "public, max-age=3600";
            return Results.Text(svg, "image/svg+xml");
        }).AllowAnonymous();

        // Musikauswahl: mitgelieferte Stücke laut music/tracks.json, keine eigenen Uploads
        api.MapGet("/games/{pin}/music", (string pin, string key, GameManager games) =>
        {
            var g = games.Get(pin);
            return g is null || !string.Equals(g.HostKey, key, StringComparison.Ordinal)
                ? Results.NotFound()
                : Results.Ok(new { uploads = Array.Empty<object>(), selection = new Dictionary<string, string[]>() });
        }).AllowAnonymous();

        // Bilder in Fragen: Abruf ohne Anmeldung über den nicht erratbaren Schlüssel (Geräte in Spitznamen-Runden), Ablegen nur für Lehrkräfte
        api.MapGet("/media/{name}", async (string name, Application.Podium.QuizDienst quiz, HttpContext http) =>
        {
            if (await quiz.BildAsync(name) is not { } b)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            return Results.File(b.Daten, b.Typ);
        }).AllowAnonymous();

        // Fernbedienung (#/remote/<pin>): Leinwandschlüssel nur für die Lehrkraft, die die Runde gestartet hat (angemeldet) – nie per QR-Code
        api.MapGet("/games/{pin}/remote", (string pin, HttpContext http, GameManager games) =>
        {
            if (Anspruch.Wert(http.User, Anspruch.PersonId) is not { } person)
            {
                return Results.Unauthorized();
            }

            return games.Get(pin) is { } g && g.StarterPersonId == person
                ? Results.Ok(new
                {
                    hostKey = g.HostKey, title = g.QuizTitle,
                    solutions = g.Questions.Select(q => new
                    {
                        kind = q.Kind,
                        correct = q.IsOrder ? q.Options.Select(o => o.Text) : q.Options.Where(o => o.Correct).Select(o => o.Text),
                        value = q.CorrectValue, tolerance = q.Tolerance, unit = q.Unit,
                    }),
                })
                : Results.NotFound();
        }).AllowAnonymous(); // Anmeldung selbst geprüft: 401 statt Umleitung, die Oberfläche führt dann zur Anmeldeseite und zurück

        // laufende Runden mit Konto für die angemeldete Person
        api.MapGet("/offen", (HttpContext http, GameManager games) =>
        {
            if (Anspruch.Wert(http.User, Anspruch.PersonId) is not { } person)
            {
                return Results.Unauthorized();
            }

            return Results.Ok(games.OffeneFuer(person).Select(g => new { pin = g.Pin, titel = g.QuizTitle, lerngruppe = g.Lerngruppe, adresse = $"podium/#/konto/{g.Pin}" }));
        }).RequireAuthorization();

        // Export eines Quiz im Podium-Format (für Podium selbst oder zum Weitergeben)
        app.MapGet("/quiz/export/{id:guid}", async (Guid id, Application.Podium.QuizDienst quiz) =>
        {
            var (name, json) = await quiz.ExportierenAsync(id);
            return Results.File(System.Text.Encoding.UTF8.GetBytes(json), "application/json", name);
        }).RequireAuthorization();

        app.MapFallbackToFile("/podium/{*pfad:nonfile}", "podium/index.html");
    }
}
