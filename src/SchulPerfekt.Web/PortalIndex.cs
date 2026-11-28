namespace SchulPerfekt.Web;

/// <summary>
/// Startseite der App (Blazor WebAssembly unter /app/) mit der Basisadresse der Pfad-Basis: Läuft SchulPerfekt unter einem Pfad
/// (z. B. https://liebler…/schulperfekt), muss &lt;base href&gt; „/schulperfekt/app/“ lauten, sonst lädt die App ihre Dateien vom falschen Ort.
/// </summary>
internal static class PortalIndex
{
    public static async Task<IResult> AusliefernAsync(HttpContext http, IWebHostEnvironment umgebung)
    {
        var datei = umgebung.WebRootFileProvider.GetFileInfo("app/index.html");
        if (!datei.Exists)
        {
            return Results.NotFound();
        }

        await using var strom = datei.CreateReadStream();
        using var leser = new StreamReader(strom);
        var html = (await leser.ReadToEndAsync(http.RequestAborted))
            .Replace("<base href=\"/app/\" />", $"<base href=\"{http.Request.PathBase}/app/\" />", StringComparison.Ordinal);
        http.Response.Headers.CacheControl = "no-cache";
        return Results.Content(html, "text/html; charset=utf-8");
    }
}
