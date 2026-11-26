using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Application.Wohlbefinden;
using SchulPerfekt.Domain.Wohlbefinden;

namespace SchulPerfekt.Web.Api;

/// <summary>Wohlbefinden in der App (Modul 24): offene Stimmungsabfragen und Feedbackrunden der eigenen Klasse, anonyme Antwort, Kummerkasten mit Fallcode (Kinder und Eltern).</summary>
public static class WohlbefindenApi
{
    public sealed record Antwort(Guid Abfrage, Stimmung Stimmung);

    public sealed record Meldung(Kummerart Art, string Text);

    public sealed record Feedback(Guid Runde, Dictionary<Feedbackaspekt, int> Werte, string? Wunsch);

    public static void Abbilden(WebApplication app)
    {
        var api = app.MapGroup("/api/wohlbefinden").RequireAuthorization();
        api.MapGet("/offen", (WohlbefindenDienst d) => Ausfuehren(async () => Results.Ok(await d.OffenAsync())));
        api.MapPost("/antwort", (Antwort a, WohlbefindenDienst d) => Ausfuehren(async () =>
        {
            await d.AntwortenAsync(a.Abfrage, a.Stimmung);
            return Results.NoContent();
        }));
        api.MapGet("/feedback", (FeedbackDienst d) => Ausfuehren(async () => Results.Ok(await d.OffenAsync())));
        api.MapPost("/feedback", (Feedback f, FeedbackDienst d) => Ausfuehren(async () =>
        {
            await d.AntwortenAsync(f.Runde, f.Werte, f.Wunsch);
            return Results.NoContent();
        }));
        api.MapPost("/kummer", (Meldung m, WohlbefindenDienst d) => Ausfuehren(async () => Results.Ok(new { fallcode = await d.MeldenAsync(m.Art, m.Text) })));
        api.MapGet("/kummer/{code}", (string code, WohlbefindenDienst d) => Ausfuehren(async () =>
        {
            var (gefunden, antwort, am) = await d.AntwortAsync(code);
            return gefunden ? Results.Ok(new { antwort, am }) : Results.NotFound();
        }));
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
