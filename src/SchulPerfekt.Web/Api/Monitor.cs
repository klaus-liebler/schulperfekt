using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Vertretung;

namespace SchulPerfekt.Web.Api;

/// <summary>Öffentliche Endpunkte ohne Anmeldung: Stand für Monitore (nur Nummer des Plans), iCal-Abo mit persönlichem Token, PDF über Prüfcode.</summary>
public static class Oeffentlich
{
    public static void Abbilden(WebApplication app)
    {
        // Monitore (FA-412 ff.): Stand zum Neuladen und Folienbilder, nur über das geheime Monitor-Token; Folien gehen nur als Bild hinaus
        app.MapGet("/m/{token}/stand", async (string token, Application.Monitore.MonitorDienst d) =>
            await d.AnzeigeAsync(token) is { } a ? Results.Text(a.Stand) : Results.NotFound()).AllowAnonymous();
        app.MapGet("/m/{token}/folie/{id:guid}", async (string token, Guid id, Application.Monitore.MonitorDienst d, HttpContext http) =>
        {
            if (await d.FolieAsync(token, id) is not { } f)
            {
                return Results.NotFound();
            }

            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
            http.Response.Headers.CacheControl = "private, max-age=3600";
            return Results.File(f.Daten, f.Typ);
        }).AllowAnonymous();

        // persönliches Abo: Stunden (14 Tage) und Schultermine, Veranstaltungen, Sitzungen (120 Tage, FA-901)
        app.MapGet("/kalender/{token}.ics", async (string token, StundenplanDienst plan, Application.Termine.SchulterminDienst termine, Application.Kern.Ausfuehrung a) =>
        {
            if (await plan.KalendertermineAsync(token) is not { } eintraege)
            {
                return Results.NotFound();
            }

            eintraege.AddRange(await termine.KalendertermineAsync(a.Person));
            return Results.Text(CorePerfect.Kalender.Kalenderausgabe.Erzeugen(new("-//SchulPerfekt//DE", "SchulPerfekt"), eintraege, a.Jetzt), "text/calendar; charset=utf-8");
        }).AllowAnonymous();

        app.MapGet("/pruefen/{code}/pdf", async (string code, Datenbank db) =>
            await db.Q<Domain.Dokumente.Dokument>().SingleOrDefaultAsync(x => x.Pruefcode == code) is { } dok
                ? Results.File(dok.Pdf, "application/pdf", $"{dok.Titel}.pdf")
                : Results.NotFound()).AllowAnonymous();
    }
}
