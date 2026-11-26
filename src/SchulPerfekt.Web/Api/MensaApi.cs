using SchulPerfekt.Application.Campus;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Web.Api;

/// <summary>Mensa in der Eltern-App (Modul 25): Speiseplan je Kind mit Guthaben, bestellen und abbestellen bis zum Bestellschluss.</summary>
public static class MensaApi
{
    public sealed record Bestellung(Guid Essen, Guid Kind);

    public static void Abbilden(WebApplication app)
    {
        var api = app.MapGroup("/api/mensa").RequireAuthorization();
        api.MapGet("/", (MensaDienst d) => Ausfuehren(async () => Results.Ok((await d.ElternAsync()).Select(k => new
        {
            k.KindId, k.Vorname, k.Klasse, k.Guthaben,
            Essen = k.Essen.Select(e => new { e.EssenId, e.Tag, e.Gericht, e.Vegetarisch, Allergene = AllergeneText(e.Allergene), e.Preis, e.BestellungId, e.Abbestellt,
                e.Abbestellgrund, e.Ausgegeben, e.Aenderbar }),
        }))));
        api.MapPost("/bestellen", (Bestellung b, MensaDienst d) => Ausfuehren(async () => Results.Ok(new { id = await d.BestellenAsync(b.Essen, b.Kind) })));
        api.MapPost("/abbestellen/{id:guid}", (Guid id, MensaDienst d) => Ausfuehren(async () =>
        {
            await d.AbbestellenAsync(id);
            return Results.NoContent();
        }));
    }

    public static string AllergeneText(Domain.Campus.Allergene a) =>
        string.Join(", ", Enum.GetValues<Domain.Campus.Allergene>().Where(x => x != Domain.Campus.Allergene.Keine && a.HasFlag(x)).Select(x => x.Anzeigetext()));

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
