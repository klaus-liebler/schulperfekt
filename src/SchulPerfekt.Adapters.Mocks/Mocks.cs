using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Betrieb;

namespace SchulPerfekt.Adapters.Mocks;

/// <summary>Was die Mock-Kanäle „versendet“ haben (Entwicklung: sichtbar unter /entwicklung/postfach). Keine echten Mails, kein SMS.</summary>
public sealed class MockPostfach
{
    private readonly ConcurrentQueue<Postausgangseintrag> eintraege = new();

    public IReadOnlyList<Postausgangseintrag> Eintraege => eintraege.Reverse().ToList();

    public void Ablegen(Postausgangseintrag e)
    {
        eintraege.Enqueue(e);
        while (eintraege.Count > 2000 && eintraege.TryDequeue(out _))
        {
        }
    }
}

/// <summary>Zustellkanal-Mock: legt Ausgänge ins Mock-Postfach. Personen nur pseudonym im Log (NFA, „keine Personendaten in Logs“).</summary>
public sealed class MockZustellkanal(Ausgangskanal kanal, MockPostfach postfach, ILogger<MockZustellkanal> log) : IZustellkanal
{
    public Ausgangskanal Kanal { get; } = kanal;

    public string Beschreibung => "Mock-Postfach (Testsystem, /entwicklung/postfach)";

    public bool Echt => false;

    public Task SendenAsync(Postausgangseintrag eintrag, CancellationToken abbruch)
    {
        postfach.Ablegen(eintrag);
        log.LogInformation("Mock-{Kanal}: Ausgang {Id} an Person {Person} zugestellt", Kanal, eintrag.Id, eintrag.EmpfaengerPersonId);
        return Task.CompletedTask;
    }
}

/// <summary>Übersetzungs-Mock: kennzeichnet den Text mit der Zielsprache (echter Dienst des Trägers später über denselben Port).</summary>
public sealed class MockUebersetzer : IUebersetzer
{
    public IReadOnlyList<(string Code, string Name)> Sprachen { get; } =
    [
        ("en", "English"), ("tr", "Türkçe"), ("uk", "Українська"), ("ar", "العربية"), ("pl", "Polski"), ("ru", "Русский"), ("ro", "Română"),
    ];

    public Task<string> UebersetzenAsync(string text, string zielsprache, CancellationToken abbruch) =>
        Task.FromResult($"[{zielsprache.ToUpperInvariant()} – maschinelle Übersetzung, Testsystem]\n\n{text}");
}

/// <summary>Geokodierungs-Mock: reproduzierbare Entfernung aus der Anschrift (300 m bis 4,5 km).</summary>
public sealed class MockGeokodierer : IGeokodierer
{
    public Task<int?> SchulwegMeterAsync(string anschrift, string schulanschrift, CancellationToken abbruch)
    {
        var h = SHA256.HashData(Encoding.UTF8.GetBytes(anschrift.Trim().ToLowerInvariant()));
        return Task.FromResult<int?>(300 + (BitConverter.ToUInt16(h, 0) % 4200));
    }
}

public static partial class Registrierung
{
    public static IServiceCollection AddSchulPerfektMocks(this IServiceCollection dienste)
    {
        dienste.AddSingleton<MockPostfach>();
        foreach (var kanal in Enum.GetValues<Ausgangskanal>())
        {
            dienste.AddSingleton<IZustellkanal>(s => new MockZustellkanal(kanal, s.GetRequiredService<MockPostfach>(), s.GetRequiredService<ILogger<MockZustellkanal>>()));
        }

        dienste.AddSingleton<IUebersetzer, MockUebersetzer>();
        dienste.AddSingleton<IGeokodierer, MockGeokodierer>();
        KiRegistrierung(dienste);
        return dienste;
    }

    static partial void KiRegistrierung(IServiceCollection dienste);
}
