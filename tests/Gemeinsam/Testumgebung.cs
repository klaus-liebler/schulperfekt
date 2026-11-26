using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using SchulPerfekt.Adapters.Mocks;
using SchulPerfekt.Application;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Infrastructure;
using SchulPerfekt.Infrastructure.Hintergrund;
using SchulPerfekt.Infrastructure.Persistenz;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Tests.Gemeinsam;

/// <summary>
/// Testumgebung mit Wegwerf-Datenbank, Demoschule „Grundschule am Lindenhof“ und allen Diensten (Mocks für alles nach außen).
/// Die Zeit steht auf Montag, 23.11.2026, 7:30 Uhr (Schulzeit), damit Tagesabläufe reproduzierbar sind.
/// </summary>
public class Testumgebung : IAsyncLifetime
{
    public static readonly DateTimeOffset Startzeit = new(2026, 11, 23, 6, 30, 0, TimeSpan.Zero);

    private readonly TestDatenbank datenbank = new();

    public FakeTimeProvider Zeit { get; } = new(Startzeit);

    public ServiceProvider Dienste { get; private set; } = null!;

    public Demoschuldaten Demo { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await datenbank.InitializeAsync();
        var konfiguration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:SchulPerfekt"] = datenbank.Verbindung,
            ["Sicherheit:Feldschluessel"] = Convert.ToBase64String(new byte[32]),
        }).Build();
        var dienste = new ServiceCollection();
        dienste.AddLogging(l => l.SetMinimumLevel(LogLevel.Warning));
        dienste.AddSchulPerfektAnwendung(new Uri("http://localhost:5300/"));
        dienste.AddSchulPerfektInfrastruktur(konfiguration, Path.Combine(Path.GetTempPath(), "schulperfekt-test"));
        dienste.AddSchulPerfektMocks();
        dienste.AddSingleton<TimeProvider>(Zeit);
        Dienste = dienste.BuildServiceProvider();
        await using var db = await Dienste.GetRequiredService<IDbContextFactory<PostgresDatenbank>>().CreateDbContextAsync();
        Demo = (await Startdatenlader.LadenAsync(db, Dienste.GetRequiredService<ILandesprofile>().Profil("nrw"), Zeit))!;
    }

    public async ValueTask DisposeAsync()
    {
        await Dienste.DisposeAsync();
        await datenbank.DisposeAsync();
    }

    /// <summary>Neuer Bereich, angemeldet als das Konto mit dem Schlüssel (z. B. „sekretariat“, „schulleitung“, „mutter-mia“).</summary>
    public AsyncServiceScope Als(string kontoSchluessel, bool zweiterFaktor = true, Kanal kanal = Kanal.Verwaltung)
    {
        var scope = Dienste.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
        var kontoId = Demo.Konten[kontoSchluessel];
        var konto = db.Q<Konto>().Single(k => k.Id == kontoId);
        var a = scope.ServiceProvider.GetRequiredService<Ausfuehrung>();
        a.KontoId = konto.Id;
        a.PersonId = konto.PersonId;
        a.SchuleId = Demo.SchuleId;
        a.Kanal = kanal;
        a.ZweiterFaktor = zweiterFaktor;
        return scope;
    }

    /// <summary>Hintergrundverarbeitung (Ereignisse, Postausgang) einmal anstoßen.</summary>
    public async Task HintergrundAsync()
    {
        var fabrik = Dienste.GetRequiredService<IServiceScopeFactory>();
        await Ereignisverteiler.EinmalAsync(fabrik);
        await Postausgangsverteiler.EinmalAsync(fabrik);
    }
}

[CollectionDefinition("Demoschule")]
public sealed class DemoschuleSammlung : ICollectionFixture<Testumgebung>;

/// <summary>Eigene Demoschule für Abläufe, die viele Daten ändern (Schuljahreswechsel, Aufnahmeverfahren).</summary>
public sealed class JahresplanungUmgebung : Testumgebung;

[CollectionDefinition("Jahresplanung")]
public sealed class JahresplanungSammlung : ICollectionFixture<JahresplanungUmgebung>;

/// <summary>Eigene Demoschule für Abläufe, die die Uhr in eine Unterrichtsstunde stellen (Bildschirmübertragung).</summary>
public sealed class StundenUmgebung : Testumgebung;

[CollectionDefinition("Stunden")]
public sealed class StundenSammlung : ICollectionFixture<StundenUmgebung>;

/// <summary>Eigene Demoschule für Lasttests (NFA-04, NFA-05), damit Messungen andere Tests nicht stören.</summary>
public sealed class LastUmgebung : Testumgebung;

[CollectionDefinition("Last")]
public sealed class LastSammlung : ICollectionFixture<LastUmgebung>;

/// <summary>Eigene Demoschule für Notfall, Gesundheit, Unfall und Ganztag (Modul 12, FA-510): stellt die Uhr in den Schultag.</summary>
public sealed class NotfallUmgebung : Testumgebung;

[CollectionDefinition("Notfall")]
public sealed class NotfallSammlung : ICollectionFixture<NotfallUmgebung>;

/// <summary>Eigene Demoschule für Noten, Zeugnisse und Förderung (Modul 6/7): stellt die Uhr auch ins zweite Halbjahr.</summary>
public sealed class LeistungUmgebung : Testumgebung;

[CollectionDefinition("Leistung")]
public sealed class LeistungSammlung : ICollectionFixture<LeistungUmgebung>;

/// <summary>Eigene Demoschule für Veranstaltungen, Sprechtag, Wahlen, Statistik und Lern-Apps (Fahrplan I9).</summary>
public sealed class TermineUmgebung : Testumgebung;

[CollectionDefinition("Termine")]
public sealed class TermineSammlung : ICollectionFixture<TermineUmgebung>;

/// <summary>Eigene Demoschule für Räume, Gebäude und Ausleihe (Phase 3, Module 10 und 11).</summary>
public sealed class OrganisationUmgebung : Testumgebung;

[CollectionDefinition("Organisation")]
public sealed class OrganisationSammlung : ICollectionFixture<OrganisationUmgebung>;

/// <summary>Eigene Demoschule für Unterrichtsprofile und Prüfungsvorschlag (FA-1509 bis FA-1511): stellt die Uhr in eine Stunde.</summary>
public sealed class UnterrichtUmgebung : Testumgebung;

[CollectionDefinition("Unterricht")]
public sealed class UnterrichtSammlung : ICollectionFixture<UnterrichtUmgebung>;

/// <summary>Eigene Demoschule für den Stundenplaner (FA-306): legt Planstand-Entwürfe und Regeln an.</summary>
public sealed class StundenplanerUmgebung : Testumgebung;

[CollectionDefinition("Stundenplaner")]
public sealed class StundenplanerSammlung : ICollectionFixture<StundenplanerUmgebung>;

/// <summary>Demoschule plus Demo-Gymnasium mit Jahrgangsstufen EF und Q1 (Oberstufe, FA-308 ff.).</summary>
public sealed class OberstufeUmgebung : Testumgebung
{
    private Demoschuldaten? gymnasium;

    public async Task<Demoschuldaten> GymnasiumAsync()
    {
        if (gymnasium is null)
        {
            await using var db = await Dienste.GetRequiredService<IDbContextFactory<PostgresDatenbank>>().CreateDbContextAsync();
            gymnasium = await Startdatenlader.GymnasiumAsync(db, Dienste.GetRequiredService<ILandesprofile>().Profil("nrw"), Zeit);
        }

        return gymnasium;
    }

    /// <summary>Dienstbereich als Konto des Gymnasiums.</summary>
    public async Task<AsyncServiceScope> AlsGymnasiumAsync(string konto)
    {
        var gy = await GymnasiumAsync();
        var scope = Dienste.CreateAsyncScope();
        var k = scope.ServiceProvider.GetRequiredService<Datenbank>().Q<Konto>().Single(x => x.Id == gy.Konten[konto]);
        var a = scope.ServiceProvider.GetRequiredService<Ausfuehrung>();
        (a.KontoId, a.PersonId, a.SchuleId, a.ZweiterFaktor) = (k.Id, k.PersonId, gy.SchuleId, true);
        return scope;
    }
}

[CollectionDefinition("Oberstufe")]
public sealed class OberstufeSammlung : ICollectionFixture<OberstufeUmgebung>;
