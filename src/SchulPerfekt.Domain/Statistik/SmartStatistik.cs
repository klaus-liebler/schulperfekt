using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Statistik;

// SmartStatistics (FK-13, FA-1708 ff., FA-2207 ff.): gespeicherte Statistik-Beschreibungen (normalisiert), Läufe mit Protokoll und
// Grundgesamtheit (für den Differenzschutz), freigegebene KI-Clients und Agentensitzungen, Live-Trigger-Abos.

/// <summary>Gespeicherte Statistik: Beschreibung aus Katalogschlüsseln (Dimensionen und Filter in eigenen Tabellen).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Statistik
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid BesitzerPersonId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string Kennzahl { get; set; } = string.Empty;

    public DateOnly Von { get; set; }

    public DateOnly Bis { get; set; }

    public string Darstellung { get; set; } = "Tabelle";

    /// <summary>Auch für Schulleitung und Kollegium mit Leserecht sichtbar (jeder Lauf wird für die ausführende Person neu geprüft).</summary>
    public bool Geteilt { get; set; }

    /// <summary>Als Kachel auf der Startseite der Besitzerin bzw. des Besitzers.</summary>
    public bool Kachel { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Statistikdimension
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid StatistikId { get; set; }

    public int Reihenfolge { get; set; }

    public string Dimension { get; set; } = string.Empty;
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Statistikfilter
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid StatistikId { get; set; }

    public string Dimension { get; set; } = string.Empty;

    public string Wert { get; set; } = string.Empty;
}

/// <summary>Ein Lauf (Ereignis): wer, welche Kennzahl, Probelauf oder echt, angenommen oder abgelehnt (mit Grund), Metadaten des Ergebnisses.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Statistiklauf
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>Fragende Person; leer bei Live-Triggern (Automatik).</summary>
    public Guid? PersonId { get; set; }

    public Guid? StatistikId { get; set; }

    public string Kennzahl { get; set; } = string.Empty;

    public bool Probelauf { get; set; }

    public bool Abgelehnt { get; set; }

    public string? Grund { get; set; }

    public int Zeilen { get; set; }

    public int Unterdrueckt { get; set; }

    /// <summary>Über einen KI-Agenten (MCP) gestartet.</summary>
    public Guid? AgentensitzungId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Grundgesamtheit eines Laufs als Pseudonyme (nur für den Differenzschutz R9; keine Rückverfolgung ohne die Schule).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Statistiklaufperson
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid StatistiklaufId { get; set; }

    public string Pseudonym { get; set; } = string.Empty;
}

/// <summary>Von der Systemverwaltung freigegebener KI-Client (keine Selbstregistrierung, Entscheidung Klaus 23.11.2026).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Agentenclient
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public DateTimeOffset? GesperrtUm { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Erlaubte Rücksprungadresse eines KI-Clients (OAuth redirect_uri).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Agentenclientadresse
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AgentenclientId { get; set; }

    public string Adresse { get; set; } = string.Empty;
}

/// <summary>Einmaliger Autorisierungscode (OAuth 2.1 mit PKCE); gespeichert wird nur der Prüfwert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Agentencode
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AgentenclientId { get; set; }

    public Guid KontoId { get; set; }

    public Guid SchuleId { get; set; }

    public string CodePruefwert { get; set; } = string.Empty;

    public string Challenge { get; set; } = string.Empty;

    public string Adresse { get; set; } = string.Empty;

    public DateTimeOffset Ablauf { get; set; }

    public DateTimeOffset? EingeloestUm { get; set; }
}

/// <summary>Sitzung eines Agenten im Namen einer Person (Token nur als Prüfwert), widerrufbar.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Agentensitzung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AgentenclientId { get; set; }

    public Guid KontoId { get; set; }

    public Guid SchuleId { get; set; }

    public string TokenPruefwert { get; set; } = string.Empty;

    public DateTimeOffset Beginn { get; set; }

    public DateTimeOffset Ablauf { get; set; }

    public DateTimeOffset? WiderrufenUm { get; set; }

    public DateTimeOffset? LetzteNutzung { get; set; }
}

public enum Abowirkung
{
    /// <summary>Statistik neu berechnen (Kachel, Protokoll).</summary>
    Nachfuehren,

    /// <summary>Schwellwert überschritten → Aufgabe an eine Rolle.</summary>
    Aufgabe,
}

/// <summary>Live-Trigger-Abo (FA-1711): bei einem Ereignis aus dem Katalog die Statistik nachführen bzw. Schwellwert prüfen; läuft erst nach Freigabe.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Statistikabo
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid StatistikId { get; set; }

    public string Ereignisart { get; set; } = string.Empty;

    public Abowirkung Wirkung { get; set; }

    /// <summary>Für „Aufgabe“: Summe der Statistik, ab der eine Aufgabe entsteht.</summary>
    public decimal? Schwellwert { get; set; }

    /// <summary>Für „Aufgabe“: Rolle, deren Korb die Aufgabe bekommt (Name der Rolle).</summary>
    public string? Rolle { get; set; }

    public Guid VorgeschlagenVonPersonId { get; set; }

    public Guid? FreigegebenVonPersonId { get; set; }

    public DateTimeOffset? FreigegebenUm { get; set; }

    public DateTimeOffset? AbgeschaltetUm { get; set; }

    public Guid VorgangId { get; set; }
}
