using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Infrastructure.Persistenz;

namespace SchulPerfekt.Web.Schulung;

/// <summary>Konfiguration „Schulung“ (FK-14).</summary>
public sealed class Schulungsoptionen
{
    /// <summary>Schulungsbetrieb an: Instanz mit Spielzeit, Sprungmarken und Spielzeitleiste.</summary>
    public bool Aktiv { get; set; }

    /// <summary>Name der Instanz (i01 … i20), steht in der Spielzeitleiste und im Cookie-Namen (FK-14 R8).</summary>
    public string Instanz { get; set; } = "i01";

    /// <summary>Präfix der Vorlagen im PostgreSQL-Container.</summary>
    public string Vorlagen { get; set; } = "schulperfekt_vorlage";

    /// <summary>Marke, aus der eine fehlende Instanzdatenbank kopiert wird; danach steht die Spielzeit dort (angehalten).</summary>
    public string Startmarke { get; set; } = "mo-0715";

    /// <summary>Leitstandschlüssel der Kursleitung (Kopf „X-Schulung-Schluessel“); ohne Schlüssel keine Steuerung von außen.</summary>
    public string? Schluessel { get; set; }

    /// <summary>Statt zu starten: alle Vorlagen bauen und beenden (FK-14 A1).</summary>
    public bool VorlagenBauen { get; set; }

    /// <summary>Szenen und Alltag laufen automatisch, wenn die Spielzeit ihren Zeitpunkt überschreitet.</summary>
    public bool Drehbuch { get; set; } = true;

    /// <summary>Angemeldete Personen dürfen die Spielzeit ihrer Instanz steuern (sonst nur die Kursleitung, FK-14 R10).</summary>
    public bool TeilnehmerSteuern { get; set; } = true;
}

/// <summary>Zustand der Spielzeit für Leiste, Seite und Werkzeug der Kursleitung.</summary>
public sealed record Spielzeitstand(string Instanz, DateTimeOffset Spielzeit, double Tempo, double LetztesTempo, long Weltstand, bool Wartung,
    string? Marke, bool Drehbuch, bool TeilnehmerSteuern, string? LetzterFehler);

/// <summary>
/// Schulungsbetrieb einer Instanz (FK-14): Spielzeit steuern, zu Sprungmarken springen (Datenbank aus der Vorlage kopieren), Drehbuch an/aus.
/// </summary>
public sealed class Schulungsbetrieb(Schulungsoptionen optionen, Spielzeit uhr, Schulungsdatenbanken datenbanken, IServiceProvider dienste, ILogger<Schulungsbetrieb> log)
{
    private readonly SemaphoreSlim sprung = new(1, 1);

    public Schulungsoptionen Optionen => optionen;

    public Spielzeit Uhr => uhr;

    /// <summary>Zuletzt angesprungene Marke (bzw. Startmarke).</summary>
    public string? Marke { get; private set; }

    public string? LetzterFehler { get; private set; }

    public Spielzeitstand Stand => new(optionen.Instanz, uhr.GetUtcNow(), uhr.Tempo, uhr.LetztesTempo, uhr.Weltstand, uhr.Wartung, Marke,
        optionen.Drehbuch, optionen.TeilnehmerSteuern, LetzterFehler);

    /// <summary>Ob eine angemeldete Person steuern darf; sonst mit Grund (gesperrte Aktion erklärt).</summary>
    public Freigabe Steuern(bool kursleitung) => kursleitung || optionen.TeilnehmerSteuern
        ? Freigabe.Ja
        : Freigabe.Nein("KURSLEITUNG_STEUERT", "Die Kursleitung steuert gerade die Spielzeit aller Instanzen.", "Kursleitung");

    /// <summary>Beim Start: fehlende Instanzdatenbank aus der Startmarke kopieren, vorhandene auf Kennzeichnung prüfen (FK-14 A2, R2).</summary>
    public async Task VorbereitenAsync(CancellationToken abbruch = default)
    {
        var marke = Drehbuch.Marke(optionen.Startmarke)
            ?? throw new InvalidOperationException($"Unbekannte Startmarke „{optionen.Startmarke}“ (bekannt: {string.Join(", ", Drehbuch.Marken.Select(m => m.Id))}).");
        var name = datenbanken.Datenbank;
        if (await datenbanken.VorhandenAsync(name, abbruch))
        {
            var kommentar = await datenbanken.KommentarAsync(name, abbruch) ?? "";
            if (!kommentar.StartsWith(Schulungsdatenbanken.Instanzkennung, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Schulungsbetrieb verweigert: Die Datenbank „{name}“ ist nicht als Schulungsinstanz gekennzeichnet (FK-14 R2). Bitte eine eigene Instanzdatenbank angeben.");
            }

            var gemerkt = kommentar.Split(';').Select(t => t.Trim()).FirstOrDefault(t => t.StartsWith("marke=", StringComparison.Ordinal))?[6..];
            marke = Drehbuch.Marke(gemerkt ?? "") ?? marke;
        }
        else
        {
            await VorlageKopierenAsync(marke, name, abbruch);
        }

        Marke = marke.Id;
        uhr.NeuerWeltstand(marke.Zeitpunkt);
        log.LogInformation("Schulungsinstanz {Instanz} auf Datenbank {Datenbank}, Spielzeit {Zeit} ({Marke}), angehalten", optionen.Instanz, name, marke.Zeitpunkt, marke.Id);
    }

    /// <summary>
    /// Zu einer Sprungmarke springen (FK-14 A3): Wartung, Datenbank aus der Vorlage kopieren, Spielzeit auf die Marke (angehalten), neuer Weltstand.
    /// </summary>
    public async Task SpringenAsync(string markeId, CancellationToken abbruch = default)
    {
        var marke = Drehbuch.Marke(markeId) ?? throw new FachlicherFehler("MARKE_UNBEKANNT", $"Die Sprungmarke „{markeId}“ gibt es nicht.");
        await sprung.WaitAsync(abbruch);
        uhr.WartungSetzen(true);
        try
        {
            var vorlage = marke.Vorlage(optionen.Vorlagen);
            if (!await datenbanken.VorhandenAsync(vorlage, abbruch))
            {
                throw new FachlicherFehler("VORLAGE_FEHLT", $"Die Vorlage „{vorlage}“ fehlt. Bitte die Vorlagen bauen: werkzeuge/instanzen.ps1 vorlagen");
            }

            await Task.Delay(300, abbruch); // laufende Anfragen ausklingen lassen
            await dienste.GetRequiredService<Podium.GameManager>().AlleVerwerfenAsync();
            await datenbanken.LoeschenAsync(datenbanken.Datenbank, abbruch);
            await VorlageKopierenAsync(marke, datenbanken.Datenbank, abbruch);
            Marke = marke.Id;
            LetzterFehler = null;
            uhr.NeuerWeltstand(marke.Zeitpunkt);
            log.LogInformation("Instanz {Instanz} zu {Marke} gesprungen", optionen.Instanz, marke.Id);
        }
        catch (Exception e) when (e is not FachlicherFehler)
        {
            LetzterFehler = e.Message;
            log.LogError(e, "Sprung zu {Marke} gescheitert", markeId);
            throw;
        }
        finally
        {
            uhr.WartungSetzen(false);
            sprung.Release();
        }
    }

    public void DrehbuchSetzen(bool an)
    {
        optionen.Drehbuch = an;
        uhr.TempoSetzen(uhr.Tempo); // Leiste aktualisieren
    }

    public void TeilnehmerSteuernSetzen(bool erlaubt)
    {
        optionen.TeilnehmerSteuern = erlaubt;
        uhr.TempoSetzen(uhr.Tempo);
    }

    private Task VorlageKopierenAsync(Sprungmarke marke, string ziel, CancellationToken abbruch) =>
        datenbanken.KopierenAsync(marke.Vorlage(optionen.Vorlagen), ziel, $"{Schulungsdatenbanken.Instanzkennung}; instanz={optionen.Instanz}; marke={marke.Id}", abbruch);

    /// <summary>Eine Szene des Drehbuchs über die echten Dienste ausführen; liefert das Protokoll.</summary>
    public static async Task<string> SzeneAsync(IServiceProvider dienste, Szene szene, CancellationToken abbruch = default) =>
        szene.IstAlltag
            ? await Startdaten.Alltag.HeuteAsync(dienste, abbruch, vorfuehrung: true)
            : await Startdaten.Schulwoche.TagAsync(dienste, szene.Tag);
}

/// <summary>
/// Drehbuch nach Spielzeit (FK-14 A4): Szenen, deren Zeitpunkt die Spielzeit überschreitet, laufen automatisch; außerdem entsteht an jedem
/// Schultag um 7:00 der Alltag. Nur bei eingeschaltetem Drehbuch; nach Sprüngen beginnt die Prüfung beim neuen Zeitpunkt.
/// </summary>
public sealed class Drehbuchtakt(IServiceProvider dienste, Schulungsbetrieb betrieb, ILogger<Drehbuchtakt> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        var uhr = betrieb.Uhr;
        var letzte = uhr.GetUtcNow();
        var weltstand = uhr.Weltstand;
        using var takt = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await takt.WaitForNextTickAsync(abbruch))
        {
            if (uhr.Wartung)
            {
                continue;
            }

            var jetzt = uhr.GetUtcNow();
            if (uhr.Weltstand != weltstand || jetzt < letzte)
            {
                (letzte, weltstand) = (jetzt, uhr.Weltstand);
                continue;
            }

            if (jetzt == letzte || !betrieb.Optionen.Drehbuch)
            {
                letzte = jetzt;
                continue;
            }

            foreach (var szene in Faellig(letzte, jetzt))
            {
                try
                {
                    var protokoll = await Schulungsbetrieb.SzeneAsync(dienste, szene, abbruch);
                    log.LogInformation("Drehbuch {Zeit:ddd HH:mm} {Titel}:\n{Protokoll}", Schulzeit.Lokal(szene.Zeitpunkt), szene.Titel, protokoll);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogWarning(e, "Szene {Tag} gescheitert", szene.Tag);
                }

                if (uhr.Weltstand != weltstand)
                {
                    break;
                }
            }

            letzte = jetzt;
        }
    }

    /// <summary>Szenen in (von, bis]; dazu der Alltag jedes Tages, dessen 7:00 überschritten wurde (auch nach der Vorführungswoche).</summary>
    public static IEnumerable<Szene> Faellig(DateTimeOffset von, DateTimeOffset bis)
    {
        var szenen = Drehbuch.Zwischen(von, bis).ToList();
        for (var tag = DateOnly.FromDateTime(Schulzeit.Lokal(von)); tag <= DateOnly.FromDateTime(Schulzeit.Lokal(bis)); tag = tag.AddDays(1))
        {
            var zeitpunkt = Schulzeit.AlsUtc(tag, Drehbuch.Alltagszeit);
            if (zeitpunkt > von && zeitpunkt <= bis && !szenen.Any(s => s.IstAlltag && s.Zeitpunkt == zeitpunkt))
            {
                szenen.Add(new Szene(zeitpunkt, Drehbuch.Alltag, $"Alltag am {tag:dd.MM.}"));
            }
        }

        return szenen.OrderBy(s => s.Zeitpunkt);
    }
}
