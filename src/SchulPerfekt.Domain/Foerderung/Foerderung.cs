using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Foerderung;

/// <summary>Förderplan eines Kindes (FA-701): Identität; Inhalt versioniert in <see cref="Foerderplanstand"/>, Ziele in <see cref="Foerderziel"/>.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Foerderplan
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(FoerderplanId))]
public class Foerderplanstand : BitemporaleVersion
{
    public Guid FoerderplanId { get; set; }

    /// <summary>Anlass, z. B. „Lese-Rechtschreib-Schwierigkeiten“.</summary>
    public string Anlass { get; set; } = string.Empty;

    /// <summary>Ausgangslage mit Stärken des Kindes.</summary>
    [Schutzstufe(Schutzstufe.Sensibel)]
    public string Ausgangslage { get; set; } = string.Empty;

    /// <summary>Nächste Überprüfung (FA-701 „Evaluationsdatum“).</summary>
    public DateOnly Evaluation { get; set; }
}

public enum Zielstatus
{
    [Description("in Arbeit")]
    InArbeit,
    Erreicht,
    [Description("teilweise erreicht")]
    Teilweise,
    [Description("nicht erreicht")]
    NichtErreicht,
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Foerderziel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid FoerderplanId { get; set; }
}

/// <summary>Ziel mit Maßnahmen, Verantwortlicher Person und Stand, versioniert (FA-701).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(FoerderzielId))]
public class Foerderzielstand : BitemporaleVersion
{
    public Guid FoerderzielId { get; set; }

    public string Bereich { get; set; } = string.Empty;

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string Ziel { get; set; } = string.Empty;

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string Massnahmen { get; set; } = string.Empty;

    public Guid VerantwortlichId { get; set; }

    public Zielstatus Status { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Auswertung { get; set; }
}

public enum Beteiligungsart
{
    [Description("Gespräch mit den Eltern")]
    Gespraech,
    [Description("zur Kenntnis genommen")]
    Kenntnisnahme,
    Stellungnahme,
}

/// <summary>Beteiligung der Eltern bzw. des Kindes am Förderplan (FA-701): Gespräch, Kenntnisnahme in der App, Stellungnahme.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Foerderplanbeteiligung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid FoerderplanId { get; set; }

    public Guid PersonId { get; set; }

    public Beteiligungsart Art { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Text { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Nachteilsausgleichsart
{
    Zeit,
    Raum,
    Hilfsmittel,
    Form,
}

/// <summary>
/// Nachteilsausgleich (FA-603) als befristetes Merkmal (Gültigkeit der Version), je Kind und Art; Zeitzugabe in Prozent für Prüfungen
/// (FA-1511). Die Beschreibung ist verschlüsselt, weil sie auf eine Diagnose schließen lassen kann.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(Art))]
public class Nachteilsausgleich : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Nachteilsausgleichsart Art { get; set; }

    public int ZeitzugabeProzent { get; set; }

    public byte[] Beschreibung { get; set; } = [];
}

public enum Vertraulichkeit
{
    [Description("nur für mich")]
    Privat,
    Klassenteam,
    [Description("Förderteam")]
    Foerderteam,
    [Description("Schulleitung")]
    Schulleitung,
}

/// <summary>
/// Pädagogische Notiz zu einem Kind mit Vertraulichkeitsstufe (FA-703): „nur für mich“, Klassenteam (Klassenleitung und unterrichtend),
/// Förderteam (zusätzlich Verantwortliche im Förderplan und pädagogische Fachkräfte), Schulleitung (zusätzlich). Text verschlüsselt.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class PaedagogischeNotiz
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public Guid AutorId { get; set; }

    public Vertraulichkeit Sichtbarkeit { get; set; }

    public byte[] Text { get; set; } = [];

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}
