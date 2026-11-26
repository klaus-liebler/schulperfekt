using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Betrieb;

public enum Ausgangskanal
{
    Mail,
    Push,
    Sms,
    Druck,
    Schnittstelle,
}

public enum Ausgangsstatus
{
    /// <summary>Gespeichert, wird nach dem Abschluss der Transaktion vom Hintergrunddienst versendet.</summary>
    Wartend,
    Versendet,
    /// <summary>Im Trockenlauf bzw. in der Übung gesammelt statt versendet (F5).</summary>
    Gesammelt,
    Fehlgeschlagen,
    /// <summary>Vor dem Versand zurückgenommen (z. B. Schuljahreswechsel rückgängig vor dem Stichtag).</summary>
    Zurueckgezogen,
}

/// <summary>
/// Postausgang: die einzige Stelle, über die etwas das System verlässt (FK-00 R10). Nimmt nur signierte Ausgänge an.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Postausgangseintrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid? SchuleId { get; set; }

    public Guid VorgangId { get; set; }

    public Ausfuehrungskontext Kontext { get; set; }

    public Ausgangskanal Kanal { get; set; }

    /// <summary>Empfänger: Person (bevorzugt) oder Adresse (Mail, Nummer, Schnittstelle).</summary>
    public Guid? EmpfaengerPersonId { get; set; }

    public string Adresse { get; set; } = string.Empty;

    public string Betreff { get; set; } = string.Empty;

    public string Inhalt { get; set; } = string.Empty;

    public Guid? DokumentId { get; set; }

    /// <summary>Signatur bzw. Schulsiegel, wenn ein Dokument das System verlässt; Benachrichtigungen zu internen Nachrichten sind unsigniert.</summary>
    public Guid? SignaturId { get; set; }

    public Ausgangsstatus Status { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    /// <summary>Im Trockenlauf: Nummer des Laufs.</summary>
    public Guid? TrockenlaufId { get; set; }
}

/// <summary>Ereignis-Ausgang (FK-00 R8): in derselben Transaktion wie der Vorgang geschrieben, im Hintergrund verteilt.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class AusgehendesEreignis
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid? SchuleId { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Fachliche Ereignisart, z. B. „Schuelerabwesenheit.Gemeldet“.</summary>
    public string Art { get; set; } = string.Empty;

    public string Gegenstandsart { get; set; } = string.Empty;

    public Guid GegenstandId { get; set; }

    public DateOnly? Datum { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Ausfuehrungskontext Kontext { get; set; }
}

/// <summary>Verarbeitung eines Ereignisses durch einen Empfänger (Idempotenz über Ereignis-Id × Empfänger).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Ereignisverarbeitung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid EreignisId { get; set; }

    public string Empfaenger { get; set; } = string.Empty;

    public DateTimeOffset Zeitpunkt { get; set; }

    public bool Erfolgreich { get; set; }

    public string? Fehler { get; set; }
}

public enum Protokollart
{
    Aenderung,
    Lesezugriff,
    Anmeldung,
    [Description("KI-Aufruf")]
    KiAufruf,
}

/// <summary>Protokoll, nur anhängend und verkettet (FK-00 R5, NFA-14). Personen nur pseudonym (Ids, keine Namen).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Protokolleintrag
{
    public long Nummer { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Protokollart Art { get; set; }

    public Guid? SchuleId { get; set; }

    public Guid? VorgangId { get; set; }

    public Guid? KontoId { get; set; }

    public string Gegenstandsart { get; set; } = string.Empty;

    public Guid? GegenstandId { get; set; }

    /// <summary>Beschreibung ohne Klarnamen.</summary>
    public string Text { get; set; } = string.Empty;

    public string VorherigePruefsumme { get; set; } = string.Empty;

    public string Pruefsumme { get; set; } = string.Empty;
}

public enum Sicherungsart
{
    Sicherung,
    [Description("Rücksicherungsprobe")]
    Rueckprobe,
}

/// <summary>
/// Lauf der nächtlichen Sicherung bzw. der Rücksicherungsprobe (NFA-12). Schreiben die Betriebsskripte auf dem Server
/// (<c>deploy/server/werkzeuge</c>) direkt in die Datenbank; die Anwendung zeigt den Stand und meldet Lücken.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Sicherungslauf
{
    public Guid Id { get; set; } = Ids.Neu();

    public Sicherungsart Art { get; set; }

    public DateTimeOffset Beginn { get; set; }

    public DateTimeOffset Ende { get; set; }

    public bool Erfolgreich { get; set; }

    /// <summary>Größe der Sicherungsdatei in Byte (bei der Probe: die geprüfte Datei).</summary>
    public long Groesse { get; set; }

    /// <summary>Dateiname ohne Pfad und Prüfergebnis, z. B. Zahl der Tabellen und Zeilen; keine Personendaten.</summary>
    public string Hinweis { get; set; } = string.Empty;
}
