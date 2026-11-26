using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Netz;

namespace SchulPerfekt.Web.Api;

/// <summary>
/// Abfragen für Netz und Mailserver (FA-1514, FA-1403): mit gemeinsamem Schlüssel im Kopf „X-Netzschluessel“ („Netz:Schluessel“), ohne
/// Anmeldung. Ohne Schlüssel in der Umgebung sind sie aus (404); ein falscher Schlüssel ergibt 401.
/// </summary>
public static class NetzApi
{
    public static void Abbilden(WebApplication app)
    {
        app.MapGet("/api/netz/zulassungen", (string schulnummer, HttpContext http, NetzDienst d, Datenbank db) =>
            AbfrageAsync(schulnummer, http, d, db, schule => d.ZulassungenAsync(schule))).AllowAnonymous();
        app.MapGet("/api/mail/konten", (string schulnummer, HttpContext http, NetzDienst d, Datenbank db) =>
            AbfrageAsync(schulnummer, http, d, db, schule => d.MailkontenAsync(schule))).AllowAnonymous();
    }

    private static async Task<IResult> AbfrageAsync<T>(string schulnummer, HttpContext http, NetzDienst d, Datenbank db, Func<Guid, Task<T>> abfrage)
    {
        if (!d.Angebunden)
        {
            return Results.NotFound();
        }

        if (!d.Schluesselgueltig(http.Request.Headers["X-Netzschluessel"].ToString()))
        {
            return Results.Unauthorized();
        }

        var schule = await db.Q<Domain.Mandanten.Schule>().Where(s => s.Schulnummer == schulnummer).Select(s => (Guid?)s.Id).FirstOrDefaultAsync();
        return schule is { } s ? Results.Ok(await abfrage(s)) : Results.NotFound();
    }
}
