using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Components;
using SchulPerfekt.Fachregeln.Portal;

namespace SchulPerfekt.Portal.Dienste;

/// <summary>Fachliche Ablehnung vom Server (422) mit erklärtem Grund.</summary>
public sealed class Ablehnung(Fehler fehler) : Exception(fehler.Text)
{
    public Fehler Fehler { get; } = fehler;
}

/// <summary>Zugriff auf die REST-API; nicht angemeldet → Anmeldeseite des Servers (das Cookie gilt auch für /app).</summary>
public sealed class Api(HttpClient http, NavigationManager navigation)
{
    private async Task<HttpResponseMessage> PruefenAsync(HttpResponseMessage antwort)
    {
        if (antwort.StatusCode == HttpStatusCode.Unauthorized)
        {
            navigation.NavigateTo("../anmelden?ReturnUrl=app%2F", forceLoad: true);   // relativ zur Basis /…/app/
            throw new Ablehnung(new Fehler("NICHT_ANGEMELDET", "Bitte anmelden.", null, null));
        }

        if (antwort.StatusCode == HttpStatusCode.UnprocessableEntity)
        {
            throw new Ablehnung((await antwort.Content.ReadFromJsonAsync<Fehler>())!);
        }

        antwort.EnsureSuccessStatusCode();
        return antwort;
    }

    public async Task<T> HolenAsync<T>(string pfad) => (await (await PruefenAsync(await http.GetAsync("api/portal/" + pfad))).Content.ReadFromJsonAsync<T>())!;

    public async Task<T> SendenAsync<T>(string pfad, object daten) =>
        (await (await PruefenAsync(await http.PostAsJsonAsync("api/portal/" + pfad, daten))).Content.ReadFromJsonAsync<T>())!;

    /// <summary>Laufende Notfalllage oder null (204, auch für Konten ohne Notfallrecht).</summary>
    public async Task<Lagehinweis?> NotfallAsync()
    {
        var antwort = await PruefenAsync(await http.GetAsync("api/portal/notfall"));
        return antwort.StatusCode == HttpStatusCode.NoContent ? null : await antwort.Content.ReadFromJsonAsync<Lagehinweis>();
    }

    /// <summary>Nächster Elternsprechtag oder null (204).</summary>
    public async Task<Sprechtagansicht?> SprechtagAsync()
    {
        var antwort = await PruefenAsync(await http.GetAsync("api/portal/sprechtag"));
        return antwort.StatusCode == HttpStatusCode.NoContent ? null : await antwort.Content.ReadFromJsonAsync<Sprechtagansicht>();
    }

    public async Task SendenAsync(string pfad, object? daten = null) => await PruefenAsync(await http.PostAsJsonAsync("api/portal/" + pfad, daten ?? new { }));
}
