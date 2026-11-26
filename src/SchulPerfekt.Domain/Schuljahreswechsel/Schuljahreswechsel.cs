using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Schuljahreswechsel;

public enum Wechselstatus
{
    [Description("in Bearbeitung")]
    InBearbeitung,
    [Description("scharf geschaltet")]
    ScharfGeschaltet,
    Zurueckgenommen,
}

/// <summary>Ein Schuljahreswechsel einer Schule von Schuljahr A nach B (FK-03).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Wechselvorhaben
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid VonSchuljahrId { get; set; }

    public Guid NachSchuljahrId { get; set; }

    /// <summary>Stichtag (01.08.): ab hier gelten die neuen Klassenzugehörigkeiten.</summary>
    public DateOnly Stichtag { get; set; }

    /// <summary>Ziel „jedes Kind mit mindestens einem erfüllten Freundeswunsch“ hart (R5).</summary>
    public bool MindestensEinWunschHart { get; set; }

    /// <summary>Höchstzahl Wiederholer je Klasse (R7).</summary>
    public int HoechstensWiederholerJeKlasse { get; set; } = 2;
}

/// <summary>Statuswechsel des Vorhabens (scharf geschaltet, zurückgenommen) als Ereignis.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Wechselstatuswechsel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VorhabenId { get; set; }

    public Wechselstatus Status { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Schrittstand
{
    Offen,
    Bearbeitet,
    Geprueft,
}

/// <summary>Stand eines der neun Schritte (Ereignis: jede Änderung macht den letzten Lauf veraltet, R2).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Wechselschritt
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VorhabenId { get; set; }

    public int Nummer { get; set; }

    public Schrittstand Stand { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Neuaufnahme im Wechsel (Schritt 1): Person aus Aufnahmeverfahren oder Import, Zielklasse folgt in Schritt 4.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VorhabenId), nameof(PersonId))]
public class WechselNeuaufnahme : BitemporaleVersion
{
    public Guid VorhabenId { get; set; }

    public Guid PersonId { get; set; }

    public int Jahrgang { get; set; }

    public string Quelle { get; set; } = string.Empty;
}

/// <summary>Abgang zum Stichtag − 1 mit Grund (Schritt 2).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VorhabenId), nameof(PersonId))]
public class WechselAbgang : BitemporaleVersion
{
    public Guid VorhabenId { get; set; }

    public Guid PersonId { get; set; }

    public string Abgangsgrund { get; set; } = string.Empty;
}

public enum Versetzungsergebnis
{
    Versetzt,
    Wiederholung,
    Ueberspringen,
    Abschluss,
}

/// <summary>Versetzungsentscheidung je Schüler/in (Schritt 3).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VorhabenId), nameof(PersonId))]
public class Versetzungsentscheidung : BitemporaleVersion
{
    public Guid VorhabenId { get; set; }

    public Guid PersonId { get; set; }

    public Versetzungsergebnis Ergebnis { get; set; }

    public int ZielJahrgang { get; set; }
}

/// <summary>Klasse des neuen Schuljahres mit Kapazität, Klassenleitung und Raum (Schritte 4 und 5).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VorhabenId), nameof(Name))]
public class Klassenvorgabe : BitemporaleVersion
{
    public Guid VorhabenId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Jahrgang { get; set; }

    public int Kapazitaet { get; set; }

    public Guid? RaumId { get; set; }

    /// <summary>Klasse des alten Jahres, die hierher wandert (2a → 3a).</summary>
    public Guid? VorgaengerKlasseId { get; set; }
}

/// <summary>Zuteilung eines Kindes zu einer Klassenvorgabe (Schritt 4), aus Optimierer oder Hand.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VorhabenId), nameof(PersonId))]
public class Klassenzuteilung : BitemporaleVersion
{
    public Guid VorhabenId { get; set; }

    public Guid PersonId { get; set; }

    public string Klassenname { get; set; } = string.Empty;
}

/// <summary>Freundeswunsch (FK-03, Quelle Anmeldung oder Elterngespräch); Name, solange nicht zuordenbar.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindId), nameof(Rang))]
public class Freundeswunsch : BitemporaleVersion
{
    public Guid KindId { get; set; }

    public Guid? GewuenschtesKindId { get; set; }

    public string? Name { get; set; }

    public int Rang { get; set; } = 1;

    public string Quelle { get; set; } = string.Empty;
}

/// <summary>Trennungswunsch – immer hart und vertraulich (R6), Kategorie „sensibel“.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindAId), nameof(KindBId))]
[Schutzstufe(Schutzstufe.Sensibel)]
public class Trennungswunsch : BitemporaleVersion
{
    public Guid KindAId { get; set; }

    public Guid KindBId { get; set; }

    public string Quelle { get; set; } = string.Empty;
}

/// <summary>Trockenlauf bzw. Scharfschaltung des Wechsels mit Laufnummer und Bericht (UC-213).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Wechsellauf
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VorhabenId { get; set; }

    public int Nummer { get; set; }

    public Ausfuehrungskontext Kontext { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    /// <summary>Prüfwert des Eingabestands; weicht er vom aktuellen ab, ist der Lauf veraltet (R2, R3).</summary>
    public string Eingabestand { get; set; } = string.Empty;

    public int Startwert { get; set; }

    public Guid? BerichtId { get; set; }

    public int AnzahlAenderungen { get; set; }

    public int AnzahlPostausgang { get; set; }

    public TimeSpan Dauer { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Befundstufe
{
    Blockierend,
    Warnung,
    Hinweis,
}

[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Befund
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LaufId { get; set; }

    public Befundstufe Stufe { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public int Schritt { get; set; }
}

/// <summary>Quittierung einer Warnung („bewusst so“, nur Warnungen, nicht blockierende Befunde).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Befundquittung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid VorhabenId { get; set; }

    public string Code { get; set; } = string.Empty;

    public Guid VorgangId { get; set; }
}

/// <summary>Freigabe zur Scharfschaltung (zwei verschiedene Personen mit zweitem Faktor, FA-223).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class WechselFreigabe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LaufId { get; set; }

    public Guid PersonId { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Prüfauftrag an die künftige Klassenleitung (UC-214).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Pruefauftrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LaufId { get; set; }

    public string Klassenname { get; set; } = string.Empty;

    public Guid PersonId { get; set; }

    public bool? Passt { get; set; }

    public string? Anmerkung { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Klassenleitung der geplanten Klasse im Vorhaben; mehrere Einträge mit „Leitung“ = Teamklassenleitung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VorhabenId), nameof(Klassenname), nameof(PersonId))]
public class Klassenvorgabeleitung : BitemporaleVersion
{
    public Guid VorhabenId { get; set; }

    public string Klassenname { get; set; } = string.Empty;

    public Guid PersonId { get; set; }

    public Stundenplan.Klassenleitungsfunktion Funktion { get; set; }
}
