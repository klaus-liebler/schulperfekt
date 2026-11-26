using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Notfall;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Notfall;

namespace SchulPerfekt.Web.Api;

/// <summary>Meldung einer Alarmanlage bzw. Alarm-App (FA-1206): Schulnummer, Art der Lage, Quelle, optional Übung.</summary>
public sealed record Alarmmeldung(string Schulnummer, string Art, string? Quelle, bool Uebung = false);

/// <summary>
/// Eingangsschnittstelle für zertifizierte Alarmsysteme (FA-1206, UC-1205): öffnet das Lagebild automatisch. Geschützt durch einen gemeinsamen
/// Schlüssel im Kopf „X-Alarmschluessel“ („Notfall:Alarmschluessel“ in der Umgebung); ohne Einstellung ist die Schnittstelle aus (404).
/// SchulPerfekt ersetzt keine Alarmanlage und alarmiert nicht akustisch.
/// </summary>
public static class NotfallApi
{
    public static void Abbilden(WebApplication app, IConfiguration konfiguration)
    {
        app.MapPost("/api/notfall/alarm", async (Alarmmeldung m, HttpContext http, IServiceScopeFactory bereiche) =>
        {
            if (konfiguration["Notfall:Alarmschluessel"] is not { Length: >= 16 } schluessel)
            {
                return Results.NotFound();
            }

            var vorgelegt = http.Request.Headers["X-Alarmschluessel"].ToString();
            if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(vorgelegt)), SHA256.HashData(Encoding.UTF8.GetBytes(schluessel))))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            if (!Enum.TryParse<Lageart>(m.Art, true, out var art))
            {
                return Results.BadRequest(new { grund = $"Art „{m.Art}“ unbekannt; erlaubt: {string.Join(", ", Enum.GetNames<Lageart>())}" });
            }

            await using var scope = bereiche.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            var schule = await db.Q<Domain.Mandanten.Schule>().Where(s => s.Schulnummer == m.Schulnummer).Select(s => (Guid?)s.Id).FirstOrDefaultAsync();
            if (schule is null)
            {
                return Results.NotFound(new { grund = "Schulnummer unbekannt" });
            }

            scope.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(schule, "Alarmschnittstelle");
            var lage = await scope.ServiceProvider.GetRequiredService<NotfallDienst>().AusloesenAsync(art, m.Uebung, $"Alarmanlage: {m.Quelle ?? "ohne Angabe"}");
            return Results.Ok(new { lage = lage.Id, lagebild = "/notfall" });
        }).AllowAnonymous().DisableAntiforgery();
    }
}
