using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Infrastructure.Betrieb;
using SchulPerfekt.Infrastructure.Persistenz;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Infrastructure.Tests;

/// <summary>Infrastruktur gegen echte PostgreSQL-Wegwerfdatenbank: Ausschlussbedingungen, Collation, Protokollkette (architektur.md „Tests“).</summary>
public sealed class DatenbankTests(TestDatenbank datenbank) : IClassFixture<TestDatenbank>
{
    private static Vorgang Vorgang(string art, DateTimeOffset am, string? grund = null) =>
        new() { Art = art, Zeitpunkt = am, Kanal = Kanal.Verwaltung, Grund = grund, Regel = "Test" };

    [Fact]
    public async Task Ueberlappende_gueltige_Versionen_lehnt_die_Datenbank_ab()
    {
        await using var db = datenbank.Neu();
        var person = new Person();
        var v1 = Vorgang("Ersterfassung", DateTimeOffset.UtcNow);
        db.AddRange(person, v1);
        db.Add(Zeitachse.Erfassen(new Personenname { PersonId = person.Id, Vorname = "Mia", Nachname = "Berger" }, new DateOnly(2020, 1, 1), null, v1));
        await db.SaveChangesAsync();

        // Am Zeitachse-Dienst vorbei eine zweite, überlappende Version: muss scheitern.
        var v2 = Vorgang("Falsch", DateTimeOffset.UtcNow);
        db.Add(v2);
        db.Add(new Personenname { PersonId = person.Id, Vorname = "Mia", Nachname = "Krause", GueltigVon = new DateOnly(2024, 1, 1), ErfasstDurch = v2 });
        // Die Bedingung ist aufgeschoben (DEFERRABLE), der Fehler kommt beim Abschluss der Transaktion.
        var fehler = await Should.ThrowAsync<Exception>(() => db.SaveChangesAsync());
        var pg = fehler as PostgresException ?? fehler.InnerException as PostgresException;
        pg.ShouldNotBeNull().SqlState.ShouldBe("23P01");
    }

    [Fact]
    public async Task Aenderung_ab_Datum_bleibt_stichtagsgenau_abfragbar()
    {
        await using var db = datenbank.Neu();
        var zeit = new FakeTimeProvider(new DateTimeOffset(2026, 9, 1, 8, 0, 0, TimeSpan.Zero));
        var person = new Person();
        var v1 = Vorgang("Ersterfassung", zeit.GetUtcNow());
        db.AddRange(person, v1);
        db.Add(Zeitachse.Erfassen(new Personenname { PersonId = person.Id, Vorname = "Lena", Nachname = "Schmidt" }, new DateOnly(2018, 3, 1), null, v1));
        await db.SaveChangesAsync();

        zeit.Advance(TimeSpan.FromDays(10));
        var v2 = Vorgang("Namensänderung ab Datum", zeit.GetUtcNow());
        db.Add(v2);
        var bestehend = await db.Set<Personenname>().Where(n => n.PersonId == person.Id).ToListAsync();
        db.Anwenden(Zeitachse.Setzen(bestehend, new Personenname { PersonId = person.Id, Vorname = "Lena", Nachname = "Yilmaz" },
            new DateOnly(2026, 9, 5), null, v2, Erfassungsart.AenderungAbDatum));
        await db.SaveChangesAsync();

        (await db.Gueltig<Personenname>(new DateOnly(2026, 9, 4)).SingleAsync(n => n.PersonId == person.Id)).Nachname.ShouldBe("Schmidt");
        (await db.Gueltig<Personenname>(new DateOnly(2026, 9, 6)).SingleAsync(n => n.PersonId == person.Id)).Nachname.ShouldBe("Yilmaz");
        // Wissensstand vom 2. September: damals galt für den 6. September noch „Schmidt“.
        (await db.AlsStichtag<Personenname>(new DateOnly(2026, 9, 6), new DateTimeOffset(2026, 9, 2, 0, 0, 0, TimeSpan.Zero))
            .SingleAsync(n => n.PersonId == person.Id)).Nachname.ShouldBe("Schmidt");
    }

    [Fact]
    public async Task Namen_sortieren_nach_DIN_5007_2()
    {
        await using var db = datenbank.Neu();
        var v = Vorgang("Erfassung", DateTimeOffset.UtcNow);
        db.Add(v);
        foreach (var n in new[] { "Müller", "Mueller", "Muster", "Maier", "Möller" })
        {
            var p = new Person();
            db.Add(p);
            db.Add(Zeitachse.Erfassen(new Personenname { PersonId = p.Id, Vorname = "X", Nachname = n }, new DateOnly(2000, 1, 1), null, v));
        }

        await db.SaveChangesAsync();
        var sortiert = await db.Set<Personenname>().Where(n => n.Vorname == "X").OrderBy(n => n.Nachname).Select(n => n.Nachname).ToListAsync();
        sortiert.IndexOf("Möller").ShouldBeLessThan(sortiert.IndexOf("Muster"));
        sortiert.IndexOf("Müller").ShouldBeLessThan(sortiert.IndexOf("Muster"));
    }

    [Fact]
    public async Task Protokoll_ist_verkettet_und_nur_anhaengend()
    {
        await using (var db = datenbank.Neu())
        {
            db.Add(Vorgang("A", DateTimeOffset.UtcNow));
            db.Add(Vorgang("B", DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        var fabrik = new PooledDbContextFactory<PostgresDatenbank>(datenbank.Optionen);
        var protokoll = new Protokolldienst(fabrik, TimeProvider.System);
        await protokoll.SchreibenAsync(Protokollart.Lesezugriff, null, null, "Person", Guid.NewGuid(), "Lesezugriff Fehlzeiten");
        (await protokoll.KettePruefenAsync()).ShouldBeNull();

        await using var db2 = datenbank.Neu();
        var fehler = await Should.ThrowAsync<PostgresException>(() => db2.Database.ExecuteSqlRawAsync("UPDATE \"Protokolleintrag\" SET \"Text\" = 'x'"));
        fehler.MessageText.ShouldContain("nur anhängend");
    }
}
