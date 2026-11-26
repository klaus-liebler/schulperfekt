using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Ganztag;

public enum Heimweg
{
    [Description("wird abgeholt")]
    Abholung,
    [Description("geht allein")]
    Allein,
    Bus,
}

/// <summary>
/// Offene Ganztagsschule (FA-510, UC-509): an welchen Wochentagen ein Kind bis wann bleibt und wie es nach Hause kommt. Versioniert je Kind und
/// Wochentag (1 = Montag … 5 = Freitag). Die Anmeldung selbst ist das Merkmal „ganztag“; die Buchung legt den Wochenplan fest.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(Wochentag))]
public class Ganztagsbuchung : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public int Wochentag { get; set; }

    public TimeOnly Ende { get; set; }

    public Heimweg Heimweg { get; set; }
}

public enum Ganztagsausnahmeart
{
    [Description("fehlt heute im Ganztag")]
    Fehlt,
    [Description("geht heute allein")]
    GehtAllein,
    [Description("wird heute anders abgeholt")]
    AndereAbholzeit,
    [Description("wird heute von jemand anderem abgeholt")]
    AndererAbholer,
}

/// <summary>Ausnahme für einen Tag, von Eltern über die App oder vom Ganztag erfasst („Mia geht heute allein“).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Ganztagsausnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonId { get; set; }

    public DateOnly Tag { get; set; }

    public Ganztagsausnahmeart Art { get; set; }

    public TimeOnly? Uhrzeit { get; set; }

    /// <summary>Bei „anderer Abholer“: wer (muss nicht abholberechtigt sein, gilt nur für diesen Tag).</summary>
    public string? Abholer { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Ganztagsereignisart
{
    Ankunft,
    Abholung,
    [Description("allein gegangen")]
    AlleinGegangen,
}

/// <summary>Anwesenheit im Ganztag: Ankunft und Abgang mit Uhrzeit und – bei Abholung – wer abgeholt hat.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Ganztagsanwesenheit
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonId { get; set; }

    public DateOnly Tag { get; set; }

    public Ganztagsereignisart Art { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    /// <summary>Abholende Person, wenn sie im System bekannt ist (sorge- oder abholberechtigt).</summary>
    public Guid? AbholendePersonId { get; set; }

    /// <summary>Begründung, wenn von der Regel abgewichen wurde (z. B. Abholung durch nicht eingetragene Person nach Rückruf, NFA-21).</summary>
    public string? Grund { get; set; }

    public Guid VorgangId { get; set; }
}
