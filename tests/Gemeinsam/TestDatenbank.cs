using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchulPerfekt.Infrastructure.Persistenz;

namespace SchulPerfekt.Tests.Gemeinsam;

/// <summary>
/// Wegwerf-Datenbank je Testklasse im lokalen PostgreSQL-Container (architektur.md „Tests“): eigener Datenbankname je Lauf,
/// Schema aus dem Modell, nach dem Test gelöscht. Verbindung über SCHULPERFEKT_TEST_DB, Standard ist der Entwicklungscontainer.
/// </summary>
public sealed class TestDatenbank : IAsyncLifetime
{
    public static readonly string Basisverbindung = Environment.GetEnvironmentVariable("SCHULPERFEKT_TEST_DB")
        ?? "Host=127.0.0.1;Port=5440;Username=schulperfekt;Password=entwicklung";

    public string Name { get; } = $"schulperfekt_test_{Guid.NewGuid():N}"[..36];

    public string Verbindung => new NpgsqlConnectionStringBuilder(Basisverbindung) { Database = Name }.ConnectionString;

    public DbContextOptions<PostgresDatenbank> Optionen => new DbContextOptionsBuilder<PostgresDatenbank>().UseNpgsql(Verbindung).Options;

    public PostgresDatenbank Neu() => new(Optionen);

    public async ValueTask InitializeAsync()
    {
        await using var db = Neu();
        await DatenbankInitialisierung.InitialisierenAsync(db, beiAbweichungNeuAnlegen: true);
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using var db = Neu();
        // Unter Last (viele Testklassen parallel) dauert das Löschen der Wegwerf-Datenbank länger als die Standardzeit von 30 Sekunden.
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(3));
        await db.Database.EnsureDeletedAsync();
    }
}
