namespace SchulPerfekt.Application.Kern;

/// <summary>
/// Steuerbare Uhr für Schulungsbetrieb und Vorführungen (FK-14): Spielzeit = Anker + (Realzeit − Realanker) × Tempo. Tempo 0 hält die Zeit an,
/// 0,1 ist Zeitlupe, 60 Zeitraffer. Nur <see cref="GetUtcNow"/> folgt der Spielzeit; Zeitstempel für Messungen (<see cref="TimeProvider.GetTimestamp"/>)
/// und Zeitgeber bleiben Realzeit (FK-14 R6: Echtzeitverbindungen, Wartezeiten und Abrufintervalle laufen in echter Zeit weiter).
/// </summary>
public sealed class Spielzeit : TimeProvider
{
    public const double MinTempo = 0.01, MaxTempo = 100;

    private readonly Lock sperre = new();
    private readonly TimeProvider echt;
    private DateTimeOffset ankerEcht, ankerSpiel;
    private double tempo, letztesTempo = 1;

    public Spielzeit(DateTimeOffset start, double tempo = 1, TimeProvider? echt = null)
    {
        this.echt = echt ?? System;
        ankerEcht = this.echt.GetUtcNow();
        ankerSpiel = start;
        this.tempo = Begrenzt(tempo);
    }

    /// <summary>Wird nach jeder Änderung von Zeitpunkt, Tempo oder Weltstand ausgelöst (Spielzeitleiste, Zeitplaner).</summary>
    public event Action? Geaendert;

    public override DateTimeOffset GetUtcNow()
    {
        lock (sperre)
        {
            return Berechnet(echt.GetUtcNow());
        }
    }

    /// <summary>Aktuelles Tempo; 0 = angehalten.</summary>
    public double Tempo
    {
        get
        {
            lock (sperre)
            {
                return tempo;
            }
        }
    }

    public bool Angehalten => Tempo == 0;

    /// <summary>Tempo, mit dem „Weiter“ fortsetzt.</summary>
    public double LetztesTempo
    {
        get
        {
            lock (sperre)
            {
                return letztesTempo;
            }
        }
    }

    /// <summary>Steigt bei jedem Sprung (FK-14 A3); geöffnete Seiten laden dann neu.</summary>
    public long Weltstand { get; private set; }

    /// <summary>Während eines Sprungs: Anfragen und Zeitplaner warten (FK-14 A3 Schritt 1).</summary>
    public bool Wartung { get; private set; }

    /// <summary>Tempo setzen (0 hält an); der aktuelle Spielzeitpunkt bleibt erhalten.</summary>
    public void TempoSetzen(double neu)
    {
        lock (sperre)
        {
            Neuverankern();
            tempo = Begrenzt(neu);
            if (tempo > 0)
            {
                letztesTempo = tempo;
            }
        }

        Geaendert?.Invoke();
    }

    public void Anhalten() => TempoSetzen(0);

    public void Weiter() => TempoSetzen(LetztesTempo);

    /// <summary>
    /// Spielzeit vorwärts stellen (FK-14 R3); zurück geht es nur mit einem Sprung, weil sonst Vorgänge in der Zukunft lägen.
    /// </summary>
    public void Vorstellen(DateTimeOffset zeitpunkt)
    {
        if (zeitpunkt < GetUtcNow())
        {
            throw new Domain.Gemeinsam.FachlicherFehler("SPIELZEIT_ZURUECK",
                "Die Spielzeit lässt sich nur vorwärts stellen. Für einen früheren Zeitpunkt bitte zu einer Sprungmarke springen – dann passt auch der Datenstand.");
        }

        Stellen(zeitpunkt);
    }

    /// <summary>Spielzeit ohne Prüfung stellen (Sprung, Vorlagenbau, Vorführung „Schulwoche“); Tempo bleibt.</summary>
    public void Stellen(DateTimeOffset zeitpunkt)
    {
        lock (sperre)
        {
            ankerEcht = echt.GetUtcNow();
            ankerSpiel = zeitpunkt;
        }

        Geaendert?.Invoke();
    }

    /// <summary>Wartung für die Dauer eines Sprungs.</summary>
    public void WartungSetzen(bool an)
    {
        Wartung = an;
        Geaendert?.Invoke();
    }

    /// <summary>Nach einem Sprung: neuer Weltstand, Spielzeit auf der Marke, angehalten (FK-14 A3 Schritt 3).</summary>
    public void NeuerWeltstand(DateTimeOffset zeitpunkt)
    {
        lock (sperre)
        {
            ankerEcht = echt.GetUtcNow();
            ankerSpiel = zeitpunkt;
            if (tempo > 0)
            {
                letztesTempo = tempo;
            }

            tempo = 0;
            Weltstand++;
        }

        Vorgaenge.UhrZuruecksetzen(this);
        Geaendert?.Invoke();
    }

    private DateTimeOffset Berechnet(DateTimeOffset jetztEcht) =>
        tempo == 0 ? ankerSpiel : ankerSpiel + TimeSpan.FromTicks((long)((jetztEcht - ankerEcht).Ticks * tempo));

    private void Neuverankern()
    {
        var jetztEcht = echt.GetUtcNow();
        ankerSpiel = Berechnet(jetztEcht);
        ankerEcht = jetztEcht;
    }

    private static double Begrenzt(double t) => t <= 0 || double.IsNaN(t) ? 0 : Math.Clamp(t, MinTempo, MaxTempo);
}

/// <summary>Die echte Uhr für Realzeit-Ausnahmen (FK-14 R6): Tokens für fremde Systeme (Jitsi, LTI, VAPID), Countdowns, Anmeldesitzungen.</summary>
public static class Realzeit
{
    public static DateTimeOffset Jetzt => TimeProvider.System.GetUtcNow();
}
