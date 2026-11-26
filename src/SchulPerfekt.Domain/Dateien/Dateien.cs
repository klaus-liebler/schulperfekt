using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Dateien;

public enum Ordnerart
{
    [Description("persönlich")]
    Persoenlich,
    Lerngruppe,
    Gruppe,
}

/// <summary>
/// Ordner der Dateiablage (FA-1401, UC-1401): persönlich (eine Person), je Lerngruppe (Mitglieder lesen, Lehrkräfte der Gruppe schreiben) oder je
/// Gruppe (Kollegium, Gremium; Mitglieder lesen und schreiben). Unterordner über <see cref="ElternordnerId"/>. Wer lesen und schreiben darf, folgt
/// zur Laufzeit aus Mitgliedschaften – keine Kopien von Rechten.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Ordner
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Ordnerart Art { get; set; }

    public string Name { get; set; } = string.Empty;

    public Guid? ElternordnerId { get; set; }

    /// <summary>Persönlicher Ordner: Besitzerin bzw. Besitzer.</summary>
    public Guid? PersonId { get; set; }

    public Guid? LerngruppeId { get; set; }

    public Guid? GruppeId { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Datei in einem Ordner; Inhalt in <see cref="Dateiversion"/>. Gelöschte Dateien liegen bis zur Frist im Papierkorb.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Datei
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid OrdnerId { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateTimeOffset? GeloeschtUm { get; set; }
}

/// <summary>Inhalt einmal je Schule und Prüfsumme gespeichert (gleiche Datei mehrfach hochgeladen = ein Inhalt), in der Datenbank und damit in jeder Sicherung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Dateiinhalt
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Pruefsumme { get; set; } = string.Empty;

    public long Groesse { get; set; }

    public byte[] Daten { get; set; } = [];
}

/// <summary>Version einer Datei (FA-1401): jede Änderung ist eine neue Version, ältere bleiben abrufbar.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Dateiversion
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid DateiId { get; set; }

    public int Nummer { get; set; }

    public Guid DateiinhaltId { get; set; }

    public string Inhaltstyp { get; set; } = "application/octet-stream";

    /// <summary>Person, die diese Version hochgeladen hat.</summary>
    public Guid PersonId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Freigabelink mit Ablauf (UC-1401): gespeichert wird nur der Prüfwert des Schlüssels; Widerruf jederzeit.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Freigabelink
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid DateiId { get; set; }

    public string SchluesselPruefwert { get; set; } = string.Empty;

    public DateTimeOffset Ablauf { get; set; }

    public DateTimeOffset? WiderrufenUm { get; set; }

    /// <summary>Person, die den Link erzeugt hat.</summary>
    public Guid PersonId { get; set; }

    public Guid VorgangId { get; set; }
}
