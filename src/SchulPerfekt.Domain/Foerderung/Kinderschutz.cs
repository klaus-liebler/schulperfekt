using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Foerderung;

/// <summary>Schritte des Kinderschutzablaufs in fester Reihenfolge (FA-704; NRW nach § 4 KKG und § 42 Abs. 6 SchulG ⚑ prüfen).</summary>
public enum Kinderschutzschritt
{
    [Description("Anhaltspunkte dokumentiert")]
    Anhaltspunkte = 1,
    [Description("Beratung im Team mit der Schulleitung")]
    Teamberatung = 2,
    [Description("Gefährdungseinschätzung mit insoweit erfahrener Fachkraft")]
    Gefaehrdungseinschaetzung = 3,
    [Description("Gespräch mit Eltern und Kind")]
    Elterngespraech = 4,
    [Description("Auf Hilfen hingewirkt")]
    Hilfen = 5,
    [Description("Jugendamt informiert")]
    Jugendamt = 6,
    [Description("Abgeschlossen")]
    Abgeschlossen = 7,
}

public enum Gefaehrdungsstufe
{
    [Description("keine Gefährdung")]
    Keine,
    [Description("Hilfebedarf")]
    Hilfebedarf,
    [Description("Gefährdung")]
    Gefaehrdung,
    [Description("akute Gefährdung")]
    Akut,
}

/// <summary>
/// Kinderschutzvorgang (UC-707, FA-704): strengste Vertraulichkeit – melden dürfen alle Beschäftigten, sehen und fortführen nur Schulleitung und
/// Beratungsteam. Fester Ablauf mit eigenem Protokoll (<see cref="Kinderschutzeintrag"/>); die Fachkraft wird nur mit pseudonymisierten Angaben beteiligt.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Kinderschutzvorgang
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public Kinderschutzschritt Schritt { get; set; } = Kinderschutzschritt.Anhaltspunkte;

    public Gefaehrdungsstufe? Einschaetzung { get; set; }

    /// <summary>Insoweit erfahrene Fachkraft (Stelle, nicht Person), z. B. „Beratungsstelle Lindenbrück“.</summary>
    public string? Fachkraft { get; set; }

    public DateOnly AngelegtAm { get; set; }

    public DateOnly? AbgeschlossenAm { get; set; }
}

/// <summary>Eintrag im Protokoll eines Kinderschutzvorgangs; Text verschlüsselt, nicht änderbar.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Kinderschutzeintrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KinderschutzvorgangId { get; set; }

    public Kinderschutzschritt Schritt { get; set; }

    public byte[] Text { get; set; } = [];

    public Guid AutorId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}
