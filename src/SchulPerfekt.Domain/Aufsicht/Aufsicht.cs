using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Aufsicht;

public enum Meldungsart
{
    [Description("besonderes Vorkommnis")]
    BesonderesVorkommnis,
    [Description("Unterrichtsausfall")]
    Unterrichtsausfall,
    [Description("Personalbedarf")]
    Personalbedarf,
    Sonstiges,
    [Description("amtliche Schulstatistik")]
    AmtlicheStatistik,
}

/// <summary>
/// Meldung der Schule an die Schulaufsicht (UC-1902, FA-1901): Inhalt als versiegeltes Dokument (Schulsiegel), Eingangsbestätigung durch die
/// Aufsicht. Personenbezogene Angaben gehören nicht hinein; die Schule entscheidet, was sie meldet.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Aufsichtsmeldung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Meldungsart Art { get; set; }

    public string Betreff { get; set; } = string.Empty;

    public Guid DokumentId { get; set; }

    public DateTimeOffset GemeldetUm { get; set; }

    public Guid VorgangId { get; set; }

    public DateTimeOffset? EingangBestaetigtUm { get; set; }

    /// <summary>Person der Schulaufsicht, die den Eingang bestätigt hat.</summary>
    public Guid? BestaetigtVonId { get; set; }

    public string? Rueckfrage { get; set; }

    /// <summary>Antwort der Schule auf die Rückfrage, als versiegeltes Dokument (verlässt das System).</summary>
    public Guid? AntwortDokumentId { get; set; }

    public DateTimeOffset? BeantwortetUm { get; set; }
}
