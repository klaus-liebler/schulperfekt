using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Aufnahme;

public enum Verfahrensstatus
{
    [Description("in Planung")]
    InPlanung,
    [Description("Anmeldung offen")]
    AnmeldungOffen,
    [Description("Anmeldung geschlossen")]
    AnmeldungGeschlossen,
    Entschieden,
    Abgeschlossen,
}

/// <summary>Aufnahmeverfahren einer Schule für einen Aufnahmejahrgang (FK-12); Variante Einschulung in der Grundschule.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Aufnahmeverfahren
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    public int Jahrgang { get; set; }

    /// <summary>Aufnahmestichtag (Beginn des Schuljahres).</summary>
    public DateOnly Stichtag { get; set; }

    public DateOnly AnmeldungVon { get; set; }

    public DateOnly AnmeldungBis { get; set; }

    /// <summary>Variante Einschulung (Grundschule, FK-12).</summary>
    public bool Einschulung { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Verfahrensstatuswechsel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VerfahrenId { get; set; }

    public Verfahrensstatus Status { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VerfahrenId), nameof(Bezeichnung))]
public class Kapazitaetsvorgabe : BitemporaleVersion
{
    public Guid VerfahrenId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    public int Plaetze { get; set; }

    public string Quelle { get; set; } = string.Empty;
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VerfahrenId))]
public class Wiederholerprognose : BitemporaleVersion
{
    public Guid VerfahrenId { get; set; }

    public int Mindestens { get; set; }

    public int Wahrscheinlich { get; set; }

    public int Hoechstens { get; set; }
}

/// <summary>Baustein der Kriterienkette (Geschwister, Schulweg, Los …) mit Reihenfolge und Quelle (R3).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VerfahrenId), nameof(Reihenfolge))]
public class Aufnahmekriterium : BitemporaleVersion
{
    public Guid VerfahrenId { get; set; }

    public int Reihenfolge { get; set; }

    /// <summary>Baustein: „Geschwister“, „Schulweg“, „Haertefall“, „Geschlechterverhaeltnis“, „Los“.</summary>
    public string Baustein { get; set; } = string.Empty;

    /// <summary>Parameter, z. B. Entfernungsgrenze in Metern beim Schulweg.</summary>
    public int? Parameter { get; set; }

    public string Quelle { get; set; } = string.Empty;
}

public enum Anmeldestatus
{
    Vorbereitet,
    Vollstaendig,
    Zurueckgezogen,
    Aufgenommen,
    Abgelehnt,
    Nachgerueckt,
    Zurueckgestellt,
}

public enum Anmeldekanal
{
    Online,
    Sekretariat,
    Import,
}

/// <summary>Anmeldung eines Kindes (Person der Installation, F8) zu einem Verfahren.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Anmeldung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VerfahrenId { get; set; }

    public Guid KindId { get; set; }

    public Anmeldekanal Kanal { get; set; }

    /// <summary>1 = Erstwunsch, 2 = Zweitwunsch.</summary>
    public int Wunschrang { get; set; } = 1;

    /// <summary>Härtefall laut Schulleitung (Kriterium „Haertefall“), mit Grund im Vorgang.</summary>
    public bool Haertefall { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Anmeldestatuswechsel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AnmeldungId { get; set; }

    public Anmeldestatus Status { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(AnmeldungId), nameof(Prioritaet))]
public class Profilwunsch : BitemporaleVersion
{
    public Guid AnmeldungId { get; set; }

    public string Profil { get; set; } = string.Empty;

    public int Prioritaet { get; set; }
}

/// <summary>Nachweis zur Anmeldung (Geburtsurkunde, Masernschutz …), geprüft durch das Sekretariat.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Nachweis
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AnmeldungId { get; set; }

    public string Art { get; set; } = string.Empty;

    public Guid? DokumentId { get; set; }

    public bool Geprueft { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Ausführung der Kriterienkette (Trockenlauf oder verbindlich, R7), eingefroren mit Zufallswert und Prognosewahl.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Entscheidungslauf
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VerfahrenId { get; set; }

    public int Nummer { get; set; }

    public bool Verbindlich { get; set; }

    public DateTimeOffset Wissenszeit { get; set; }

    /// <summary>„Mindestens“, „Wahrscheinlich“ oder „Hoechstens“ (R2).</summary>
    public string Prognosewahl { get; set; } = "Wahrscheinlich";

    public int Plaetze { get; set; }

    public long? Zufallswert { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Laufergebnisart
{
    Aufgenommen,
    Nachrueckliste,
}

[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Laufergebnis
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LaufId { get; set; }

    public Guid AnmeldungId { get; set; }

    public Laufergebnisart Ergebnis { get; set; }

    public int Rang { get; set; }

    public string EntscheidendesKriterium { get; set; } = string.Empty;

    public string Begruendung { get; set; } = string.Empty;
}

/// <summary>Protokoll des Losverfahrens (R6): öffentlich bestimmter Zufallswert, Zeugen, Ort.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Losprotokoll
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VerfahrenId { get; set; }

    public long Zufallswert { get; set; }

    public string Verfahren { get; set; } = string.Empty;

    public string Zeugen { get; set; } = string.Empty;

    public string Ort { get; set; } = string.Empty;

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class LaufFreigabe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LaufId { get; set; }

    public Guid PersonId { get; set; }

    public Guid VorgangId { get; set; }
}
