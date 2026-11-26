using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Sport;

public enum Sportnachweisart
{
    [Description("Seepferdchen")]
    Seepferdchen,
    [Description("Schwimmabzeichen Bronze")]
    SchwimmBronze,
    [Description("Schwimmabzeichen Silber")]
    SchwimmSilber,
    [Description("Schwimmabzeichen Gold")]
    SchwimmGold,
    [Description("schwimmfähig (Feststellung der Lehrkraft)")]
    Schwimmfaehig,
    [Description("Sportabzeichen")]
    Sportabzeichen,
}

/// <summary>Disziplinen des Sportfests (gleiche Namen wie in den Fachregeln).</summary>
public enum Sportdisziplin
{
    [Description("Sprint 50 m (s)")]
    Sprint50,
    [Description("Weitsprung (m)")]
    Weitsprung,
    [Description("Wurf 80 g (m)")]
    Wurf80,
}

/// <summary>Sport- oder Schwimmnachweis eines Kindes mit Datum (FA-2702); „schwimmfähig“ wirkt auf Fahrten und Schwimmunterricht.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Sportnachweis
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public Sportnachweisart Art { get; set; }

    public DateOnly Datum { get; set; }

    public Guid ErfasstVonId { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Zurückgezogen (Fehleingabe), mit Grund; der Eintrag bleibt zur Nachvollziehbarkeit erhalten (Korrekturregel).</summary>
    public DateTimeOffset? StorniertUm { get; set; }

    public string? Stornogrund { get; set; }
}

/// <summary>Sportfest bzw. Bundesjugendspiele (FA-2701).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Sportfest
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateOnly Datum { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Gemessener Wert eines Kindes in einer Disziplin; ein neuer Wert ersetzt den alten (letzter zählt).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Sportfestwert
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SportfestId { get; set; }

    public Guid KindId { get; set; }

    public Sportdisziplin Disziplin { get; set; }

    public decimal Wert { get; set; }

    public DateTimeOffset Erfasst { get; set; }

    public Guid ErfasstVonId { get; set; }
}
