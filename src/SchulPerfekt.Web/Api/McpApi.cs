using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Statistik;
using SchulPerfekt.Fachregeln;
using SchulPerfekt.Web.Sicherheit;

namespace SchulPerfekt.Web.Api;

/// <summary>
/// MCP-Server für SmartStatistics (FA-2207 ff., FK-13 A4): OAuth 2.1 mit PKCE für vorab freigegebene Clients (Metadaten unter
/// <c>/.well-known/…</c>, Zustimmung unter <c>/oauth/authorize</c>, Token unter <c>/oauth/token</c>) und JSON-RPC unter <c>/mcp</c>
/// (Streamable HTTP, Antworten als JSON). Werkzeuge: Katalog, Ereigniskatalog, Prüfen, Probelauf (Übungsschule, mit Werten),
/// Ausführen (Ergebnis für die Person, an den Agenten nur Metadaten), Live-Trigger vorschlagen. Jeder Aufruf im Namen der Person.
/// </summary>
public static class McpApi
{
    public const string Protokollversion = "2025-06-18";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void Abbilden(WebApplication app)
    {
        string Basis(HttpRequest r) => $"{r.Scheme}://{r.Host}{r.PathBase}";

        app.MapGet("/.well-known/oauth-protected-resource", (HttpRequest r) => Results.Ok(new
        {
            resource = Basis(r) + "/mcp", authorization_servers = new[] { Basis(r) }, bearer_methods_supported = new[] { "header" },
        })).AllowAnonymous();
        app.MapGet("/.well-known/oauth-authorization-server", (HttpRequest r) => Results.Ok(new
        {
            issuer = Basis(r), authorization_endpoint = Basis(r) + "/oauth/authorize", token_endpoint = Basis(r) + "/oauth/token",
            response_types_supported = new[] { "code" }, grant_types_supported = new[] { "authorization_code" }, code_challenge_methods_supported = new[] { "S256" },
            token_endpoint_auth_methods_supported = new[] { "none" },
        })).AllowAnonymous();

        // Zustimmung: angemeldete Person sieht, welcher Client was darf, und bestätigt
        app.MapGet("/oauth/authorize", async (HttpRequest r, AgentenDienst d) =>
        {
            var q = r.Query;
            var client = await d.ClientAsync(q["client_id"].ToString());
            if (client is null || !await d.AdresseErlaubtAsync(client, q["redirect_uri"].ToString()) || q["response_type"] != "code")
            {
                return Results.Content(Seite("KI-Agent nicht zugelassen", "<p>Dieser Client ist nicht freigegeben, gesperrt oder die Rücksprungadresse ist nicht eingetragen. Die Systemverwaltung gibt Clients frei.</p>"),
                    "text/html; charset=utf-8", statusCode: 400);
            }

            var felder = string.Concat(new[] { "client_id", "redirect_uri", "code_challenge", "code_challenge_method", "state" }
                .Select(f => $"<input type=\"hidden\" name=\"{f}\" value=\"{WebUtility.HtmlEncode(q[f].ToString())}\">"));
            return Results.Content(Seite($"„{WebUtility.HtmlEncode(client.Name)}“ verbinden?",
                $"""
                <p>Der KI-Agent <b>{WebUtility.HtmlEncode(client.Name)}</b> möchte in Ihrem Namen SmartStatistics nutzen: den Katalog lesen, Statistiken beschreiben,
                prüfen und ausführen sowie Live-Trigger vorschlagen. Er erhält <b>keine Daten der Schule</b> – nur Prüfergebnisse und Metadaten.
                Ergebnisse sehen nur Sie in SchulPerfekt. Die Verbindung gilt 8 Stunden und lässt sich unter „Konto“ jederzeit trennen.</p>
                <form method="post">{felder}<button type="submit">Verbinden</button> <a href="../">Abbrechen</a></form>
                """), "text/html; charset=utf-8");
        }).RequireAuthorization();

        app.MapPost("/oauth/authorize", async (HttpRequest r, AgentenDienst d) =>
        {
            var f = await r.ReadFormAsync();
            try
            {
                var code = await d.AutorisierenAsync(f["client_id"].ToString(), f["redirect_uri"].ToString(), f["code_challenge"].ToString(), f["code_challenge_method"].ToString());
                var ziel = f["redirect_uri"].ToString();
                var state = f["state"].ToString();
                return Results.Redirect($"{ziel}{(ziel.Contains('?') ? '&' : '?')}code={Uri.EscapeDataString(code)}{(state.Length > 0 ? "&state=" + Uri.EscapeDataString(state) : "")}");
            }
            catch (FachlicherFehler e)
            {
                return Results.Content(Seite("Nicht möglich", $"<p>{WebUtility.HtmlEncode(e.AlsFreigabe.Erklaerung)}</p>"), "text/html; charset=utf-8", statusCode: 400);
            }
        }).RequireAuthorization().DisableAntiforgery();

        app.MapPost("/oauth/token", async (HttpRequest r, IServiceProvider sp) =>
        {
            var f = await r.ReadFormAsync();
            if (f["grant_type"] != "authorization_code")
            {
                return Results.Json(new { error = "unsupported_grant_type" }, statusCode: 400);
            }

            try
            {
                sp.GetRequiredService<Ausfuehrung>().Kanal = Kanal.Agent;
                var (token, sekunden) = await sp.GetRequiredService<AgentenDienst>().TokenAsync(f["code"].ToString(), f["code_verifier"].ToString(), f["client_id"].ToString(),
                    f["redirect_uri"].ToString());
                return Results.Json(new { access_token = token, token_type = "Bearer", expires_in = sekunden });
            }
            catch (FachlicherFehler)
            {
                return Results.Json(new { error = "invalid_grant" }, statusCode: 400);
            }
        }).AllowAnonymous().DisableAntiforgery();

        app.MapPost("/mcp", async (HttpContext http, IServiceProvider sp) =>
        {
            var token = http.Request.Headers.Authorization.ToString() is var h && h.StartsWith("Bearer ", StringComparison.Ordinal) ? h[7..] : null;
            var kontext = token is null ? null : await sp.GetRequiredService<AgentenDienst>().SitzungAsync(token);
            if (kontext is null)
            {
                http.Response.Headers.WWWAuthenticate = $"Bearer resource_metadata=\"{Basis(http.Request)}/.well-known/oauth-protected-resource\"";
                return Results.Json(new { error = "invalid_token", error_description = "Anmeldung über OAuth nötig (nur freigegebene Clients)." }, statusCode: 401);
            }

            var a = sp.GetRequiredService<Ausfuehrung>();
            (a.KontoId, a.PersonId, a.SchuleId, a.Kanal) = (kontext.KontoId, kontext.PersonId, kontext.SchuleId, Kanal.Agent);
            JsonNode? anfrage;
            try
            {
                anfrage = await JsonNode.ParseAsync(http.Request.Body);
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException)
            {
                return Results.Json(new { jsonrpc = "2.0", id = (object?)null, error = new { code = -32700, message = "Kein gültiges JSON (UTF-8)." } });
            }

            if (anfrage is null)
            {
                return Results.Json(new { jsonrpc = "2.0", id = (object?)null, error = new { code = -32600, message = "Leere Anfrage." } });
            }

            var id = anfrage["id"];
            var methode = anfrage["method"]?.GetValue<string>() ?? "";
            if (id is null)
            {
                return Results.Accepted(); // Benachrichtigung (z. B. notifications/initialized)
            }

            object? ergebnis;
            try
            {
                ergebnis = methode switch
                {
                    "initialize" => new
                    {
                        protocolVersion = Protokollversion, capabilities = new { tools = new { } },
                        serverInfo = new { name = "SchulPerfekt SmartStatistics", version = typeof(McpApi).Assembly.GetName().Version?.ToString() },
                        instructions = "Daten der Schule gehen nie durch das KI-Modell. Beschreiben Sie Statistiken nur mit dem Katalog; Werte sehen Sie nur im Probelauf (erfundene Daten).",
                    },
                    "ping" => new { },
                    "tools/list" => new { tools = Werkzeuge() },
                    "tools/call" => await AufrufenAsync(sp, kontext, anfrage["params"]!),
                    _ => throw new McpFehler(-32601, $"Methode „{methode}“ unbekannt."),
                };
            }
            catch (McpFehler e)
            {
                return Results.Json(new { jsonrpc = "2.0", id, error = new { code = e.Code, message = e.Message } });
            }
            catch (Exception e) when (e is InvalidOperationException or FormatException or NullReferenceException or KeyNotFoundException or ArgumentException)
            {
                return Results.Json(new { jsonrpc = "2.0", id, error = new { code = -32602, message = "Ungültige Parameter." } });
            }

            return Results.Json(new { jsonrpc = "2.0", id, result = ergebnis });
        }).AllowAnonymous().DisableAntiforgery();
    }

    private sealed class McpFehler(int code, string text) : Exception(text)
    {
        public int Code { get; } = code;
    }

    private static object Beschreibungsschema => new
    {
        type = "object",
        properties = new
        {
            kennzahl = new { type = "string", description = "Schlüssel aus dem Katalog" },
            dimensionen = new { type = "array", items = new { type = "string" }, description = "bis zu 3 Dimensionsschlüssel" },
            filter = new { type = "object", additionalProperties = new { type = "array", items = new { type = "string" } }, description = "Dimension → erlaubte Werte" },
            von = new { type = "string", format = "date" }, bis = new { type = "string", format = "date" },
            darstellung = new { type = "string", @enum = Statistikpruefer.Darstellungen.ToArray() },
        },
        required = new[] { "kennzahl", "von", "bis" },
    };

    private static object[] Werkzeuge() =>
    [
        new { name = "katalog", description = "Semantischer Katalog: Kennzahlen (die Sie auswerten dürfen) und Dimensionen. Keine Tabellen, keine Werte.", inputSchema = new { type = "object", properties = new { } } },
        new { name = "ereigniskatalog", description = "Domänenereignisse für Live-Trigger (ohne Inhalte).", inputSchema = new { type = "object", properties = new { } } },
        new { name = "pruefen", description = "Statistik-Beschreibung prüfen (Katalog, Rechte); liefert Fehler mit Erklärung.", inputSchema = new { type = "object", properties = new { beschreibung = Beschreibungsschema }, required = new[] { "beschreibung" } } },
        new { name = "probelauf", description = "Beschreibung gegen die Übungsschule mit erfundenen Daten rechnen – hier sehen Sie Werte, um die Beschreibung zu prüfen.", inputSchema = new { type = "object", properties = new { beschreibung = Beschreibungsschema }, required = new[] { "beschreibung" } } },
        new { name = "ausfuehren", description = "Statistik für die echte Schule rechnen und für die Person speichern. Sie erhalten nur Metadaten (gültig, Zeilen, unterdrückte Zellen) und den Ort in SchulPerfekt.", inputSchema = new { type = "object", properties = new { titel = new { type = "string" }, beschreibung = Beschreibungsschema }, required = new[] { "titel", "beschreibung" } } },
        new { name = "live_trigger_vorschlagen", description = "Live-Trigger für eine gespeicherte Statistik vorschlagen (läuft erst nach Freigabe durch die Schulleitung).", inputSchema = new { type = "object", properties = new { statistik = new { type = "string" }, ereignis = new { type = "string" }, wirkung = new { type = "string", @enum = new[] { "Nachfuehren", "Aufgabe" } }, schwellwert = new { type = "number" }, rolle = new { type = "string" } }, required = new[] { "statistik", "ereignis", "wirkung" } } },
    ];

    private static Statistikbeschreibung Lesen(JsonNode? n)
    {
        try
        {
            var filter = new Dictionary<string, IReadOnlyList<string>>();
            if (n?["filter"] is JsonObject f)
            {
                foreach (var (k, v) in f)
                {
                    filter[k] = v?.AsArray().Select(x => x!.ToString()).ToList() ?? [];
                }
            }

            return new Statistikbeschreibung(n!["kennzahl"]!.GetValue<string>(), n["dimensionen"]?.AsArray().Select(x => x!.GetValue<string>()).ToList() ?? [], filter,
                DateOnly.Parse(n["von"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture),
                DateOnly.Parse(n["bis"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture), n["darstellung"]?.GetValue<string>() ?? "Tabelle");
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or NullReferenceException or KeyNotFoundException)
        {
            throw new McpFehler(-32602, "Beschreibung unvollständig: kennzahl, von, bis (JJJJ-MM-TT) sind Pflicht; dimensionen und filter nur mit Katalogschlüsseln.");
        }
    }

    private static object Text(object daten) => new { content = new[] { new { type = "text", text = JsonSerializer.Serialize(daten, Json) } }, structuredContent = daten };

    private static async Task<object> AufrufenAsync(IServiceProvider sp, Agentenkontext k, JsonNode p)
    {
        var name = p["name"]?.GetValue<string>();
        var arg = p["arguments"];
        var d = sp.GetRequiredService<SmartStatistikDienst>();
        try
        {
            switch (name)
            {
                case "katalog":
                    return Text(new
                    {
                        kennzahlen = (await d.KatalogAsync()).Select(x => new { x.Schluessel, x.Name, x.Einheit, x.Zweck, besondereDaten = x.Besonders, x.Dimensionen, stichtagsbezogen = x.Stichtag }),
                        dimensionen = Statistikkatalog.Dimensionen.Select(x => new { x.Schluessel, x.Name, x.Werte }),
                        darstellungen = Statistikpruefer.Darstellungen,
                        hinweis = "Werte der Schule erhalten Sie nicht. Mindestens 5 Personen je Wert, bei besonderen Daten 10.",
                    });
                case "ereigniskatalog":
                    return Text(new { ereignisse = Statistikkatalog.Ereignisse.Select(e => new { art = e.Art, bedeutung = e.Bedeutung }) });
                case "pruefen":
                {
                    var fehler = await d.PruefenAsync(Lesen(arg?["beschreibung"]));
                    return Text(new { gueltig = fehler.Count == 0, fehler });
                }

                case "probelauf":
                {
                    var a = await d.ProbelaufAsync(Lesen(arg?["beschreibung"]));
                    return Text(new
                    {
                        hinweis = "Erfundene Daten der Übungsschule (gleiches Schema) – nicht die echte Schule.", gueltig = a.Gueltig, a.Fehler,
                        zellen = a.Ergebnis?.Zellen.Select(z => new { schluessel = z.Schluessel, wert = z.Wert, unterdrueckt = z.Unterdrueckt }), summe = a.Ergebnis?.Gesamt,
                    });
                }

                case "ausfuehren":
                {
                    var b = Lesen(arg?["beschreibung"]);
                    var titel = arg?["titel"]?.GetValue<string>() ?? "Statistik";
                    var fehler = await d.PruefenAsync(b);
                    if (fehler.Count > 0)
                    {
                        return Text(new { gueltig = false, fehler });
                    }

                    var id = await d.SpeichernAsync($"KI: {titel}", b, false, false);
                    var a = await d.AusfuehrenAsync(b, id, k.SitzungId);
                    return Text(new { statistik = id, metadaten = a.Metadaten, ergebnisFuerDiePerson = $"SchulPerfekt → SmartStatistics → „KI: {titel}“" });
                }

                case "live_trigger_vorschlagen":
                {
                    var abo = await sp.GetRequiredService<StatistikaboDienst>().VorschlagenAsync(Guid.Parse(arg!["statistik"]!.GetValue<string>()), arg["ereignis"]!.GetValue<string>(),
                        Enum.Parse<Abowirkung>(arg["wirkung"]!.GetValue<string>()), arg["schwellwert"]?.GetValue<decimal>(), arg["rolle"]?.GetValue<string>());
                    return Text(new { abo, status = "vorgeschlagen – wartet auf Freigabe durch die Schulleitung" });
                }

                default:
                    throw new McpFehler(-32602, $"Werkzeug „{name}“ unbekannt.");
            }
        }
        catch (FachlicherFehler e)
        {
            return new { content = new[] { new { type = "text", text = e.AlsFreigabe.Erklaerung } }, isError = true };
        }
    }

    private static string Seite(string titel, string inhalt) =>
        $"""
        <!doctype html><html lang="de"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{titel} – SchulPerfekt</title>
        <link rel="stylesheet" href="../werkzeuge/werkzeug.css"></head><body><main class="wz-fehler"><h1>{titel}</h1>{inhalt}</main></body></html>
        """;
}
