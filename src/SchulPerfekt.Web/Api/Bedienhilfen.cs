using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Querschnitt;

namespace SchulPerfekt.Web.Api;

/// <summary>Tour als Daten im Repository (FK-11 R9).</summary>
public sealed record Tour(string Id, string Titel, string[] Rollen, int Minuten, string Start, int Pfad, Tourschritt[] Schritte);

public sealed record Tourschritt(string Ziel, string Text, string Weiter);

/// <summary>Touren laden (aus <c>touren/*.json</c>, beim Bauen nach <c>Touren/</c> kopiert).</summary>
public static class Tourkatalog
{
    private static readonly JsonSerializerOptions Optionen = new() { PropertyNameCaseInsensitive = true };

    public static string Verzeichnis => Path.Combine(AppContext.BaseDirectory, "Touren");

    public static IReadOnlyList<Tour> Alle() => Directory.Exists(Verzeichnis)
        ? Directory.GetFiles(Verzeichnis, "*.json").Select(d => JsonSerializer.Deserialize<Tour>(File.ReadAllText(d), Optionen)!).OrderBy(t => t.Pfad).ToList()
        : [];
}

/// <summary>Tourkatalog für die Schulungsverwaltung (FA-3215).</summary>
public sealed class Tourverzeichnis : Application.Bedienhilfen.ITourverzeichnis
{
    public IReadOnlyList<Application.Bedienhilfen.Tourangabe> Alle() =>
        Tourkatalog.Alle().Select(t => new Application.Bedienhilfen.Tourangabe(t.Id, t.Titel, t.Rollen, t.Minuten, t.Start)).ToList();
}

public sealed record Lernstandmeldung(string TourId, string Status);

public sealed record Rueckmeldungsdaten(string Seite, string? TourId, int? Tourschritt, int? Daumen, string? Text);

/// <summary>Lernstand und Rückmeldung (FK-11): gehören der Person; Rückmeldung ohne Seiteninhalte (FA-3216).</summary>
public static class Bedienhilfen
{
    public static void Abbilden(RouteGroupBuilder api, WebApplication app)
    {
        app.MapGet("/touren/{id}.json", (string id) =>
        {
            var datei = Path.Combine(Tourkatalog.Verzeichnis, Path.GetFileName(id) + ".json");
            return File.Exists(datei) ? Results.File(datei, "application/json") : Results.NotFound();
        }).AllowAnonymous();

        api.MapPost("/lernstand", async (Lernstandmeldung m, Datenbank db, Ausfuehrung a) =>
        {
            if (!Enum.TryParse<Tourstatus>(m.Status, out var status) || a.PersonId is null)
            {
                return Results.BadRequest();
            }

            db.Add(new Lernstand { PersonId = a.PersonId.Value, TourId = m.TourId, Status = status, Zeitpunkt = a.Jetzt });
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        api.MapPost("/rueckmeldung", async (Rueckmeldungsdaten r, Datenbank db, Ausfuehrung a, HttpContext http) =>
        {
            db.Add(new Rueckmeldung { Seite = r.Seite, TourId = r.TourId, Tourschritt = r.Tourschritt, Daumen = r.Daumen, Text = r.Text,
                Rolle = http.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "", Zeitpunkt = a.Jetzt });
            await db.SaveChangesAsync();
            return Results.NoContent();
        });
    }

    public static async Task<Dictionary<string, Tourstatus>> LernstandAsync(Datenbank db, Guid person) =>
        (await db.Q<Lernstand>().Where(l => l.PersonId == person).ToListAsync()).GroupBy(l => l.TourId).ToDictionary(g => g.Key, g => g.OrderBy(l => l.Zeitpunkt).Last().Status);
}
