using System.Security.Cryptography;
using System.Text;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Web.Schulung;

/// <summary>
/// Schnittstelle der Kursleitung (FK-14, Werkzeug <c>werkzeuge/instanzen.ps1</c>): Stand lesen ohne Anmeldung, steuern nur mit Leitstandschlüssel
/// (Kopf <c>X-Schulung-Schluessel</c>). Die Oberfläche der Instanz steuert direkt über <see cref="Schulungsbetrieb"/>.
/// </summary>
public static class SchulungApi
{
    public const string Kopf = "X-Schulung-Schluessel";

    /// <summary>Während eines Sprungs: Seiten bekommen „Zeitsprung läuft …“ und laden gleich neu (FK-14 A3 Schritt 1).</summary>
    public static void Wartung(WebApplication app)
    {
        var uhr = app.Services.GetRequiredService<Spielzeit>();
        app.Use(async (http, weiter) =>
        {
            if (uhr.Wartung && !http.Request.Path.StartsWithSegments("/schulung") && !Path.HasExtension(http.Request.Path.Value))
            {
                http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                http.Response.Headers.RetryAfter = "2";
                http.Response.ContentType = "text/html; charset=utf-8";
                await http.Response.WriteAsync("""
                    <!doctype html><html lang="de"><meta charset="utf-8"><meta http-equiv="refresh" content="2"><title>Zeitsprung läuft …</title>
                    <body style="font-family:system-ui;display:grid;place-items:center;height:90vh;color:#1f5f45"><div><h1>Zeitsprung läuft …</h1>
                    <p>Die Instanz kopiert den Stand der Sprungmarke. Die Seite lädt in zwei Sekunden neu.</p></div></body></html>
                    """);
                return;
            }

            await weiter(http);
        });
    }

    public static void Abbilden(WebApplication app)
    {
        var g = app.MapGroup("/schulung").AllowAnonymous().DisableAntiforgery();
        g.MapGet("/stand", (Schulungsbetrieb b) => Results.Ok(b.Stand));
        g.MapGet("/marken", () => Results.Ok(Drehbuch.Marken));
        g.MapGet("/drehbuch", () => Results.Ok(Drehbuch.Szenen));

        g.MapPost("/springen/{marke}", async (string marke, Schulungsbetrieb b, HttpContext http) =>
            await GesichertAsync(http, b, async () => await b.SpringenAsync(marke, http.RequestAborted)));
        g.MapPost("/tempo", (double wert, Schulungsbetrieb b, HttpContext http) => Gesichert(http, b, () => b.Uhr.TempoSetzen(wert)));
        g.MapPost("/anhalten", (Schulungsbetrieb b, HttpContext http) => Gesichert(http, b, b.Uhr.Anhalten));
        g.MapPost("/weiter", (Schulungsbetrieb b, HttpContext http) => Gesichert(http, b, b.Uhr.Weiter));
        g.MapPost("/stellen", (DateTimeOffset zeit, Schulungsbetrieb b, HttpContext http) => Gesichert(http, b, () => b.Uhr.Vorstellen(zeit)));
        g.MapPost("/drehbuch", (bool an, Schulungsbetrieb b, HttpContext http) => Gesichert(http, b, () => b.DrehbuchSetzen(an)));
        g.MapPost("/teilnehmer", (bool erlaubt, Schulungsbetrieb b, HttpContext http) => Gesichert(http, b, () => b.TeilnehmerSteuernSetzen(erlaubt)));
    }

    /// <summary>Kursleitung erkannt am Leitstandschlüssel (zeitkonstanter Vergleich); ohne konfigurierten Schlüssel nie.</summary>
    public static bool IstKursleitung(HttpContext http, Schulungsoptionen optionen) =>
        !string.IsNullOrEmpty(optionen.Schluessel) && http.Request.Headers.TryGetValue(Kopf, out var wert)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(wert.ToString()), Encoding.UTF8.GetBytes(optionen.Schluessel));

    private static IResult Gesichert(HttpContext http, Schulungsbetrieb b, Action aktion) =>
        GesichertAsync(http, b, () => { aktion(); return Task.CompletedTask; }).GetAwaiter().GetResult();

    private static async Task<IResult> GesichertAsync(HttpContext http, Schulungsbetrieb b, Func<Task> aktion)
    {
        if (!IstKursleitung(http, b.Optionen))
        {
            return Results.Problem("Nur die Kursleitung (Leitstandschlüssel) steuert über diese Schnittstelle.", statusCode: StatusCodes.Status403Forbidden);
        }

        try
        {
            await aktion();
            return Results.Ok(b.Stand);
        }
        catch (FachlicherFehler e)
        {
            return Results.Problem(e.Message, statusCode: StatusCodes.Status409Conflict, title: e.Grundcode);
        }
    }
}
