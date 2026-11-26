using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Personal;

/// <summary>Gefährdungsbeurteilung für einen Raum oder eine Tätigkeit mit Wiederholungsfrist (FA-2803).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Gefaehrdungsbeurteilung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>Was beurteilt wurde („Werkraum“, „Sportunterricht in der Halle“, „Chemie-Sammlung“).</summary>
    public string Gegenstand { get; set; } = string.Empty;

    public DateOnly Durchgefuehrt { get; set; }

    public DateOnly NaechsteBis { get; set; }

    public string? Ergebnis { get; set; }

    public Guid ErfasstVonId { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Zurückgezogen (Fehleingabe), mit Grund; der Eintrag bleibt zur Nachvollziehbarkeit erhalten (Korrekturregel).</summary>
    public DateTimeOffset? StorniertUm { get; set; }

    public string? Stornogrund { get; set; }
}

/// <summary>Maßnahme aus einer Gefährdungsbeurteilung; wird als Aufgabe verfolgt.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Arbeitsschutzmassnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid BeurteilungId { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateOnly Frist { get; set; }

    public DateOnly? ErledigtAm { get; set; }
}

/// <summary>Unterweisung (z. B. Brandschutz, Erste Hilfe, Gefahrstoffe) mit Teilnehmenden (FA-2803).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Unterweisung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Thema { get; set; } = string.Empty;

    public DateOnly Datum { get; set; }

    /// <summary>Wiederholung nach Monaten (jährlich = 12).</summary>
    public int WiederholungMonate { get; set; } = 12;

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Unterweisungsteilnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid UnterweisungId { get; set; }

    public Guid PersonId { get; set; }

    /// <summary>Zurückgezogen (Fehleingabe), mit Grund; der Eintrag bleibt zur Nachvollziehbarkeit erhalten (Korrekturregel).</summary>
    public DateTimeOffset? StorniertUm { get; set; }

    public string? Stornogrund { get; set; }
}

public enum Ausbildungsart
{
    [Description("Vorbereitungsdienst (Lehramtsanwärter/in)")]
    Vorbereitungsdienst,
    [Description("Praxissemester")]
    Praxissemester,
    [Description("Praktikum")]
    Praktikum,
}

/// <summary>Ausbildung an der Schule (FA-2804): wer, welche Art, Ausbildungslehrkraft, Seminar, Zeitraum.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Ausbildung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public Ausbildungsart Art { get; set; }

    public Guid AusbildungslehrkraftId { get; set; }

    /// <summary>Seminar bzw. Hochschule in Worten (ZfsL, Universität).</summary>
    public string? Seminar { get; set; }

    public DateOnly Von { get; set; }

    public DateOnly Bis { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Unterrichtsbesuch im Rahmen der Ausbildung (Seminar, Ausbildungslehrkraft) mit Termin.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Unterrichtsbesuch
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AusbildungId { get; set; }

    public DateOnly Datum { get; set; }

    public int Stunde { get; set; }

    public string Fach { get; set; } = string.Empty;

    public string? Besuchende { get; set; }

    public string? Bemerkung { get; set; }

    /// <summary>Zurückgezogen (Fehleingabe), mit Grund; der Eintrag bleibt zur Nachvollziehbarkeit erhalten (Korrekturregel).</summary>
    public DateTimeOffset? StorniertUm { get; set; }

    public string? Stornogrund { get; set; }
}
