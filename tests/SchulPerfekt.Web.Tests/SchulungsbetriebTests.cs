using Microsoft.Extensions.Time.Testing;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Infrastructure.Hintergrund;
using SchulPerfekt.Infrastructure.Persistenz;
using SchulPerfekt.Tests.Gemeinsam;
using SchulPerfekt.Web.Schulung;

namespace SchulPerfekt.Web.Tests;

/// <summary>Schulungsbetrieb (FK-14): Spielzeit, Zeitplaner und Drehbuch nach Spielzeit, Vorlagen und Schutz fremder Datenbanken.</summary>
public sealed class SchulungsbetriebTests
{
    private static readonly DateTimeOffset Montag0715 = new(2026, 11, 23, 7, 15, 0, TimeSpan.FromHours(1));

    [Fact]
    public void Spielzeit_angehalten_steht_still_und_laeuft_mit_dem_letzten_Tempo_weiter()
    {
        var echt = new FakeTimeProvider(new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.Zero));
        var uhr = new Spielzeit(Montag0715, tempo: 0, echt);
        echt.Advance(TimeSpan.FromMinutes(10));
        uhr.GetUtcNow().ShouldBe(Montag0715);
        uhr.TempoSetzen(60);
        echt.Advance(TimeSpan.FromMinutes(1));
        uhr.GetUtcNow().ShouldBe(Montag0715.AddHours(1));
        uhr.Anhalten();
        echt.Advance(TimeSpan.FromHours(5));
        uhr.GetUtcNow().ShouldBe(Montag0715.AddHours(1));
        uhr.Weiter();
        uhr.Tempo.ShouldBe(60);
    }

    [Fact]
    public void Zeitlupe_verlangsamt_und_Tempo_bleibt_in_Grenzen()
    {
        var echt = new FakeTimeProvider(DateTimeOffset.UnixEpoch);
        var uhr = new Spielzeit(Montag0715, tempo: 0.1, echt);
        echt.Advance(TimeSpan.FromMinutes(10));
        uhr.GetUtcNow().ShouldBe(Montag0715.AddMinutes(1));
        uhr.TempoSetzen(10_000);
        uhr.Tempo.ShouldBe(Spielzeit.MaxTempo);
        uhr.TempoSetzen(-3);
        uhr.Angehalten.ShouldBeTrue();
    }

    [Fact]
    public void Spielzeit_laesst_sich_nur_vorwaerts_stellen_Spruenge_setzen_neuen_Weltstand()
    {
        var uhr = new Spielzeit(Montag0715, tempo: 0, new FakeTimeProvider(DateTimeOffset.UnixEpoch));
        uhr.Vorstellen(Montag0715.AddHours(2));
        var fehler = Should.Throw<FachlicherFehler>(() => uhr.Vorstellen(Montag0715));
        fehler.Grundcode.ShouldBe("SPIELZEIT_ZURUECK");
        uhr.TempoSetzen(1);
        uhr.NeuerWeltstand(Montag0715);
        uhr.Weltstand.ShouldBe(1);
        uhr.Angehalten.ShouldBeTrue();
        uhr.LetztesTempo.ShouldBe(1);
        uhr.GetUtcNow().ShouldBe(Montag0715);
    }

    [Fact]
    public void Zeitstempel_und_Zeitgeber_bleiben_Realzeit()
    {
        // Echtzeitverbindungen (SignalR, Wartezeiten) messen mit GetTimestamp – das darf eine angehaltene Spielzeit nicht einfrieren (FK-14 R6)
        var uhr = new Spielzeit(Montag0715, tempo: 0);
        var vorher = uhr.GetTimestamp();
        Thread.Sleep(20);
        uhr.GetElapsedTime(vorher).ShouldBeGreaterThan(TimeSpan.FromMilliseconds(10));
    }

    [Fact]
    public void Spielzeitplaner_startet_jeden_ueberschrittenen_Lauf_einmal()
    {
        var planer = new Spielzeitplaner(null!, new Spielzeit(Montag0715), Microsoft.Extensions.Logging.Abstractions.NullLogger<Spielzeitplaner>.Instance);
        // Montag 7:14:59 bis 7:15:01: Gesundheit (7:15 Mo–Fr), Nachfrage (alle 5 Minuten ab 7) und Eskalation (alle 15 Minuten) sind fällig
        planer.Faellig(Montag0715.AddSeconds(-1), Montag0715.AddSeconds(1)).ShouldBe([Planlauf.Nachfrage, Planlauf.Eskalation, Planlauf.Gesundheit], ignoreOrder: true);
        // Zeitraffer über eine ganze Nacht: jeder Lauf höchstens einmal
        var nacht = planer.Faellig(Montag0715.AddHours(-12), Montag0715).ToList();
        nacht.ShouldBeUnique();
        nacht.ShouldContain(Planlauf.Konten);
        // angehalten (gleicher Zeitpunkt): nichts
        planer.Faellig(Montag0715, Montag0715).ShouldBeEmpty();
    }

    [Fact]
    public void Drehbuch_ist_geordnet_und_Marken_haben_gueltige_Vorlagennamen()
    {
        Drehbuch.Szenen.Select(s => s.Zeitpunkt).ShouldBeInOrder();
        Drehbuch.Marken.Select(m => m.Zeitpunkt).ShouldBeInOrder();
        Drehbuch.Marken.Select(m => m.Id).ShouldBeUnique();
        Drehbuch.Marken[0].Zeitpunkt.ShouldBe(Drehbuch.Beginn);
        foreach (var m in Drehbuch.Marken)
        {
            Should.NotThrow(() => Schulungsdatenbanken.Bezeichner(m.Vorlage("schulperfekt_vorlage")));
        }

        // Podium läuft im Arbeitsspeicher: keine Marke mitten in der Runde
        var podium = Drehbuch.Szenen.Where(s => s.Tag.StartsWith("podium")).ToList();
        Drehbuch.Marken.ShouldNotContain(m => m.Zeitpunkt >= podium.First().Zeitpunkt && m.Zeitpunkt < podium.Last().Zeitpunkt);
    }

    [Fact]
    public void Drehbuchtakt_bringt_Szenen_und_den_Alltag_jedes_Schultags()
    {
        var montag0700 = new DateTimeOffset(2026, 11, 23, 7, 0, 0, TimeSpan.FromHours(1));
        Drehbuchtakt.Faellig(montag0700.AddMinutes(-1), Montag0715.AddMinutes(10)).Select(s => s.Tag).ShouldBe([Drehbuch.Alltag, "montag"]);
        // nach der Woche: Alltag am Montag, 30.11., ohne Szenen
        var naechsteWoche = new DateTimeOffset(2026, 11, 30, 6, 0, 0, TimeSpan.FromHours(1));
        var spaeter = Drehbuchtakt.Faellig(naechsteWoche, naechsteWoche.AddHours(2)).ToList();
        spaeter.Count.ShouldBe(1);
        spaeter[0].IstAlltag.ShouldBeTrue();
    }

    [Fact]
    public void Freigabe_der_Steuerung_erklaert_die_Sperre_durch_die_Kursleitung()
    {
        var b = new Schulungsbetrieb(new Schulungsoptionen { Aktiv = true, TeilnehmerSteuern = false }, new Spielzeit(Montag0715), new Schulungsdatenbanken("Host=x;Database=y"),
            null!, Microsoft.Extensions.Logging.Abstractions.NullLogger<Schulungsbetrieb>.Instance);
        var f = b.Steuern(kursleitung: false);
        f.Erlaubt.ShouldBeFalse();
        f.Grundcode.ShouldBe("KURSLEITUNG_STEUERT");
        b.Steuern(kursleitung: true).Erlaubt.ShouldBeTrue();
    }

    [Fact]
    public void Datenbanknamen_werden_streng_geprueft()
    {
        Should.Throw<ArgumentException>(() => Schulungsdatenbanken.Bezeichner("x\"; DROP DATABASE schulperfekt; --"));
        Should.Throw<ArgumentException>(() => Schulungsdatenbanken.Bezeichner("Gross"));
        Schulungsdatenbanken.Bezeichner("schulperfekt_i07").ShouldBe("\"schulperfekt_i07\"");
    }

    [Fact]
    public async Task Kopieren_und_Loeschen_nur_fuer_gekennzeichnete_Datenbanken()
    {
        var name = $"schulperfekt_t{Guid.NewGuid():N}"[..30];
        var quelle = name + "_q";
        var ziel = name + "_z";
        var d = new Schulungsdatenbanken(TestDatenbank.Basisverbindung + ";Database=" + ziel);
        try
        {
            await d.LeerAnlegenAsync(quelle, Schulungsdatenbanken.Vorlagenkennung + "; test");
            await d.KopierenAsync(quelle, ziel, Schulungsdatenbanken.Instanzkennung + "; marke=mo-0715");
            (await d.VorhandenAsync(ziel)).ShouldBeTrue();
            (await d.KommentarAsync(ziel))!.ShouldStartWith(Schulungsdatenbanken.Instanzkennung);
            await d.LoeschenAsync(ziel);
            (await d.VorhandenAsync(ziel)).ShouldBeFalse();

            // ungekennzeichnete Datenbank (z. B. Echtbetrieb) wird nie gelöscht (FK-14 R2)
            await d.LeerAnlegenAsync(ziel, "irgendwas");
            await Should.ThrowAsync<InvalidOperationException>(() => d.LoeschenAsync(ziel));
            (await d.VorhandenAsync(ziel)).ShouldBeTrue();
        }
        finally
        {
            await using var con = new Npgsql.NpgsqlConnection(TestDatenbank.Basisverbindung + ";Database=postgres;Pooling=false");
            await con.OpenAsync();
            foreach (var n in new[] { quelle, ziel })
            {
                await using var cmd = new Npgsql.NpgsqlCommand($"DROP DATABASE IF EXISTS \"{n}\" WITH (FORCE)", con);
                await cmd.ExecuteNonQueryAsync();
            }
        }
    }
}
