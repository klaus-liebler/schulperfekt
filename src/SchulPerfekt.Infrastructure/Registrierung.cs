using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Quartz;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Infrastructure.Betrieb;
using SchulPerfekt.Infrastructure.Persistenz;

namespace SchulPerfekt.Infrastructure;

public static class Registrierung
{
    public const string StandardVerbindung = "Host=127.0.0.1;Port=5440;Database=schulperfekt;Username=schulperfekt;Password=entwicklung";

    public static IServiceCollection AddSchulPerfektInfrastruktur(this IServiceCollection dienste, IConfiguration konfiguration, string datenverzeichnis)
    {
        var verbindung = konfiguration.GetConnectionString("SchulPerfekt") ?? StandardVerbindung;
        dienste.AddDbContextFactory<PostgresDatenbank>(o => o.UseNpgsql(verbindung, n => n.CommandTimeout(120)).AddInterceptors(new Mandantenbindung()));
        // Identity-Tabellen (Anmeldung) mit Passkeys: Schemaversion für jeden Kontext aus diesen Diensten, auch ohne Web-Anmeldung (Tests, Werkzeuge)
        dienste.Configure<Microsoft.AspNetCore.Identity.IdentityOptions>(o => o.Stores.SchemaVersion = Microsoft.AspNetCore.Identity.IdentitySchemaVersions.Version3);
        dienste.AddScoped<Application.Daten.Datenbank>(s =>
        {
            var db = s.GetRequiredService<IDbContextFactory<PostgresDatenbank>>().CreateDbContext();
            var ausfuehrung = s.GetRequiredService<Ausfuehrung>();
            db.Schule = () => ausfuehrung.SchuleId; // je Verbindung neu gelesen (Mandantentrennung)
            return db;
        });
        dienste.AddSingleton<ILandesprofile>(_ => new Landesprofilspeicher(konfiguration["Landesprofile:Verzeichnis"] ?? Landesprofilspeicher.StandardVerzeichnis));
        dienste.AddSingleton<ISchluesseldienst>(_ => new Schluesseldienst(konfiguration, datenverzeichnis));
        dienste.AddSingleton<IProtokoll, Protokolldienst>();
        dienste.AddSingleton<Protokolldienst>();
        dienste.AddSingleton<IPdfErzeuger, Dokumente.PdfErzeuger>();
        dienste.AddScoped<IVorgangsruecknahme, Vorgangsruecknahme>();
        dienste.AddSingleton<IKanaluebersicht, Kanaluebersicht>();
        dienste.AddSingleton<Application.Monitore.IFolienwandler, Monitore.LibreOfficeFolienwandler>();
        return dienste;
    }

    /// <summary>
    /// Echte Zustellkanäle (Fahrplan I6), wenn konfiguriert: Mail über SMTP („Zustellung:Mail:Host“), Web-Push („Zustellung:Push:Kontakt“).
    /// Nach den Mocks registrieren: der zuletzt registrierte Kanal je Art gewinnt.
    /// </summary>
    public static IServiceCollection AddSchulPerfektZustellung(this IServiceCollection dienste, IConfiguration konfiguration, string datenverzeichnis)
    {
        var mail = konfiguration.GetSection("Zustellung:Mail").Get<Zustellung.Mailoptionen>() ?? new();
        var push = konfiguration.GetSection("Zustellung:Push").Get<Zustellung.Pushoptionen>() ?? new();
        dienste.AddSingleton(mail);
        dienste.AddSingleton(push);
        dienste.AddSingleton(_ => new Zustellung.VapidSchluessel(datenverzeichnis));
        dienste.AddHttpClient("webpush", c => c.Timeout = TimeSpan.FromSeconds(20));
        if (mail.Aktiv)
        {
            dienste.AddSingleton<IZustellkanal, Zustellung.MailZustellung>();
        }

        if (push.Aktiv)
        {
            dienste.AddSingleton<IZustellkanal, Zustellung.PushZustellung>();
        }

        return dienste;
    }

    /// <summary>Hintergrunddienste (Ereignisverteilung, Postausgang, Zeitplaner); in Tests ruft man sie direkt auf.</summary>
    public static IServiceCollection AddSchulPerfektHintergrund(this IServiceCollection dienste)
    {
        dienste.AddHostedService<Hintergrund.Ereignisverteiler>();
        dienste.AddHostedService<Hintergrund.Postausgangsverteiler>();
        dienste.AddHostedService<Hintergrund.Massenauftraege>();
        dienste.AddQuartz(Hintergrund.Planlauf.Einrichten);
        dienste.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);
        return dienste;
    }
}

/// <summary>Übersicht der angebundenen Zustellkanäle (je Kanal der zuletzt registrierte, wie beim Postausgangsverteiler).</summary>
internal sealed class Kanaluebersicht(IEnumerable<IZustellkanal> kanaele) : IKanaluebersicht
{
    public IReadOnlyList<Kanalbeschreibung> Kanaele { get; } = kanaele.GroupBy(k => k.Kanal).Select(g => g.Last())
        .Select(k => new Kanalbeschreibung(k.Kanal, k.Beschreibung, k.Echt)).ToList();
}
