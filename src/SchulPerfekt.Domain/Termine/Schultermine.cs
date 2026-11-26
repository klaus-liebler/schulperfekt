using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Termine;

public enum Terminzielgruppe
{
    [Description("ganze Schule")]
    Alle,
    Kollegium,
    Eltern,
    [Description("Schülerinnen und Schüler")]
    Schueler,
    [Description("eine Klasse")]
    Lerngruppe,
}

/// <summary>
/// Termin im Schulterminkalender (UC-901, FA-901): Zielgruppe, Tag(e), optional Uhrzeit und Ort. Konflikte (unterrichtsfreie Tage, Klassenarbeiten,
/// Veranstaltungen, andere Termine derselben Zielgruppe) werden beim Anlegen genannt, nicht verboten.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schultermin
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public DateOnly Tag { get; set; }

    public DateOnly? BisTag { get; set; }

    public TimeOnly? Beginn { get; set; }

    public TimeOnly? Ende { get; set; }

    public string? Ort { get; set; }

    public Terminzielgruppe Zielgruppe { get; set; }

    public Guid? LerngruppeId { get; set; }

    /// <summary>Auch auf öffentlichen Monitoren und im öffentlichen Kalender.</summary>
    public bool Oeffentlich { get; set; }

    public Guid ErstelltVonId { get; set; }
}

public enum Sitzungsart
{
    Lehrerkonferenz,
    Schulkonferenz,
    Schulpflegschaft,
    Klassenpflegschaft,
    Fachkonferenz,
    [Description("Dienstbesprechung")]
    Dienstbesprechung,
}

/// <summary>
/// Konferenz bzw. Gremiensitzung (UC-902, FA-902, FA-3307): Einladung mit Frist, Tagesordnung, Anwesenheit, Protokoll und Beschlüsse.
/// Teilnehmende ergeben sich aus der Art (Kollegium) bzw. dem Gremium (Amtsinhaber) und werden mit der Einladung festgehalten.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Sitzung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Sitzungsart Art { get; set; }

    public Guid? GremiumId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public DateTimeOffset Beginn { get; set; }

    public string Ort { get; set; } = string.Empty;

    public DateOnly? EingeladenAm { get; set; }

    public string? Protokoll { get; set; }

    public DateOnly? AbgeschlossenAm { get; set; }

    public Guid LeitungId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Tagesordnungspunkt
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SitzungId { get; set; }

    public int Nummer { get; set; }

    public string Titel { get; set; } = string.Empty;
}

public enum Sitzungsanwesenheit
{
    [Description("eingeladen")]
    Eingeladen,
    [Description("anwesend")]
    Anwesend,
    [Description("entschuldigt")]
    Entschuldigt,
    [Description("fehlt")]
    Fehlt,
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Sitzungsteilnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SitzungId { get; set; }

    public Guid PersonId { get; set; }

    public bool Stimmberechtigt { get; set; } = true;

    public Sitzungsanwesenheit Status { get; set; }
}

/// <summary>Beschluss mit Abstimmungsergebnis; optional mit Umsetzung durch eine Person bis zu einer Frist (Aufgabe, Beschlussverfolgung).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Beschluss
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SitzungId { get; set; }

    public Guid? TagesordnungspunktId { get; set; }

    public string Text { get; set; } = string.Empty;

    public int Ja { get; set; }

    public int Nein { get; set; }

    public int Enthaltungen { get; set; }

    public Guid? UmsetzungDurchId { get; set; }

    public DateOnly? UmsetzungBis { get; set; }

    public DateOnly? UmgesetztAm { get; set; }
}
