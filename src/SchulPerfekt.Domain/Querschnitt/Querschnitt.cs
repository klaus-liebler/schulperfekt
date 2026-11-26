using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Querschnitt;

/// <summary>Protokolleintrag eines KI-Aufrufs (FK-10): Prüfwert der Eingabe, nicht die Eingabe selbst (R8).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class KiAufruf
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Funktion { get; set; } = string.Empty;

    public string Anbieter { get; set; } = string.Empty;

    public string Modell { get; set; } = string.Empty;

    public DateTimeOffset Zeitpunkt { get; set; }

    public string EingabePruefwert { get; set; } = string.Empty;

    /// <summary>„geprüft“, „Prüfung fehlgeschlagen“, „Fallback“, „aus“.</summary>
    public string Ergebnis { get; set; } = string.Empty;

    public decimal KostenEuro { get; set; }

    public Guid? KontoId { get; set; }
}

public enum Tourstatus
{
    Begonnen,
    Abgeschlossen,
    Uebersprungen,
}

/// <summary>Lernstand je Person und Tour (FK-11), gehört der Person.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Lernstand
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonId { get; set; }

    public string TourId { get; set; } = string.Empty;

    public Tourstatus Status { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}

/// <summary>„Hier komme ich nicht weiter“ – Seite, Tourschritt, Rolle, ohne Seiteninhalte (FA-3216).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Rueckmeldung
{
    public Guid Id { get; set; } = Ids.Neu();

    public string Seite { get; set; } = string.Empty;

    public string? TourId { get; set; }

    public int? Tourschritt { get; set; }

    public string Rolle { get; set; } = string.Empty;

    public int? Daumen { get; set; }

    public string? Text { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}

/// <summary>Verknüpfung echtes Konto ↔ Übungsidentität in der Übungsschule (FK-11 R13).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Uebungsidentitaet
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KontoId { get; set; }

    public Guid UebungsPersonId { get; set; }
}

/// <summary>Persönliches, widerrufbares Kalenderabo (UC-307): nur der Prüfwert des Tokens wird gespeichert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Kalenderabo
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonId { get; set; }

    public Guid SchuleId { get; set; }

    public string Pruefwert { get; set; } = string.Empty;

    public DateTimeOffset ErstelltAm { get; set; }

    public DateTimeOffset? WiderrufenAm { get; set; }
}

/// <summary>
/// Von der Schulleitung zugewiesene Tour (FA-3215): gilt für alle Personen mit einer Rolle der Tour, mit Frist. Der Fortschritt wird nur
/// zusammengefasst gezeigt (ab Mindestgröße), der Einzelstand gehört der Person.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Tourzuweisung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string TourId { get; set; } = string.Empty;

    public DateOnly ZugewiesenAm { get; set; }

    public DateOnly Frist { get; set; }

    public DateOnly? AufgehobenAm { get; set; }
}
