using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Lernen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Lernen;

namespace SchulPerfekt.Web.Api;

/// <summary>ePortfolio in der Schüler-App (Modul 26): eigene Einträge lesen, Arbeiten und Reflexionen anlegen, freigeben, entfernen, exportieren.</summary>
public static class PortfolioApi
{
    public sealed record Neu(Portfolioart Art, string Titel, string? Inhalt);

    public static void Abbilden(WebApplication app)
    {
        var api = app.MapGroup("/api/portfolio").RequireAuthorization();
        api.MapGet("/", (PortfolioDienst d, Ausfuehrung a) => Ausfuehren(async () => Results.Ok(await d.PortfolioAsync(a.Person))));
        api.MapPost("/", (Neu n, PortfolioDienst d, Ausfuehrung a) => Ausfuehren(async () => Results.Ok(new { id = await d.EintragAsync(a.Person, n.Art, n.Titel, n.Inhalt) })));
        api.MapPost("/{id:guid}/freigabe", (Guid id, bool frei, PortfolioDienst d) => Ausfuehren(async () => { await d.FreigebenAsync(id, frei); return Results.NoContent(); }));
        api.MapDelete("/{id:guid}", (Guid id, PortfolioDienst d) => Ausfuehren(async () => { await d.EntfernenAsync(id); return Results.NoContent(); }));
        api.MapGet("/export", (bool? bewerbung, PortfolioDienst d, Ausfuehrung a) => Ausfuehren(async () =>
            Results.File(System.Text.Encoding.UTF8.GetBytes(await d.ExportAsync(a.Person, bewerbung == true)), "application/json",
                bewerbung == true ? "portfolio-bewerbung.json" : "portfolio.json")));
    }

    private static async Task<IResult> Ausfuehren(Func<Task<IResult>> aktion)
    {
        try
        {
            return await aktion();
        }
        catch (FachlicherFehler f)
        {
            return Results.Json(new { fehler = f.Message, code = f.Grundcode }, statusCode: f.Grundcode == "KEIN_RECHT" ? 403 : 400);
        }
    }
}
