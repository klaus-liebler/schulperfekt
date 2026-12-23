using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Radzen;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Web.Sicherheit;

/// <summary>Angaben der Anmeldung im Cookie (keine Personendaten außer Ids und Anzeigename).</summary>
public static class Anspruch
{
    public const string KontoId = "sc:konto";
    public const string PersonId = "sc:person";
    public const string SchuleId = "sc:schule";
    public const string Kontext = "sc:kontext";
    public const string EchteKontoId = "sc:echtkonto";

    public static Guid? Wert(ClaimsPrincipal p, string art) => Guid.TryParse(p.FindFirstValue(art), out var g) ? g : null;

    /// <summary>
    /// Mit zweitem Faktor angemeldet (FK-01 R6: Freigaben)? Identity setzt „amr=mfa“ (TOTP, Passkey mit Nutzerprüfung, MFA-Nachweis des
    /// Identitätsdienstes). Die Klick-Anmeldung (nur Testsystem, Schulung, Lerninstanz) gilt wie bisher als Anmeldung mit zweitem Faktor.
    /// </summary>
    public static bool MitZweitemFaktor(ClaimsPrincipal p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return p.HasClaim("amr", "mfa") || p.HasClaim(ClaimTypes.AuthenticationMethod, nameof(CorePerfect.Sicherheit.Anmeldeart.Test));
    }

    /// <summary>Überträgt die Anmeldung auf den Ausführungskontext eines Dienstbereichs.</summary>
    public static void Uebertragen(ClaimsPrincipal p, Ausfuehrung a, Kanal kanal)
    {
        a.KontoId = Wert(p, KontoId);
        a.PersonId = Wert(p, PersonId);
        a.SchuleId = Wert(p, SchuleId);
        a.ZweiterFaktor = MitZweitemFaktor(p);
        a.Kontext = Enum.TryParse<Ausfuehrungskontext>(p.FindFirstValue(Kontext), out var k) ? k : Ausfuehrungskontext.Echtbetrieb;
        a.Kanal = kanal;
    }
}

/// <summary>
/// Führt Dienstaufrufe der Oberfläche in einem eigenen Bereich aus (frische Datenbankverbindung je Aktion, Blazor-Server-tauglich),
/// mit der Anmeldung des Nutzers als Ausführungskontext. Fachliche Ablehnungen werden als erklärte Meldung gezeigt (FK-00 R12).
/// </summary>
public sealed class Arbeitsbereich : IDisposable
{
    private readonly IServiceScopeFactory bereiche;
    private readonly AuthenticationStateProvider anmeldung;
    private readonly NotificationService meldungen;
    private Task<AuthenticationState>? zustand;

    public Arbeitsbereich(IServiceScopeFactory bereiche, AuthenticationStateProvider anmeldung, NotificationService meldungen)
    {
        this.bereiche = bereiche;
        this.anmeldung = anmeldung;
        this.meldungen = meldungen;
        anmeldung.AuthenticationStateChanged += Geaendert;
    }

    private void Geaendert(Task<AuthenticationState> neu) => zustand = neu;

    public void Dispose() => anmeldung.AuthenticationStateChanged -= Geaendert;

    public async Task<ClaimsPrincipal> NutzerAsync() => (await (zustand ??= anmeldung.GetAuthenticationStateAsync())).User;

    public async Task<T> MitAsync<T>(Func<IServiceProvider, Task<T>> aktion)
    {
        await using var scope = bereiche.CreateAsyncScope();
        Anspruch.Uebertragen(await NutzerAsync(), scope.ServiceProvider.GetRequiredService<Ausfuehrung>(), Kanal.Verwaltung);
        return await aktion(scope.ServiceProvider);
    }

    public Task<T> MitAsync<TDienst, T>(Func<TDienst, Task<T>> aktion) where TDienst : notnull =>
        MitAsync(sp => aktion(sp.GetRequiredService<TDienst>()));

    /// <summary>Aktion ausführen; fachliche Fehler als Meldung statt Ausnahme. Liefert <c>default</c> bei Ablehnung.</summary>
    public async Task<T?> VersuchenAsync<T>(Func<IServiceProvider, Task<T>> aktion)
    {
        try
        {
            return await MitAsync(aktion);
        }
        catch (FachlicherFehler fehler)
        {
            meldungen.Notify(new NotificationMessage
            {
                Severity = NotificationSeverity.Warning,
                Summary = "Nicht möglich",
                Detail = fehler.AlsFreigabe.Erklaerung,
                Duration = 9000,
            });
            return default;
        }
    }

    public void Erfolg(string text) => meldungen.Notify(new NotificationMessage { Severity = NotificationSeverity.Success, Summary = text, Duration = 4000 });

    public void Fehler(string text) => meldungen.Notify(new NotificationMessage { Severity = NotificationSeverity.Warning, Summary = text, Duration = 6000 });
}
