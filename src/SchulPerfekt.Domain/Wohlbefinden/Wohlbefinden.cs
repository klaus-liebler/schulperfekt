using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Wohlbefinden;

// Modul 24, schlanke erste Version: anonyme Stimmungsabfrage je Klasse (FA-2403) und anonymer Kummerkasten (FA-2401).
// Anonymität ist Teil des Datenmodells: Antworten und Meldungen tragen keine Person, kein Konto, kein Gerät und keine Uhrzeit;
// ihre Kennungen sind zufällig (nicht zeitlich geordnet), damit sich Teilnahme und Antwort nicht über die Reihenfolge verbinden lassen.

public enum Stimmung
{
    [Description("gut")]
    Gut = 1,
    [Description("es geht")]
    Mittel = 2,
    [Description("nicht gut")]
    Schlecht = 3,
}

/// <summary>Kurze anonyme Stimmungsabfrage in einer Klasse (FA-2403), angelegt von der Klassenleitung, offen von <see cref="Beginn"/> bis <see cref="Ende"/>.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Stimmungsabfrage
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid LerngruppeId { get; set; }

    public string Frage { get; set; } = string.Empty;

    public DateOnly Beginn { get; set; }

    public DateOnly Ende { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Eine anonyme Antwort: nur Abfrage, Stimmung und Tag – ohne Person (FA-2403).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Stimmungsantwort
{
    /// <summary>Zufällige Kennung (nicht zeitlich geordnet).</summary>
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid StimmungsabfrageId { get; set; }

    public Stimmung Stimmung { get; set; }

    public DateOnly Tag { get; set; }
}

/// <summary>Dass eine Person an der Abfrage teilgenommen hat (verhindert doppelte Antworten) – ohne Verweis auf die Antwort.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Stimmungsteilnahme
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid StimmungsabfrageId { get; set; }

    public Guid PersonId { get; set; }
}

public enum Kummerart
{
    [Description("Streit oder Mobbing")]
    StreitMobbing,
    [Description("Sorge um ein anderes Kind")]
    SorgeUmAndere,
    [Description("Zuhause")]
    Zuhause,
    [Description("Sonstiges")]
    Sonstiges,
}

/// <summary>
/// Anonyme Meldung an das Beratungsteam (Schulsozialarbeit, Vertrauenslehrkraft; FA-2401): verschlüsselter Text, Art, Tag. Rückkanal nur über den
/// Fallcode, den das Kind beim Absenden sieht; gespeichert ist nur sein Prüfwert. Lesen dürfen ausschließlich Personen mit der Rolle Beratungsteam.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Kummermeldung
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid SchuleId { get; set; }

    public Kummerart Art { get; set; }

    public byte[] Text { get; set; } = [];

    public DateOnly Tag { get; set; }

    public string FallcodePruefwert { get; set; } = string.Empty;

    public DateOnly? GelesenAm { get; set; }

    /// <summary>Antwort des Beratungsteams (verschlüsselt), abrufbar mit dem Fallcode.</summary>
    public byte[]? Antwort { get; set; }

    public DateOnly? BeantwortetAm { get; set; }

    /// <summary>Von Eltern statt von einem Kind (nur die Rolle, keine Person).</summary>
    public bool VonEltern { get; set; }
}
