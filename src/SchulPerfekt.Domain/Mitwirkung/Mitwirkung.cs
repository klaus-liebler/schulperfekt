using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Mitwirkung;

public enum Gremiumart
{
    Klassenpflegschaft,
    Schulpflegschaft,
    Schulkonferenz,
    [Description("Klassenrat bzw. Klassensprecherwahl")]
    Klassenrat,
}

/// <summary>Gremium eines Schuljahres (FA-3301), z. B. Klassenpflegschaft der 2b; bei Klassengremien mit Lerngruppe.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Gremium
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid SchuljahrId { get; set; }

    public Gremiumart Art { get; set; }

    public Guid? LerngruppeId { get; set; }
}

public enum Amt
{
    Vorsitz,
    [Description("Stellvertretung")]
    Stellvertretung,
    Klassensprecher,
    [Description("stellvertretende Klassensprecherin bzw. stellvertretender Klassensprecher")]
    KlassensprecherStellvertretung,
}

/// <summary>Wahl eines Amtes (FA-3303): Präsenzwahl mit Erfassung der Stimmen (digitale geheime Wahl ⚑ später, FA-3304).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Wahl
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid GremiumId { get; set; }

    public Amt Amt { get; set; }

    public DateOnly Datum { get; set; }

    /// <summary>Anwesende Stimmberechtigte laut Liste (für Beschlussfähigkeit und Protokoll).</summary>
    public int Stimmberechtigte { get; set; }

    public int Enthaltungen { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Wahlprotokoll (versiegeltes Dokument).</summary>
    public Guid? ProtokollId { get; set; }

    /// <summary>Ohne Stimmenzählung per Akklamation bestimmt (direkte Zuweisung, Klaus 24.11.2026).</summary>
    public bool Akklamation { get; set; }

    /// <summary>Wann das Ergebnis als Amt übernommen wurde; leer = nur erfasst, noch nicht übernommen.</summary>
    public DateOnly? UebernommenAm { get; set; }
}

/// <summary>Kandidatur mit erfasster Stimmenzahl.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Kandidatur
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid WahlId { get; set; }

    public Guid PersonId { get; set; }

    public int Stimmen { get; set; }

    public bool NimmtAn { get; set; }
}

/// <summary>Amtsinhaber, versioniert (Amtszeit = Schuljahr); daraus leitet sich die Rolle ab (FA-3305), nichts wird von Hand vergeben.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(GremiumId), nameof(Amt))]
public class Amtsinhabe : BitemporaleVersion
{
    public Guid GremiumId { get; set; }

    public Amt Amt { get; set; }

    public Guid PersonId { get; set; }

    public Guid WahlId { get; set; }
}
