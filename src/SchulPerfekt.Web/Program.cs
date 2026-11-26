using System.Globalization;
using SchulPerfekt.Infrastructure;
using SchulPerfekt.Web;

var deutsch = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = deutsch;
CultureInfo.DefaultThreadCurrentUICulture = deutsch;

// Gesundheitsprüfung im Container: „dotnet SchulPerfekt.Web.dll --gesundheit“ fragt /gesund ab.
if (args.Contains("--gesundheit"))
{
    using var http = new HttpClient();
    var antwort = await http.GetAsync(Environment.GetEnvironmentVariable("GESUNDHEIT_URL") ?? "http://127.0.0.1:8080/gesund");
    return antwort.IsSuccessStatusCode ? 0 : 1;
}

var builder = WebApplication.CreateBuilder(args);
Startkonfiguration.DiensteEinrichten(builder);
var app = builder.Build();

if (args.Contains("--datenbankstand"))
{
    // Vorabprüfung beim Ausrollen (ausrollen.sh): Was würde DIESE Version mit der vorhandenen Datenbank tun? Ändert nichts.
    await using var scope = app.Services.CreateAsyncScope();
    await using var db = await scope.ServiceProvider
        .GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<SchulPerfekt.Infrastructure.Persistenz.PostgresDatenbank>>().CreateDbContextAsync();
    var zustand = await SchulPerfekt.Infrastructure.Persistenz.DatenbankInitialisierung.StandAsync(db);
    Console.WriteLine(zustand.Zeile);
    return zustand.Exitcode;
}

return await Startkonfiguration.StartenAsync(app);

/// <summary>Einstiegspunkt für Tests (WebApplicationFactory).</summary>
public partial class Program;
