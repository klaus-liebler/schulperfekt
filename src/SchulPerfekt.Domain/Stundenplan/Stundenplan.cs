using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Stundenplan;

/// <summary>Schuljahr (in NRW und BW 01.08.–31.07.).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schuljahr
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateOnly Beginn { get; set; }

    /// <summary>Letzter Tag (inklusive).</summary>
    public DateOnly Ende { get; set; }

    public bool Enthaelt(DateOnly tag) => Beginn <= tag && tag <= Ende;
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schuljahresabschnitt
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuljahrId { get; set; }

    public string Name { get; set; } = string.Empty;

    public DateOnly Beginn { get; set; }

    public DateOnly Ende { get; set; }
}

public enum Planstatus
{
    Entwurf,
    Freigegeben,
    Abgeloest,
}

/// <summary>Fassung des Schuljahreskalenders (Planstand, UC-301).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Planstand)]
public class Kalenderstand
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuljahrId { get; set; }

    public int Nummer { get; set; }

    public Planstatus Status { get; set; }

    public Guid ErstelltDurchId { get; set; }

    public Guid? FreigegebenDurchId { get; set; }
}

public enum Kalendertagart
{
    Unterrichtstag,
    Ferien,
    Feiertag,
    [Description("beweglicher Ferientag")]
    BeweglicherFerientag,
    [Description("unterrichtsfreier Tag (Konferenz, Fortbildung, pädagogischer Tag)")]
    PaedagogischerTag,
    Sondertag,
    Termin,
}

/// <summary>Woher ein Kalendereintrag stammt; ein Ferienimport ersetzt nur Ferienkalender und Feiertagsberechnung (UC-301).</summary>
public enum Kalenderherkunft
{
    Ferienkalender,
    [Description("berechnet")]
    Feiertagsberechnung,
    Schule,
}

/// <summary>Eintrag des Kalenderstands (Datum bzw. Zeitraum, Art, Bezeichnung, Herkunft).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Planstand)]
public class Kalendereintrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KalenderstandId { get; set; }

    public DateOnly Von { get; set; }

    /// <summary>Letzter Tag (inklusive).</summary>
    public DateOnly Bis { get; set; }

    public Kalendertagart Art { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    /// <summary>Amtliche Kalenderdatei, Feiertagsberechnung oder Schule.</summary>
    public Kalenderherkunft Herkunft { get; set; }

    /// <summary>UID aus der Kalenderdatei, um den Zeitraum beim nächsten Import wiederzuerkennen; nur bei Herkunft Ferienkalender.</summary>
    public string? Kennung { get; set; }

    /// <summary>Sondertage gelten für alle Lerngruppen, außer es gibt Einträge in <see cref="KalendereintragLerngruppe"/>.</summary>
    public bool FuerAlle { get; set; } = true;
}

[Zeitlichkeit(Zeitlichkeitsart.Planstand)]
public class KalendereintragLerngruppe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KalendereintragId { get; set; }

    public Guid LerngruppeId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Zeitraster
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;
}

public enum Zeitfensterart
{
    Stunde,
    Pause,
    Betreuung,
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(ZeitrasterId), nameof(Nummer), nameof(Art))]
public class Zeitfenster : BitemporaleVersion
{
    public Guid ZeitrasterId { get; set; }

    public int Nummer { get; set; }

    public TimeOnly Beginn { get; set; }

    public TimeOnly Ende { get; set; }

    public Zeitfensterart Art { get; set; }

    public string Bezeichnung => Art == Zeitfensterart.Stunde ? $"{Nummer}. Stunde" : Art == Zeitfensterart.Pause ? "Pause" : "Betreuung";
}

/// <summary>Welches Raster für welchen Jahrgang bzw. welche Lerngruppe an welchem Wochentag gilt (E6).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SchuleId), nameof(Jahrgang), nameof(LerngruppeId), nameof(Wochentag))]
public class Rasterzuordnung : BitemporaleVersion
{
    public Guid SchuleId { get; set; }

    public Guid ZeitrasterId { get; set; }

    /// <summary>Jahrgang oder <c>null</c> = alle.</summary>
    public int? Jahrgang { get; set; }

    public Guid? LerngruppeId { get; set; }

    /// <summary>Wochentag oder <c>null</c> = alle.</summary>
    public DayOfWeek? Wochentag { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Fach
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(FachId))]
public class Fachangaben : BitemporaleVersion
{
    public Guid FachId { get; set; }

    public string Kuerzel { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Statistikschlüssel aus dem Landesprofil; <c>null</c> bei schulischen Fächern.</summary>
    public string? Landesschluessel { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Raum
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }
}

public enum Raumart
{
    Klassenraum,
    Fachraum,
    Turnhalle,
    Mehrzweck,
    Betreuung,
    Buero,
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(RaumId))]
public class Raumangaben : BitemporaleVersion
{
    public Guid RaumId { get; set; }

    public Guid? StandortId { get; set; }

    public string Name { get; set; } = string.Empty;

    public Raumart Art { get; set; }

    public int Plaetze { get; set; }

    public bool Barrierefrei { get; set; }
}

/// <summary>Merkmal eines Raums (Fachraum Musik …), normalisiert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(RaumId), nameof(Merkmal))]
public class Raummerkmal : BitemporaleVersion
{
    public Guid RaumId { get; set; }

    public string Merkmal { get; set; } = string.Empty;
}

/// <summary>
/// Nutzungszeit eines Raums für die Schule (FA-325): Hat ein Raum Einträge, ist er nur in diesen Zeitfenstern nutzbar – etwa eine städtische Sporthalle
/// laut Hallenbelegungsplan des Schulträgers („Di ab 10:00“). Ohne Einträge ist der Raum immer nutzbar. Der Stundenplaner bildet die Uhrzeiten auf das Zeitraster ab.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(RaumId), nameof(Wochentag), nameof(Beginn))]
public class Raumverfuegbarkeit : BitemporaleVersion
{
    public Guid RaumId { get; set; }

    public DayOfWeek Wochentag { get; set; }

    public TimeOnly Beginn { get; set; }

    public TimeOnly Ende { get; set; }

    /// <summary>Herkunft, z. B. „Hallenbelegungsplan der Stadt 2026/27“.</summary>
    public string Quelle { get; set; } = string.Empty;
}

/// <summary>Fächergruppe der Schule (z. B. „Hauptfächer“), auf die Stundenplanregeln verweisen (FA-326).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Faechergruppe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(FaechergruppeId))]
public class Faechergruppenangaben : BitemporaleVersion
{
    public Guid FaechergruppeId { get; set; }

    public string Name { get; set; } = string.Empty;
}

/// <summary>Fach in einer Fächergruppe (normalisiert, bitemporal).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(FaechergruppeId), nameof(FachId))]
public class Faechergruppenfach : BitemporaleVersion
{
    public Guid FaechergruppeId { get; set; }

    public Guid FachId { get; set; }
}

/// <summary>Lagerort unter einem Raum (vorbereitet für Sammlungen, Phase 3).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(LagerortId))]
public class Lagerort : BitemporaleVersion
{
    public Guid LagerortId { get; set; }

    public Guid RaumId { get; set; }

    public Guid? UebergeordnetId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;
}

public enum Lerngruppenart
{
    Klasse,
    Kurs,
    Teilgruppe,
    AG,
    Foerderkurs,
    Betreuungsgruppe,
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Lerngruppe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid SchuljahrId { get; set; }

    public Lerngruppenart Art { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(LerngruppeId))]
public class Lerngruppenangaben : BitemporaleVersion
{
    public Guid LerngruppeId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int? Jahrgang { get; set; }

    public Guid? StandortId { get; set; }

    public Guid? KlassenraumId { get; set; }
}

public enum Mitgliedschaftsanlass
{
    Aufnahme,
    Versetzung,
    Wiederholung,
    Wechsel,
    Ueberspringen,
    Zuordnung,
}

/// <summary>Ausdrückliche Mitgliedschaft in einer Lerngruppe; für Klassen = Klassenzugehörigkeit (FK-02).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(LerngruppeId), nameof(PersonId))]
public class Lerngruppenmitgliedschaft : BitemporaleVersion
{
    public Guid LerngruppeId { get; set; }

    public Guid PersonId { get; set; }

    public Mitgliedschaftsanlass Anlass { get; set; }
}

/// <summary>Kurs nimmt eine Klasse geschlossen auf (abgeleitete Mitgliedschaft folgt Klassenwechseln, FK-04).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(LerngruppeId), nameof(QuellKlasseId))]
public class Lerngruppenableitung : BitemporaleVersion
{
    public Guid LerngruppeId { get; set; }

    public Guid QuellKlasseId { get; set; }
}

public enum Klassenleitungsfunktion
{
    Leitung,
    Stellvertretung,

    /// <summary>Beratungslehrkraft einer Jahrgangsstufe der Oberstufe (Kurswahl- und Laufbahnberatung).</summary>
    Beratung,
}

/// <summary>
/// Klassenleitung einer Person für eine Klasse (FK-04); bei Jahrgangsstufen der Oberstufe (Lerngruppe „EF“, „Q1“, „Q2“) die Stufenleitung bzw. Beratung. Mehrere Personen mit Funktion „Leitung“ bilden eine Teamklassenleitung
/// (Klaus, 22.11.2026); je Klasse und Person höchstens eine gültige Version.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KlasseId), nameof(PersonId))]
public class Klassenleitung : BitemporaleVersion
{
    public Guid KlasseId { get; set; }

    public Guid PersonId { get; set; }

    public Klassenleitungsfunktion Funktion { get; set; }
}

/// <summary>Grundeinheit der Unterrichtsverteilung: Lerngruppe(n) × Fach × Lehrkraft/-kräfte × Wochenstunden.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Unterricht
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid SchuljahrId { get; set; }

    public Guid FachId { get; set; }

    /// <summary>Kopplung (Religion/Ethik-Band): Unterrichte mit gleicher Kennung liegen zur selben Zeit.</summary>
    public string? Kopplung { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(UnterrichtId))]
public class Unterrichtsumfang : BitemporaleVersion
{
    public Guid UnterrichtId { get; set; }

    public decimal Wochenstunden { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(UnterrichtId), nameof(LerngruppeId))]
public class UnterrichtLerngruppe : BitemporaleVersion
{
    public Guid UnterrichtId { get; set; }

    public Guid LerngruppeId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(UnterrichtId), nameof(PersonId))]
public class UnterrichtLehrkraft : BitemporaleVersion
{
    public Guid UnterrichtId { get; set; }

    public Guid PersonId { get; set; }

    /// <summary>Anteil an den Wochenstunden (Teamteaching 0,5).</summary>
    public decimal Anteil { get; set; } = 1m;
}

public enum Planherkunft
{
    Import,
    Planer,
    Handaenderung,
    Startdaten,
}

/// <summary>Fassung des Stundenplans (FK-04 R1).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Planstand)]
public class Planstand
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid SchuljahrId { get; set; }

    public int Nummer { get; set; }

    public DateOnly GueltigAb { get; set; }

    public Planstatus Status { get; set; }

    public Planherkunft Herkunft { get; set; }

    public Guid? VorgaengerId { get; set; }

    public Guid ErstelltDurchId { get; set; }

    public Guid? FreigegebenDurchId { get; set; }
}

public enum Wochenregel
{
    [Description("jede Woche")]
    JedeWoche,
    AWoche,
    BWoche,
}

[Zeitlichkeit(Zeitlichkeitsart.Planstand)]
public class Planeintrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PlanstandId { get; set; }

    public Guid UnterrichtId { get; set; }

    public DayOfWeek Wochentag { get; set; }

    public int Stunde { get; set; }

    public Guid? RaumId { get; set; }

    public Wochenregel Wochenregel { get; set; }
}

/// <summary>
/// Eine konkrete Stunde: Datum × Zeitfenster × Unterricht (FK-04 R2). Die Id ist deterministisch aus diesen drei Angaben; gespeichert wird
/// die Instanz erst, wenn etwas auf sie verweist, und trägt dann den Planstand ihrer Entstehung (FK-00 R4).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Stundeninstanz
{
    public Guid Id { get; set; }

    public Guid SchuleId { get; set; }

    public DateOnly Datum { get; set; }

    public int Stunde { get; set; }

    public Guid UnterrichtId { get; set; }

    public Guid PlanstandId { get; set; }

    public static Guid IdFuer(DateOnly datum, int stunde, Guid unterrichtId) =>
        Ids.AusSchluessel($"Stundeninstanz:{datum:yyyy-MM-dd}:{stunde}:{unterrichtId:N}");
}

/// <summary>Gespeicherte Zuordnung eines Importschlüssels (Lehrkraftkürzel, Klassenname …) zu einem Gegenstand (UC-304 Schritt 2).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Importzuordnung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>„Lehrkraft“, „Lerngruppe“, „Fach“, „Raum“.</summary>
    public string Art { get; set; } = string.Empty;

    public string Schluessel { get; set; } = string.Empty;

    public Guid ZielId { get; set; }
}
