using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Mandanten;

/// <summary>Eine Schule (Mandant) der Installation (FK-00 „Mandantenmodell“). Name und Anschrift sind versioniert (<see cref="Schulangaben"/>).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schule
{
    public Guid Id { get; set; } = Ids.Neu();

    /// <summary>Amtliche Schulnummer (Landesprofil).</summary>
    public string Schulnummer { get; set; } = string.Empty;

    /// <summary>Kürzel des Landesprofils, z. B. „nrw“ oder „bw“.</summary>
    public string Landesprofil { get; set; } = "nrw";

    /// <summary>Schulform-Schlüssel aus dem Landesprofil, z. B. „GS“.</summary>
    public string Schulform { get; set; } = string.Empty;

    /// <summary>Ausführungskontext dieser Schule: Echtbetrieb oder Übung (Übungsschule, FK-11).</summary>
    public Ausfuehrungskontext Kontext { get; set; }
}

/// <summary>Briefkopfdaten der Schule, versioniert (FK-09 R7: Nachdrucke zeigen die damalige Leitung und Anschrift).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SchuleId))]
public class Schulangaben : BitemporaleVersion
{
    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Strasse { get; set; } = string.Empty;

    public string Postleitzahl { get; set; } = string.Empty;

    public string Ort { get; set; } = string.Empty;

    public string Telefon { get; set; } = string.Empty;

    public string Mail { get; set; } = string.Empty;

    /// <summary>Name der Schulleitung für den Briefkopf (Anzeigetext, die Rolle selbst steht in der Rollenvergabe).</summary>
    public string Schulleitung { get; set; } = string.Empty;
}

/// <summary>Gebäude bzw. Teilstandort einer Schule.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Standort
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// Schulregel: Wert einer Regel innerhalb des Rahmens, den das Landesprofil lässt (FK-00 R16). Bitemporal, damit Begründungen die
/// Gültigkeit nennen können (R17: „Schulregel ‚Nachfrage ab Stunde 2‘, gültig seit 01.08.2027“).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SchuleId), nameof(Schluessel))]
public class Schulregel : BitemporaleVersion
{
    public Guid SchuleId { get; set; }

    /// <summary>Schlüssel der Regel aus dem Landesprofil, z. B. „Nachfrage.Schwelle“.</summary>
    public string Schluessel { get; set; } = string.Empty;

    public string Wert { get; set; } = string.Empty;
}
