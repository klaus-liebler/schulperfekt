using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Planung;

public enum Haerte
{
    Weich,
    Hart,
}

/// <summary>Gewichtsstufen statt freier Zahlen (FK-05 R4).</summary>
public enum Gewichtsstufe
{
    Gering = 1,
    Mittel = 3,
    Hoch = 10,
    [Description("sehr hoch")]
    SehrHoch = 30,
}

public enum Regelstatus
{
    Vorgeschlagen,
    Bestaetigt,
    Angenommen,
    Abgeschwaecht,
    Verworfen,
}

public enum Regelquelle
{
    Landesprofil,
    Schulregel,
    Konzept,
    Wunsch,
    Stundentafel,
    Raumdaten,
    Anmeldung,
}

public enum Planungsaufgabe
{
    Vertretung,
    Stundenplan,
    Klassenbildung,
}

/// <summary>Eine Regel aus dem Bausteinkatalog mit Werten (FK-05). Stammsatz; Inhalt versioniert in <see cref="Regelversion"/>.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Regel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>Person, deren Wunsch die Regel ist (Lehrkraft) bzw. für die sie gilt.</summary>
    public Guid? PersonId { get; set; }

    /// <summary>Wunsch, aus dem die Regel entstand.</summary>
    public Guid? WunschId { get; set; }

    /// <summary>KI-Aufruf, der die Regel vorgeschlagen hat (FK-10 R5).</summary>
    public Guid? KiAufrufId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(RegelId))]
public class Regelversion : BitemporaleVersion
{
    public Guid RegelId { get; set; }

    /// <summary>Name des Bausteins aus dem Katalog, z. B. „NichtVerfuegbar“.</summary>
    public string Baustein { get; set; } = string.Empty;

    public Haerte Haerte { get; set; }

    public Gewichtsstufe Gewicht { get; set; }

    public Regelstatus Status { get; set; }

    public Regelquelle Quelle { get; set; }

    /// <summary>Lesbare Quelle („Wunsch von BRA vom 03.09.“, „Schulregel“).</summary>
    public string QuelleText { get; set; } = string.Empty;

    public Planungsaufgabe Aufgabe { get; set; }

    /// <summary>Klartext der Regel („Dienstags in der 1. und 2. Stunde möglichst nicht“).</summary>
    public string Klartext { get; set; } = string.Empty;

    /// <summary>Vertrauliche Regel (Trennungswunsch, Abordnung): Begründungen gegenüber anderen nennen sie nicht.</summary>
    public bool Vertraulich { get; set; }

    public bool IstAktiv => Status is Regelstatus.Angenommen or Regelstatus.Abgeschwaecht;
}

/// <summary>Parameter einer Regelversion (normalisiert statt JSON).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Regelparameter
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid RegelversionId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Wert { get; set; } = string.Empty;
}

/// <summary>Natürlichsprachlicher Wunsch einer Lehrkraft (UC-403). Der Text ist sensibel; Gründe werden nicht als Regelinhalt gespeichert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
[Schutzstufe(Schutzstufe.Sensibel)]
public class Wunsch
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public string Text { get; set; } = string.Empty;

    /// <summary>Hinweis für die planende Person, wenn ein Teil „nicht abbildbar“ war (F4).</summary>
    public string? NichtAbbildbar { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Laufstatus
{
    Gelaufen,
    Verworfen,
    Unloesbar,
}

/// <summary>Eine Ausführung der Planungsschicht (FK-05 R5): reproduzierbar über Modellfassung, Wissenszeit, Verfahren, Startwert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Planungslauf
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Planungsaufgabe Aufgabe { get; set; }

    /// <summary>Planungstag (Vertretung) bzw. Stichtag.</summary>
    public DateOnly Datum { get; set; }

    public DateTimeOffset Wissenszeit { get; set; }

    public string Verfahren { get; set; } = string.Empty;

    public int Startwert { get; set; }

    public TimeSpan Dauer { get; set; }

    public long Zielwert { get; set; }

    public Laufstatus Status { get; set; }

    /// <summary>Stundenplan: Entwurf, den dieser Lauf erzeugt hat (leer bei Vertretung, Klassenbildung oder Unlösbarkeit).</summary>
    public Guid? PlanstandId { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Modellfassung des Laufs: welche Regelversionen aktiv waren.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Laufregel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LaufId { get; set; }

    public Guid RegelversionId { get; set; }
}

/// <summary>Vorschlag des Laufs je offenem Fall (Entwurf, wird erst durch Freigabe zur Maßnahme).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Vorschlagsentscheidung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LaufId { get; set; }

    public Guid StundeninstanzId { get; set; }

    public Vertretung.Massnahmenart Art { get; set; }

    public Guid? LehrkraftId { get; set; }

    public Guid? RaumId { get; set; }

    public string Begruendung { get; set; } = string.Empty;

    /// <summary>Gegenüber dem freigegebenen Stand geändert (FK-06 R5).</summary>
    public bool GeaendertGegenueberFreigabe { get; set; }
}

/// <summary>Nicht erfülltes weiches Ziel im Ergebnis eines Laufs.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Verletzung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LaufId { get; set; }

    public Guid? RegelversionId { get; set; }

    public Guid? PersonId { get; set; }

    public Gewichtsstufe Gewicht { get; set; }

    public string Text { get; set; } = string.Empty;
}
