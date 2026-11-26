using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Oberstufe;

public enum Kursart
{
    [Description("Grundkurs")]
    GK,

    [Description("Leistungskurs")]
    LK,
}

/// <summary>
/// Kurswahlverfahren einer Jahrgangsstufe (FA-308): für welches Schuljahr und welche Stufe gewählt wird, bis wann, mit wie vielen Schienen.
/// Die Stufenleitung legt es an, die Schülerinnen und Schüler wählen, die Belegprüfung läuft zur Laufzeit gegen das Landesprofil.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Kurswahlverfahren
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>Schuljahr, für das die Kurse gebildet werden.</summary>
    public Guid SchuljahrId { get; set; }

    /// <summary>Wählende Gruppe (Jahrgangsstufe als Lerngruppe, z. B. „EF“).</summary>
    public Guid StufengruppeId { get; set; }

    /// <summary>Stufe, für die gewählt wird (EF, Q1, Q2 laut Landesprofil).</summary>
    public string Stufe { get; set; } = string.Empty;

    public string Titel { get; set; } = string.Empty;

    public DateOnly WahlBis { get; set; }

    public int SchienenLk { get; set; } = 3;

    public int SchienenGk { get; set; } = 10;

    /// <summary>Kurse gebildet und als Lerngruppen übernommen.</summary>
    public DateTimeOffset? UebernommenUm { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Angebotenes Fach im Verfahren: ob als Leistungskurs wählbar und Höchstgrößen der Kurse.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Kurswahlangebot
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KurswahlverfahrenId { get; set; }

    public Guid FachId { get; set; }

    public bool LkMoeglich { get; set; }

    public int GkHoechstgroesse { get; set; } = 25;

    public int LkHoechstgroesse { get; set; } = 22;
}

/// <summary>Gewähltes Fach einer Schülerin oder eines Schülers (bitemporal: Änderungen bis zum Wahlschluss nachvollziehbar).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KurswahlverfahrenId), nameof(PersonId), nameof(FachId))]
public class Kurswahl : BitemporaleVersion
{
    public Guid KurswahlverfahrenId { get; set; }

    public Guid PersonId { get; set; }

    public Guid FachId { get; set; }

    public Kursart Kursart { get; set; }

    /// <summary>Mit Klausuren (Leistungskurse immer).</summary>
    public bool Schriftlich { get; set; }
}

public enum Wahlart
{
    Wahlpflicht,
    AG,
    Projekt,
}

/// <summary>Wahl mit Prioritäten und fairer Zuteilung (FA-309): Wahlpflichtfach, AG oder Projektwoche für eine Gruppe.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Zuteilungsverfahren
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid SchuljahrId { get; set; }

    /// <summary>Wählende Gruppe (Klasse oder Jahrgangsstufe).</summary>
    public Guid ZielgruppeId { get; set; }

    public Wahlart Art { get; set; }

    public string Titel { get; set; } = string.Empty;

    /// <summary>Wie viele Wünsche in Reihenfolge abgegeben werden.</summary>
    public int Wuensche { get; set; } = 3;

    public DateOnly WahlBis { get; set; }

    public DateTimeOffset? UebernommenUm { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Zuteilungsangebot
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid ZuteilungsverfahrenId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Mindestens { get; set; }

    public int Hoechstens { get; set; }

    /// <summary>Leitung (optional).</summary>
    public Guid? PersonId { get; set; }

    /// <summary>Nach der Übernahme: die entstandene Lerngruppe.</summary>
    public Guid? LerngruppeId { get; set; }
}

/// <summary>Wunsch einer Person an Rang n (bitemporal, bis zum Wahlschluss änderbar).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(ZuteilungsverfahrenId), nameof(PersonId), nameof(Rang))]
public class Zuteilungswunsch : BitemporaleVersion
{
    public Guid ZuteilungsverfahrenId { get; set; }

    public Guid PersonId { get; set; }

    public int Rang { get; set; }

    public Guid ZuteilungsangebotId { get; set; }
}
