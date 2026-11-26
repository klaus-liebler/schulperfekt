using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Organisation;

public enum Konzeptart
{
    Schulprogramm,
    Medienkonzept,
    [Description("Förderkonzept")]
    Foerderkonzept,
    Fahrtenkonzept,
    [Description("Ganztagskonzept")]
    Ganztagskonzept,
    Sonstiges,
}

/// <summary>Schulprogramm oder Konzept (FA-2901) mit Wiedervorlage; der Inhalt liegt in Versionen.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Konzept
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Konzeptart Art { get; set; }

    public string Titel { get; set; } = string.Empty;

    public DateOnly Wiedervorlage { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Fassung eines Konzepts: Entwurf, bis ein Gremium sie beschließt; beschlossene Fassungen ändern sich nie (neue Fassung statt Änderung).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Planstand)]
public class Konzeptfassung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KonzeptId { get; set; }

    public int Nummer { get; set; }

    public string Inhalt { get; set; } = string.Empty;

    public DateTimeOffset Erstellt { get; set; }

    public Guid ErstelltVonId { get; set; }

    /// <summary>Gremium und Datum des Beschlusses („Schulkonferenz“); null = Entwurf.</summary>
    public string? BeschlossenDurch { get; set; }

    public DateOnly? BeschlossenAm { get; set; }
}

/// <summary>Fortbildungsbedarf der Schule mit Priorität und Budget (FA-2903); Teilnahmen kommen aus den Fortbildungsanträgen.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Fortbildungsbedarf
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public int Schuljahr { get; set; }

    public string Thema { get; set; } = string.Empty;

    /// <summary>1 = hoch, 3 = niedrig.</summary>
    public int Prioritaet { get; set; } = 2;

    public decimal Budget { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Zurückgezogen (Fehleingabe), mit Grund; der Eintrag bleibt zur Nachvollziehbarkeit erhalten (Korrekturregel).</summary>
    public DateTimeOffset? StorniertUm { get; set; }

    public string? Stornogrund { get; set; }
}
