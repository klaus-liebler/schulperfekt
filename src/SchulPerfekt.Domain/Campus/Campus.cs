using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Campus;

// Modul 25, erste Version: digitaler Schülerausweis (FA-2501), Besucher (FA-2502), Schließfächer (FA-2503) und Mensa (FA-2504, schlank).

/// <summary>
/// Ausweis einer Person (FA-2501): Kennung für QR-Code bzw. NFC-Karte, Gültigkeit, Sperre. Je Person ist höchstens ein Ausweis ungesperrt;
/// eine Neuausstellung sperrt den alten. Lesegeräte (Mensa, Bibliothek, Ausleihe) prüfen nur Kennung und Gültigkeit.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Ausweis
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    /// <summary>Zufällige Kennung ohne Bedeutung (12 Zeichen), steht im QR-Code bzw. auf der Karte.</summary>
    public string Kennung { get; set; } = string.Empty;

    public DateOnly AusgestelltAm { get; set; }

    public DateOnly GueltigBis { get; set; }

    public DateOnly? GesperrtAm { get; set; }

    public string? Sperrgrund { get; set; }
}

/// <summary>
/// Besuch (UC-2502, FA-2502): Voranmeldung oder Anmeldung am Empfang, Besucherausweis, Anwesenheit im Notfall-Lagebild, Abmeldung beim Gehen.
/// Wird nach kurzer Frist gelöscht (<see cref="LoeschenAb"/>, 14 Tage ⚑ Schulregel).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Besuch
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Anlass { get; set; } = string.Empty;

    /// <summary>Wen der Besuch aufsucht (optional).</summary>
    public Guid? GastgeberId { get; set; }

    public DateOnly Tag { get; set; }

    public DateTimeOffset? Ankunft { get; set; }

    public DateTimeOffset? Abschied { get; set; }

    /// <summary>Nummer des ausgegebenen Besucherausweises.</summary>
    public int? Besucherausweis { get; set; }

    public DateOnly LoeschenAb { get; set; }
}

/// <summary>Schließfach (FA-2503) mit Ort und Schloss (Schlüsselnummer oder Code).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schliessfach
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Nummer { get; set; } = string.Empty;

    public string Ort { get; set; } = string.Empty;

    public string? Schloss { get; set; }
}

/// <summary>Vergabe eines Schließfachs an eine Person bis zur Rückgabe (Abgangscheckliste).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schliessfachvergabe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchliessfachId { get; set; }

    public Guid PersonId { get; set; }

    public DateOnly Von { get; set; }

    public DateOnly? ZurueckAm { get; set; }
}

/// <summary>Wunsch auf der Warteliste; erledigt, sobald ein Fach vergeben ist.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schliessfachwunsch
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public DateOnly Eingang { get; set; }

    public DateOnly? ErledigtAm { get; set; }
}

/// <summary>Kennzeichnungspflichtige Allergene (Auswahl der 14 Hauptallergene ⚑ prüfen).</summary>
[Flags]
public enum Allergene
{
    Keine = 0,
    Gluten = 1,
    Krebstiere = 2,
    Eier = 4,
    Fisch = 8,
    [Description("Erdnüsse")]
    Erdnuesse = 16,
    Soja = 32,
    Milch = 64,
    [Description("Schalenfrüchte")]
    Schalenfruechte = 128,
    Sellerie = 256,
    Senf = 512,
    Sesam = 1024,
    Schwefeldioxid = 2048,
    Lupinen = 4096,
    Weichtiere = 8192,
}

/// <summary>Gericht der Mensa an einem Tag (Speiseplan).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Mensaessen
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public DateOnly Tag { get; set; }

    public string Gericht { get; set; } = string.Empty;

    public bool Vegetarisch { get; set; }

    public Allergene Allergene { get; set; }

    public decimal Preis { get; set; }
}

/// <summary>Bestellung eines Essens für ein Kind; Abbestellung durch Eltern oder automatisch bei Krankmeldung, Ausgabe per Ausweis.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Essensbestellung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid MensaessenId { get; set; }

    public Guid KindId { get; set; }

    public Guid BestelltVonId { get; set; }

    public DateOnly? AbbestelltAm { get; set; }

    public string? Abbestellgrund { get; set; }

    public DateTimeOffset? AusgegebenUm { get; set; }
}

/// <summary>Buchung auf dem Mensakonto eines Kindes (Aufladung positiv, Essen negativ); das Guthaben ist die Summe.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Mensabuchung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public decimal Betrag { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid? EssensbestellungId { get; set; }

    /// <summary>Gegenbuchung zu einer fehlerhaften Aufladung (Storno mit Grund; die Aufladung selbst bleibt stehen).</summary>
    public Guid? StornoVonId { get; set; }

    /// <summary>Vorgang der Aufladung bzw. des Stornos (wer, wann, Grund).</summary>
    public Guid? VorgangId { get; set; }
}
