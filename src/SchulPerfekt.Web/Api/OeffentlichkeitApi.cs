using SchulPerfekt.Application.Kommunikation;

namespace SchulPerfekt.Web.Api;

/// <summary>Öffentliche Feeds (Modul 30, FA-3001) über die geheime Feedadresse: Neuigkeiten als RSS und JSON, öffentliche Termine als iCal.</summary>
public static class OeffentlichkeitApi
{
    public static void Abbilden(WebApplication app)
    {
        app.MapGet("/feed/{token}/neuigkeiten.rss", async (string token, OeffentlichkeitDienst d, HttpContext http) =>
            await d.SchuleZumTokenAsync(token) is { } schule
                ? Results.Text(await d.RssAsync(schule, $"{http.Request.Scheme}://{http.Request.Host}/feed/{token}/neuigkeiten.rss"), "application/rss+xml; charset=utf-8")
                : Results.NotFound()).AllowAnonymous();
        app.MapGet("/feed/{token}/neuigkeiten.json", async (string token, OeffentlichkeitDienst d) =>
            await d.SchuleZumTokenAsync(token) is not null ? Results.Ok(await d.NeuigkeitenOeffentlichAsync()) : Results.NotFound()).AllowAnonymous();
        app.MapGet("/feed/{token}/termine.ics", async (string token, OeffentlichkeitDienst d) =>
            await d.SchuleZumTokenAsync(token) is { } schule ? Results.Text(await d.TermineIcalAsync(schule), "text/calendar; charset=utf-8") : Results.NotFound()).AllowAnonymous();
    }
}
