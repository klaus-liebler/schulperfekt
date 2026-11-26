using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;

namespace SchulPerfekt.Domain.Aufgaben;

public enum Aufgabenstatus
{
    Offen,
    [Description("in Bearbeitung")]
    InBearbeitung,
    Erledigt,
    [Description("automatisch geschlossen")]
    AutomatischGeschlossen,
    Eskaliert,
}

/// <summary>
/// Aufgabe im Korb einer Gruppe (FK-09). Entsteht einmal je Anlass (eindeutiger <see cref="Schluessel"/>), schließt sich selbst,
/// wenn die Prüfbedingung entfällt, und eskaliert nach Frist. Der Status ergibt sich aus den Statuswechseln (Ereignisse).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Aufgabe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>Aufgabenregel (fest programmiert in Phase 0–1), z. B. „UnerklaertesFehlen“.</summary>
    public string Regel { get; set; } = string.Empty;

    /// <summary>Schlüssel gegen Doppelanlage, z. B. „Nachfrage:2027-09-14:Person-…“.</summary>
    public string Schluessel { get; set; } = string.Empty;

    public string Bezugsart { get; set; } = string.Empty;

    public Guid BezugId { get; set; }

    /// <summary>Korb: Rolle plus Bereich (Klassenleitung 7b = Rolle Klassenleitung, Bereich Lerngruppe 7b).</summary>
    public Rolle KorbRolle { get; set; }

    public Guid? KorbBereichId { get; set; }

    /// <summary>Persönlicher Korb.</summary>
    public Guid? KorbPersonId { get; set; }

    /// <summary>Titel ohne mehr Personendaten, als der Korb sehen darf (R4).</summary>
    public string Titel { get; set; } = string.Empty;

    public DateTimeOffset Faelligkeit { get; set; }

    public DateTimeOffset? EskalationAb { get; set; }

    public string Sprungziel { get; set; } = string.Empty;

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Aufgabenstatuswechsel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AufgabeId { get; set; }

    public Aufgabenstatus Status { get; set; }

    public Guid? BearbeitendePersonId { get; set; }

    public Guid VorgangId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}

/// <summary>Abwesenheitsvertretung für Körbe und persönliche Aufgaben (UC-2003, R3).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId))]
public class Abwesenheitsvertretung : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Guid VertretungPersonId { get; set; }
}

/// <summary>Lauf des Zeitplaners mit Laufprotokoll (FA-2003).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Zeitplanerlauf
{
    public Guid Id { get; set; } = Ids.Neu();

    public string Art { get; set; } = string.Empty;

    public DateTimeOffset Start { get; set; }

    public DateTimeOffset? Ende { get; set; }

    public bool Erfolgreich { get; set; }

    public int Anzahl { get; set; }

    public string? Fehler { get; set; }
}
