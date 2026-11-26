using SchulPerfekt.Application.Dateien;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Web.Api;

/// <summary>
/// Herunterladen aus der Dateiablage (FA-1401): mit Anmeldung je Datei und Version, ohne Anmeldung über einen Freigabelink (/teilen/{schluessel}).
/// Links, die abgelaufen, widerrufen oder unbekannt sind, ergeben 404 – ohne zu verraten, welcher Fall vorliegt. Hochgeladene Inhalte gehen immer
/// als Anhang mit „nosniff“ und abgeschotteter Inhaltsrichtlinie hinaus, damit eine hochgeladene HTML-Datei nie im Namen der Schule ausgeführt wird.
/// </summary>
public static class DateienApi
{
    public static void Abbilden(WebApplication app)
    {
        app.MapGet("/dateien/{id:guid}/inhalt", async (Guid id, int? version, DateiDienst d, HttpContext http) =>
        {
            try
            {
                return Ausliefern(http, await d.HerunterladenAsync(id, version));
            }
            catch (FachlicherFehler f)
            {
                return Results.Problem(f.Message, statusCode: f.Grundcode == "KEIN_RECHT" ? 403 : 404);
            }
        }).RequireAuthorization();

        app.MapGet("/teilen/{schluessel}", async (string schluessel, DateiDienst d, HttpContext http) =>
            await d.LinkOeffnenAsync(schluessel) is { } a ? Ausliefern(http, a) : Results.NotFound()).AllowAnonymous();
    }

    private static IResult Ausliefern(HttpContext http, Dateiabruf a)
    {
        http.Response.Headers.XContentTypeOptions = "nosniff";
        http.Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
        // mit Dateinamen = „Content-Disposition: attachment“
        return Results.File(a.Daten, a.Inhaltstyp, a.Name);
    }
}
