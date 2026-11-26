using System.Text.Json;
using System.Text.Json.Serialization;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Web.Api;

/// <summary>
/// Schnittstelle der Android-Geräte-App (architektur.md „Geräteverwaltung Android“): Einrichtung mit Einrichtungscode, danach Abruf der
/// Richtlinie (langer Abruf) und Ist-Stand-Meldung mit Geräte-Token im Kopf „Authorization: Geraet &lt;token&gt;“, Bildschirmübertragung
/// (FA-1526). Ohne Cookie-Anmeldung. Dazu Endpunkte unter /api für Verwaltung, Bildschirmseite und Skripte (mit Anmeldung).
/// </summary>
public static class GeraeteApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static void Abbilden(WebApplication app, IConfiguration konfiguration)
    {
        var g = app.MapGroup("/geraet").AllowAnonymous().DisableAntiforgery();
        // Vertrauensanker für nginx (ssl_client_certificate): Zertifikate der Schul-CAs, öffentlich
        g.MapGet("/ca", async (GeraeteDienst dienst) => Results.Text(await dienst.CaBuendelAsync(), "application/x-pem-file"));
        g.MapPost("/einrichten", (Einrichtungsanfrage anfrage, GeraeteDienst dienst) => AusfuehrenAsync(() => dienst.EinrichtenAsync(anfrage)));
        g.MapGet("/richtlinie", (int? warten, HttpContext http, GeraeteDienst dienst) =>
            AusfuehrenAsync(async () => await dienst.RichtlinieAsync(await dienst.AnmeldenAsync(Token(http), await Zertifikat(http)), warten ?? 0, http.RequestAborted)));
        g.MapPost("/bericht", (Geraetebericht bericht, HttpContext http, GeraeteDienst dienst) =>
            AusfuehrenAsync(async () => await dienst.BerichtAsync(await dienst.AnmeldenAsync(Token(http), await Zertifikat(http)), bericht)));

        // Bildschirmübertragung (FA-1526): Gerät sendet bzw. holt JPEG-Bilder; 410, sobald die Übertragung beendet ist
        g.MapPost("/bildschirm/{id:guid}/bild", (Guid id, HttpContext http, GeraeteDienst geraete, BildschirmDienst bildschirm) =>
            BildAusfuehrenAsync(async () =>
            {
                await bildschirm.GeraetBildAsync(await geraete.AnmeldenAsync(Token(http), await Zertifikat(http)), id, await LesenAsync(http.Request));
                return Results.NoContent();
            }));
        g.MapGet("/bildschirm/{id:guid}/bild", (Guid id, HttpContext http, GeraeteDienst geraete, BildschirmDienst bildschirm) =>
            BildAusfuehrenAsync(async () => Bild(await bildschirm.GeraetHolenAsync(await geraete.AnmeldenAsync(Token(http), await Zertifikat(http)), id))));

        // Einrichtungscode für Skripte (Emulator-Test); Rechte prüft der Dienst (Geräte erfassen)
        app.MapPost("/api/geraete/einrichtungscode", (string bezeichnung, Domain.Geraete.Eigentumsmodell? modell, GeraeteDienst dienst) =>
            AusfuehrenAsync(() => dienst.EinrichtungscodeAsync(bezeichnung, modell ?? Domain.Geraete.Eigentumsmodell.Schulgeraet))).RequireAuthorization().DisableAntiforgery();

        app.MapGet("/api/geraete", (GeraeteDienst dienst) => AusfuehrenAsync(() => dienst.UebersichtAsync(default))).RequireAuthorization();

        // Massenaktionen (FA-1529 ff.): Bericht je Auftrag als CSV, Inventaretiketten einer Lieferung als PDF, Vorschau und Anlegen für Skripte
        app.MapGet("/api/geraete/massenauftrag/{id:guid}/bericht.csv", async (Guid id, GeraeteMassenDienst d) =>
            Results.File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(GeraeteMassenDienst.Csv(await d.BerichtAsync(id)))).ToArray(),
                "text/csv", $"massenauftrag-{id.ToString("N")[..8]}.csv")).RequireAuthorization();
        app.MapGet("/api/geraete/lieferung/{id:guid}/etiketten.pdf", async (Guid id, GeraeteMassenDienst d, Application.Kern.IPdfErzeuger pdf) =>
            Results.File(pdf.Etiketten((await d.EtikettenAsync(id)).Select(e => (e.Inventarnummer, e.Zeile2, e.Inventarnummer)).ToList()), "application/pdf"))
            .RequireAuthorization();
        app.MapPost("/api/geraete/massen/vorschau", (Domain.Geraete.Massenaktion aktion, Geraetefilter filter, GeraeteMassenDienst d) =>
            AusfuehrenAsync(() => d.VorschauAsync(aktion, filter))).RequireAuthorization().DisableAntiforgery();
        app.MapPost("/api/geraete/massen", (Domain.Geraete.Massenaktion aktion, int zahl, string? parameter, Geraetefilter filter, GeraeteMassenDienst d) =>
            AusfuehrenAsync(async () => new { id = await d.AnlegenAsync(aktion, filter, zahl, parameter) })).RequireAuthorization().DisableAntiforgery();
        app.MapPost("/api/geraete/{id:guid}/befehl", (Guid id, Domain.Geraete.Geraetebefehlsart art, string? parameter, string? grund, GeraeteDienst dienst) =>
            AusfuehrenAsync(() => dienst.BefehlAsync(id, art, parameter, grund))).RequireAuthorization().DisableAntiforgery();
        app.MapPost("/api/geraete/{id:guid}/zuordnen", (Guid id, Guid personId, GeraeteDienst dienst, Application.Kern.Ausfuehrung a) =>
            AusfuehrenAsync(() => dienst.ZuordnenAsync(id, personId, a.Heute))).RequireAuthorization().DisableAntiforgery();

        // Bildschirmübertragung für Lehrkräfte (Seite „Bildschirme“ und Skripte)
        var b = app.MapGroup("/api/bildschirm").RequireAuthorization().DisableAntiforgery();
        b.MapGet("/stunden", (BildschirmDienst d) => AusfuehrenAsync(() => d.StundenJetztAsync()));
        b.MapGet("/geraete", (Guid lerngruppeId, BildschirmDienst d) => AusfuehrenAsync(() => d.GeraeteAsync(lerngruppeId)));
        b.MapPost("/ansehen", (Guid lerngruppeId, [Microsoft.AspNetCore.Mvc.FromQuery] Guid[] geraetId, string? grund, BildschirmDienst d) =>
            AusfuehrenAsync(async () => new { id = await d.AnsehenAsync(lerngruppeId, geraetId, grund) }));
        b.MapPost("/zeigen", (Guid lerngruppeId, Guid? quelleGeraetId, string? grund, BildschirmDienst d) =>
            AusfuehrenAsync(async () => new { id = await d.ZeigenAsync(lerngruppeId, quelleGeraetId, grund) }));
        b.MapPost("/pruefungsmodus", (Guid lerngruppeId, [Microsoft.AspNetCore.Mvc.FromQuery] Guid[] geraetId, bool an, string? grund, BildschirmDienst d) =>
            AusfuehrenAsync(() => d.PruefungsmodusAsync(lerngruppeId, geraetId, an, grund)));
        b.MapPost("/{id:guid}/ende", (Guid id, BildschirmDienst d) => AusfuehrenAsync(async () => { await d.BeendenAsync(id); return new { beendet = true }; }));
        b.MapGet("/{id:guid}/stand", (Guid id, BildschirmDienst d) => AusfuehrenAsync(() => d.StandAsync(id)));
        b.MapPost("/{id:guid}/bild", (Guid id, HttpRequest anfrage, BildschirmDienst d) =>
            BildAusfuehrenAsync(async () => { await d.LehrkraftBildAsync(id, await LesenAsync(anfrage)); return Results.NoContent(); }));
        b.MapGet("/{id:guid}/bild/{geraetId:guid}", (Guid id, Guid geraetId, BildschirmDienst d) =>
            BildAusfuehrenAsync(async () => Bild(await d.LehrkraftHolenAsync(id, geraetId))));

        // Unterrichtsprofile (FA-1509, FA-1510) für Skripte (Emulator-Test); Rechte prüfen die Dienste
        var u = app.MapGroup("/api/unterricht").RequireAuthorization().DisableAntiforgery();
        u.MapPost("/lernapp", (string name, string adresse, string paket, Application.Lernen.LernappDienst l) => AusfuehrenAsync(async () =>
        {
            var id = await l.AufnehmenAsync(name, "Test", adresse, paket);
            await l.FreigebenAsync(id, auftragsverarbeitung: true, vornameErlaubt: false, abJahrgang: 1);
            return new { id };
        }));
        u.MapGet("/apps", (UnterrichtDienst d) => AusfuehrenAsync(() => d.AppsAsync()));
        u.MapPost("/profil", (string bezeichnung, [Microsoft.AspNetCore.Mvc.FromQuery] Guid[] lernappId, Guid? fokus, bool? sperren, UnterrichtDienst d) =>
            AusfuehrenAsync(async () => new { id = await d.ProfilAnlegenAsync(bezeichnung, lernappId, fokus, sperren ?? false) }));
        u.MapPost("/aktivieren", (Guid lerngruppeId, Guid profilId, string? grund, UnterrichtDienst d) => AusfuehrenAsync(() => d.AktivierenAsync(lerngruppeId, profilId, grund)));
        u.MapGet("/laufend", (UnterrichtDienst d) => AusfuehrenAsync(() => d.LaufendeAsync()));
        u.MapPost("/{id:guid}/ende", (Guid id, UnterrichtDienst d) => AusfuehrenAsync(async () => { await d.BeendenAsync(id); return new { beendet = true }; }));

        // APK der Geräte-App für die QR-Einrichtung (Pfad aus der Konfiguration „Geraete:ApkDatei“; ohne Datei 404)
        app.MapGet("/geraete/schulperfekt-geraete.apk", () =>
            konfiguration["Geraete:ApkDatei"] is { } pfad && File.Exists(pfad)
                ? Results.File(pfad, "application/vnd.android.package-archive", "schulperfekt-geraete.apk")
                : Results.NotFound()).AllowAnonymous();
    }

    private static Task<byte[]?> Zertifikat(HttpContext http) => http.RequestServices.GetRequiredService<Sicherheit.Proxyvertrauen>().GeraetezertifikatAsync(http);

    private static string? Token(HttpContext http) =>
        http.Request.Headers.Authorization.ToString() is { } kopf && kopf.StartsWith("Geraet ", StringComparison.Ordinal) ? kopf["Geraet ".Length..].Trim() : null;

    private static IResult Bild(byte[]? daten) => daten is null ? Results.NoContent() : Results.File(daten, "image/jpeg");

    private static async Task<byte[]> LesenAsync(HttpRequest anfrage)
    {
        using var ms = new MemoryStream();
        await anfrage.Body.CopyToAsync(ms, anfrage.HttpContext.RequestAborted);
        return ms.Length > Bildschirmpuffer.HoechstBytes ? [] : ms.ToArray();
    }

    private static int Status(FachlicherFehler f) => f.Grundcode switch
    {
        "GERAET_UNBEKANNT" => StatusCodes.Status401Unauthorized,
        "UEBERTRAGUNG_BEENDET" => StatusCodes.Status410Gone,
        "KEIN_RECHT" or "ZERTIFIKAT_FREMD" or "ZERTIFIKAT_FEHLT" => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    };

    private static async Task<IResult> AusfuehrenAsync<T>(Func<Task<T>> aktion)
    {
        try
        {
            return Results.Json(await aktion(), Json);
        }
        catch (FachlicherFehler f)
        {
            return Results.Json(new { grundcode = f.Grundcode, text = f.Message }, Json, statusCode: Status(f));
        }
    }

    private static async Task<IResult> BildAusfuehrenAsync(Func<Task<IResult>> aktion)
    {
        try
        {
            return await aktion();
        }
        catch (FachlicherFehler f)
        {
            return Results.Json(new { grundcode = f.Grundcode, text = f.Message }, Json, statusCode: Status(f));
        }
    }
}
