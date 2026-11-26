using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Kommunikation;

/// <summary>Geheime Adresse der öffentlichen Feeds einer Schule (FA-3001), widerrufbar wie Monitoradressen.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Feedzugang
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>SHA-256 der Adresse; die Adresse selbst ist nur beim Anlegen sichtbar.</summary>
    public string Pruefwert { get; set; } = string.Empty;

    public DateTimeOffset Erstellt { get; set; }

    public DateTimeOffset? Widerrufen { get; set; }
}

/// <summary>Neuigkeit für Website und Feed (FA-3001); ohne Personendaten, Fotos nur nach Einwilligungsprüfung (FA-3004, noch offen).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Neuigkeit
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset Veroeffentlicht { get; set; }

    public Guid ErstelltVonId { get; set; }

    public DateTimeOffset? Zurueckgezogen { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Infoabend bzw. Tag der offenen Tür für künftige Familien (FA-3002) mit Plätzen und öffentlicher Anmeldung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Infoveranstaltung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public DateTimeOffset Beginn { get; set; }

    public string Ort { get; set; } = string.Empty;

    public int Plaetze { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Anmeldung einer Familie zum Infoabend; Daten nur für diesen Zweck, Löschung nach der Schulanmeldung ⚑.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Infoanmeldung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid InfoveranstaltungId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public int Personen { get; set; } = 1;

    public DateTimeOffset Zeitpunkt { get; set; }
}
