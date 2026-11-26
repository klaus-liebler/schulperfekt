using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Notfall;

/// <summary>Anlass eines Hilferufs (FK-16).</summary>
public enum Hilferufart
{
    [Description("Unterstützung im Raum")]
    Unterstuetzung,

    [Description("Medizinischer Notfall")]
    MedizinischerNotfall,
}

/// <summary>
/// Hilferuf aus der Schnellauswahl (FK-16, FA-1223 ff.): eine Lehrkraft braucht Unterstützung im Raum oder ein medizinischer Notfall – an die
/// zuständigen Personen (Schulleitung, Krisenteam, bei Medizin die Ersthelfer) als Push und Leiste in der Verwaltung; wer kommt, übernimmt.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Hilferuf
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Hilferufart Art { get; set; }

    /// <summary>Wo: Raum oder Ort in Worten („2b, Raum 104“, „Schulhof am Klettergerüst“).</summary>
    public string Ort { get; set; } = string.Empty;

    /// <summary>Kurz, was los ist (ohne Diagnose).</summary>
    public string? Anlass { get; set; }

    public DateTimeOffset AusgeloestUm { get; set; }

    public Guid AusgeloestVonId { get; set; }

    /// <summary>Wer sich gemeldet hat („Ich komme“).</summary>
    public Guid? UebernommenVonId { get; set; }

    public DateTimeOffset? UebernommenUm { get; set; }

    public DateTimeOffset? ErledigtUm { get; set; }

    public Guid VorgangId { get; set; }
}
