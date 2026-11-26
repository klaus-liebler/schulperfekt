using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Notfall;

public enum Gesundheitsart
{
    Allergie,
    [Description("chronische Erkrankung")]
    Erkrankung,
    Sonstiges,
}

public enum Schweregrad
{
    Leicht,
    Mittel,
    [Description("lebensbedrohlich")]
    Lebensbedrohlich,
}

/// <summary>
/// Notfallinformation eines Kindes (UC-1201, UC-1213, FA-1215): stabile Identität; die Angaben selbst stehen versioniert und verschlüsselt in
/// <see cref="Notfallinformationsstand"/> (besondere Kategorie, Art. 9 DSGVO, FA-1201).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Notfallinformation
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonId { get; set; }
}

/// <summary>
/// Inhalt einer Notfallinformation, versioniert. Bezeichnung, Handlungsplan und Medikament sind auf Feldebene verschlüsselt (Schlüssel außerhalb
/// der Datenbank, NFA-07); Art, Schweregrad, Aufbewahrungsort und Verfallsdatum bleiben lesbar, damit Erinnerungen ohne Entschlüsselung laufen.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(NotfallinformationId))]
public class Notfallinformationsstand : BitemporaleVersion
{
    public Guid NotfallinformationId { get; set; }

    public Gesundheitsart Art { get; set; }

    public Schweregrad Schweregrad { get; set; }

    /// <summary>verschlüsselt: z. B. „Erdnussallergie“</summary>
    public byte[] Bezeichnung { get; set; } = [];

    /// <summary>verschlüsselt: kurze Handlungsanweisung statt Diagnose (FA-1202), z. B. „Bei Atemnot EpiPen, 112, Eltern“</summary>
    public byte[] Handlungsplan { get; set; } = [];

    /// <summary>verschlüsselt: Notfallmedikament mit Dosierung laut ärztlichem Plan</summary>
    public byte[]? Medikament { get; set; }

    /// <summary>Ranzen, Sekretariat, Sporttasche …</summary>
    public string? Aufbewahrungsort { get; set; }

    public DateOnly? MedikamentVerfall { get; set; }

    public bool AerztlicherPlanLiegtVor { get; set; }
}

/// <summary>Jährliche Bestätigung der Notfallinformationen eines Kindes durch Sorgeberechtigte oder Sekretariat (FA-1202, FA-1219).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Gesundheitsbestaetigung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Lageart
{
    [Description("Räumung")]
    Raeumung,
    [Description("Einschließen (Bedrohung)")]
    Einschliessen,
}

/// <summary>Ein ausgelöster Notfall bzw. eine Übung (UC-1202, UC-1204, UC-1212, FA-1203 ff.). Endet mit Entwarnung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Notfalllage
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Lageart Art { get; set; }

    /// <summary>Übung (FA-1213): gleiche Bedienung, deutlich gekennzeichnet, keine Nachrichten nach außen.</summary>
    public bool Uebung { get; set; }

    public DateTimeOffset Beginn { get; set; }

    public DateTimeOffset? BeendetUm { get; set; }

    /// <summary>Woher die Lage kam: „von Hand“ oder Name der Alarmanlage (FA-1206).</summary>
    public string Quelle { get; set; } = string.Empty;

    public Guid VorgangId { get; set; }

    /// <summary>Nachbericht (Dokument) nach dem Ende.</summary>
    public Guid? BerichtId { get; set; }
}

public enum Lagestatus
{
    [Description("vollzählig")]
    Vollzaehlig,
    [Description("es fehlt jemand")]
    Fehlend,
    [Description("Hilfe nötig")]
    HilfeNoetig,
    [Description("sicher eingeschlossen")]
    Sicher,
}

/// <summary>Gruppen des Lagebilds ohne Lerngruppe: wer gerade keine Stunde hat, der Ganztag und die Beschäftigten.</summary>
public enum Lagesondergruppe
{
    [Description("ohne laufende Stunde")]
    OhneStunde,
    Ganztag,
    [Description("Beschäftigte")]
    Beschaeftigte,
}

/// <summary>Rückmeldung einer Lerngruppe bzw. eines Raums am Sammelplatz oder im Raum (UC-1203, FA-1205). Die jüngste je Gruppe gilt.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Lagerueckmeldung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid NotfalllageId { get; set; }

    /// <summary>Lerngruppe aus der laufenden Stunde; sonst ist <see cref="Sondergruppe"/> gesetzt.</summary>
    public Guid? LerngruppeId { get; set; }

    public Lagesondergruppe? Sondergruppe { get; set; }

    public Guid? RaumId { get; set; }

    public Lagestatus Status { get; set; }

    public int AnzahlPersonen { get; set; }

    public int Verletzte { get; set; }

    public string? Bemerkung { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Namentlich gemeldete fehlende Person zu einer Rückmeldung (FA-1205).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Lagevermisste
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LagerueckmeldungId { get; set; }

    public Guid PersonId { get; set; }
}

/// <summary>
/// Eintrag im Verbandbuch (UC-1208, UC-1215, FA-1210, FA-1221): Erste Hilfe mit Ort, Hergang und Maßnahme. Hergang, Verletzung und Maßnahme sind
/// verschlüsselt (Gesundheitsdaten). Aufbewahrung laut DGUV ⚑ prüfen (hier 5 Jahre).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Verbandbucheintrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>verletzte bzw. erkrankte Person</summary>
    public Guid PersonId { get; set; }

    /// <summary>wer Erste Hilfe geleistet hat</summary>
    public Guid ErsthelferId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public string Ort { get; set; } = string.Empty;

    public byte[] Hergang { get; set; } = [];

    public byte[] Verletzung { get; set; } = [];

    public byte[] Massnahme { get; set; } = [];

    public bool NotfallmedikamentGegeben { get; set; }

    public bool RettungsdienstGerufen { get; set; }

    /// <summary>Ärztliche Behandlung nötig bzw. erfolgt: dann ist eine Unfallanzeige zu erstatten ⚑ prüfen.</summary>
    public bool Arztbesuch { get; set; }

    public DateOnly Aufbewahrungsfrist { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Zurückgezogen bzw. durch eine Berichtigung ersetzt; der Eintrag bleibt zur Nachvollziehbarkeit erhalten.</summary>
    public DateTimeOffset? StorniertUm { get; set; }

    public string? Stornogrund { get; set; }

    /// <summary>Berichtigter Eintrag, der diesen ersetzt.</summary>
    public Guid? BerichtigtDurchId { get; set; }
}

/// <summary>Unfallanzeige an die Unfallkasse (UC-1209, FA-1211), vorausgefüllt aus Stammdaten und Verbandbuch, mit Frist und Übermittlung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Unfallanzeige
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid VerbandbucheintragId { get; set; }

    /// <summary>Anzeige als versiegeltes PDF (Dokument).</summary>
    public Guid DokumentId { get; set; }

    /// <summary>Frist für die Erstattung (Landesprofil, ⚑ prüfen: drei Tage nach Kenntnis).</summary>
    public DateOnly Frist { get; set; }

    public DateTimeOffset? UebermitteltUm { get; set; }

    /// <summary>Weg der Übermittlung, z. B. „Online-Portal der Unfallkasse NRW“ ⚑ prüfen.</summary>
    public string? Uebermittlungsweg { get; set; }

    /// <summary>Aufgehoben, weil der Verbandbucheintrag vor der Übermittlung berichtigt oder zurückgezogen wurde.</summary>
    public DateTimeOffset? AufgehobenUm { get; set; }

    public Guid VorgangId { get; set; }
}
