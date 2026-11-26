namespace SchulPerfekt.Web.Api;

/// <summary>REST-API für die PWA (Lehrkräfte, Eltern, Schüler/innen), Monitore und Geräte.</summary>
public static partial class Endpunkte
{
    public static void Abbilden(WebApplication app)
    {
        var api = app.MapGroup("/api").RequireAuthorization();
        PortalAbbilden(api);
        Bedienhilfen.Abbilden(api, app);
    }

    static partial void PortalAbbilden(RouteGroupBuilder api);
}
