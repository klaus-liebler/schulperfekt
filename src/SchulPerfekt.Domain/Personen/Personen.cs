using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Personen;

/// <summary>Mensch der Installation (Festlegung F1): nur stabile Id; alle Angaben sind versionierte Merkmale.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Person
{
    public Guid Id { get; set; } = Ids.Neu();
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId))]
public class Personenname : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public string Vorname { get; set; } = string.Empty;

    public string? Rufname { get; set; }

    public string Nachname { get; set; } = string.Empty;

    public string? Geburtsname { get; set; }

    public string Anzeigename => $"{Rufname ?? Vorname} {Nachname}";

    public string Sortiername => $"{Nachname}, {Rufname ?? Vorname}";
}

public enum Geschlecht
{
    Weiblich,
    Maennlich,
    Divers,
    [Description("ohne Angabe")]
    OhneAngabe,
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId))]
public class Personenkern : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public DateOnly Geburtsdatum { get; set; }

    public string? Geburtsort { get; set; }

    public Geschlecht Geschlecht { get; set; }
}

public enum Werttyp
{
    [Description("ja/nein")]
    JaNein,
    Auswahl,
    Zahl,
    Datum,
    Text,
}

/// <summary>Art eines Merkmals aus dem Katalog (Landesprofil oder Schule): Staatsangehörigkeit, Religion, Masernschutz …</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Merkmalart
{
    public Guid Id { get; set; } = Ids.Neu();

    public string Schluessel { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public Werttyp Werttyp { get; set; }

    /// <summary>Herkunft: Landesprofil-Kürzel oder SchuleId als Text.</summary>
    public string Herkunft { get; set; } = string.Empty;

    /// <summary>Pflichtmerkmal für Schüler/innen (fehlend → Aufgabe, kein Blocker, UC-201 Schritt 5).</summary>
    public bool PflichtFuerSchueler { get; set; }

    public Schutzstufe Schutzstufe { get; set; }
}

/// <summary>Zulässiger Wert einer Auswahl-Merkmalart (normalisiert statt Liste in einer Spalte).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Merkmalauswahl
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid MerkmalartId { get; set; }

    public string Schluessel { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(MerkmalartId))]
public class Merkmal : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Guid MerkmalartId { get; set; }

    public string Wert { get; set; } = string.Empty;

    public string? Nachweis { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Haushalt
{
    public Guid Id { get; set; } = Ids.Neu();

    public string Bezeichnung { get; set; } = string.Empty;
}

/// <summary>Anschrift eines Haushalts oder einer Organisation.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(HaushaltId), nameof(OrganisationId))]
public class Anschrift : BitemporaleVersion
{
    public Guid? HaushaltId { get; set; }

    public Guid? OrganisationId { get; set; }

    public string Strasse { get; set; } = string.Empty;

    public string Postleitzahl { get; set; } = string.Empty;

    public string Ort { get; set; } = string.Empty;

    public string Einzeilig => $"{Strasse}, {Postleitzahl} {Ort}";
}

public enum Haushaltsrolle
{
    Kind,
    Erwachsen,
}

/// <summary>
/// Rhythmus des Wechselmodells (FK-02, Klaus 22.11.2026): ein Zyklus von <see cref="Zyklustage"/> Tagen, der am <see cref="Bezugstag"/> beginnt
/// und sich wiederholt (z. B. 14 Tage: eine Woche hier, eine Woche dort). Die Abschnitte stehen in <see cref="Wechselabschnitt"/>, Abweichungen
/// in <see cref="Wechselausnahme"/>. Wer heute zuständig ist, wird zur Laufzeit abgeleitet und nur hervorgehoben, nie als Filter verwendet (NFA-21).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindId))]
public class Wechselrhythmus : BitemporaleVersion
{
    public Guid KindId { get; set; }

    /// <summary>Erster Tag eines Zyklus (Wochentag = Wechseltag bei wochenweisem Wechsel).</summary>
    public DateOnly Bezugstag { get; set; }

    public int Zyklustage { get; set; } = 14;
}

/// <summary>Ab Tag <see cref="Zyklustag"/> (0-basiert) im Zyklus lebt das Kind im Haushalt – bis zum nächsten Abschnitt.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindId), nameof(Zyklustag))]
public class Wechselabschnitt : BitemporaleVersion
{
    public Guid KindId { get; set; }

    public int Zyklustag { get; set; }

    public Guid HaushaltId { get; set; }
}

/// <summary>Abweichung vom Rhythmus für den Gültigkeitszeitraum (z. B. Ferienregelung, Tausch); geht dem Rhythmus vor.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindId))]
public class Wechselausnahme : BitemporaleVersion
{
    public Guid KindId { get; set; }

    public Guid HaushaltId { get; set; }

    public string? Grund { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(HaushaltId), nameof(PersonId))]
public class Haushaltsmitgliedschaft : BitemporaleVersion
{
    public Guid HaushaltId { get; set; }

    public Guid PersonId { get; set; }

    public Haushaltsrolle Rolle { get; set; }

    /// <summary>Wechselmodell: Hauptwohnung ja/nein.</summary>
    public bool Hauptwohnung { get; set; } = true;
}

public enum Kontaktart
{
    [Description("Mobiltelefon")]
    TelefonMobil,
    [Description("Festnetz")]
    TelefonFest,
    [Description("Telefon dienstlich")]
    TelefonDienstlich,
    [Description("E-Mail")]
    Mail,
}

public enum Kontaktverwendung
{
    Allgemein,
    Notfall,
    Zustellung,
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(Art), nameof(Reihenfolge))]
public class Kontaktweg : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Kontaktart Art { get; set; }

    public string Wert { get; set; } = string.Empty;

    public Kontaktverwendung Verwendung { get; set; }

    public int Reihenfolge { get; set; }
}

public enum Zugehoerigkeitsart
{
    Angemeldet,
    [Description("Schüler/in")]
    Schueler,
    Beschaeftigt,
    Sorgeberechtigt,
    Kontaktperson,
    Extern,
}

/// <summary>Person ↔ Schule mit Art und Gültigkeit (FK-00, FK-02). Sorgeberechtigte werden nicht gespeichert, sondern abgeleitet.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(SchuleId), nameof(Art))]
public class Zugehoerigkeit : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Guid SchuleId { get; set; }

    public Zugehoerigkeitsart Art { get; set; }

    /// <summary>Abgangsgrund (Schlüssel des Landesprofils), gesetzt auf der beendenden Version.</summary>
    public string? Abgangsgrund { get; set; }

    /// <summary>Bei „angemeldet“: das Aufnahmeverfahren (F8).</summary>
    public Guid? AufnahmeverfahrenId { get; set; }
}

public enum Beschaeftigungsart
{
    Lehrkraft,
    [Description("pädagogische Fachkraft")]
    PaedagogischeFachkraft,
    Verwaltung,
    Hausmeister,
    Schulsozialarbeit,
    Ganztag,
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(SchuleId))]
public class Beschaeftigung : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Guid SchuleId { get; set; }

    public Beschaeftigungsart Art { get; set; }

    /// <summary>Kürzel an dieser Schule (Stundenplan, Vertretungsplan), z. B. „BRA“.</summary>
    public string Kuerzel { get; set; } = string.Empty;

    /// <summary>Soll-Wochenstunden (Deputat) für Soll/Ist der Unterrichtsverteilung (FK-04 R6).</summary>
    public decimal Wochenstunden { get; set; }

    /// <summary>Teilzeit (für Baustein TeilzeitSchonen).</summary>
    public bool Teilzeit { get; set; }

    public string? AbordnungVon { get; set; }

    public string? AbordnungAn { get; set; }
}

public enum Lehrbefaehigungsart
{
    Fakultas,
    [Description("fachfremd erteilbar")]
    FachfremdErteilbar,
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(FachId))]
public class Lehrbefaehigung : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Guid FachId { get; set; }

    public Lehrbefaehigungsart Art { get; set; }

    public string? Nachweis { get; set; }
}

public enum Organisationsart
{
    Jugendamt,
    Traeger,
    Einrichtung,
}

/// <summary>Organisation im Familienmodell (E5), z. B. Jugendamt als Amtsvormund.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Organisation
{
    public Guid Id { get; set; } = Ids.Neu();
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(OrganisationId))]
public class Organisationsangaben : BitemporaleVersion
{
    public Guid OrganisationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public Organisationsart Art { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(OrganisationId), nameof(PersonId))]
public class Ansprechperson : BitemporaleVersion
{
    public Guid OrganisationId { get; set; }

    public Guid PersonId { get; set; }

    public string Funktion { get; set; } = string.Empty;
}

/// <summary>Art der Sorgebeziehung; bestimmt die Standardbefugnisse (FK-02 R1, Tabelle „Standardbefugnisse je Art“).</summary>
public enum Sorgeart
{
    [Description("gemeinsames Sorgerecht")]
    GemeinsamesSorgerecht,
    [Description("alleiniges Sorgerecht")]
    AlleinigesSorgerecht,
    [Description("Elternteil ohne Sorgerecht")]
    ElternteilOhneSorgerecht,
    Vormundschaft,
    Pflegeeltern,
    Erziehungsbeauftragt,
}

public enum Befugnis
{
    Auskunft,
    Zustellung,
    Krankmeldung,
    Einwilligung,
    Zahlung,
    Abholung,
}

/// <summary>Sorgebeziehung Kind ↔ Person oder Organisation (FK-02). Stammsatz, damit Zugangscodes und Abweichungen darauf zeigen können.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Sorgebeziehung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KindId { get; set; }

    public Guid? PersonId { get; set; }

    public Guid? OrganisationId { get; set; }
}

/// <summary>Art und Gültigkeit der Sorgebeziehung, versioniert (Sorgerechtsänderung UC-210 ist eine Änderung ab Datum).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SorgebeziehungId))]
public class Sorgebeziehungsversion : BitemporaleVersion
{
    public Guid SorgebeziehungId { get; set; }

    public Sorgeart Art { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Nachweis { get; set; }
}

/// <summary>Einzelne Abweichung von den Standardbefugnissen (R1: keine Kopie der Befugnisliste).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SorgebeziehungId), nameof(Befugnis))]
public class Befugnisabweichung : BitemporaleVersion
{
    public Guid SorgebeziehungId { get; set; }

    public Befugnis Befugnis { get; set; }

    public bool Erteilt { get; set; }
}

public enum Sperrart
{
    Auskunftssperre,
    Kontaktsperre,
    Abholverbot,
}

/// <summary>Gerichtliche oder behördliche Sperre gegen eine Person in Bezug auf ein Kind (FK-02 R2, Kategorie „sensibel“).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindId), nameof(GesperrtePersonId), nameof(Art))]
[Schutzstufe(Schutzstufe.Sensibel)]
public class Sperre : BitemporaleVersion
{
    public Guid KindId { get; set; }

    public Guid GesperrtePersonId { get; set; }

    public Sperrart Art { get; set; }

    public string? Aktenzeichen { get; set; }
}

public enum Bezugsfunktion
{
    Notfallkontakt,
    Abholberechtigt,
    Kontaktperson,
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindId), nameof(PersonId), nameof(Funktion))]
public class Bezugsperson : BitemporaleVersion
{
    public Guid KindId { get; set; }

    public Guid PersonId { get; set; }

    public Bezugsfunktion Funktion { get; set; }

    public int Reihenfolge { get; set; }
}

public enum Geschwisterart
{
    Leiblich,
    Halb,
    Stief,
    Pflege,
}

public enum Geschwisterherkunft
{
    Abgeleitet,
    Bestaetigt,
    Extern,
}

/// <summary>Kind A ↔ Kind B (A hat die kleinere Id, damit jedes Paar nur einmal vorkommt).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindAId), nameof(KindBId))]
public class Geschwisterbeziehung : BitemporaleVersion
{
    public Guid KindAId { get; set; }

    public Guid KindBId { get; set; }

    public Geschwisterart Art { get; set; }

    public Geschwisterherkunft Herkunft { get; set; }

    public string? Nachweis { get; set; }
}

/// <summary>Schulzugehörigkeit außerhalb der Installation, nur für Geschwister mit Nachweis (FA-212, FK-02 R4).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId))]
public class ExterneSchulzugehoerigkeit : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public string Schulname { get; set; } = string.Empty;

    public string? Schulnummer { get; set; }

    public string Nachweis { get; set; } = string.Empty;
}

/// <summary>Bewusste Entscheidung „andere Person“ bei der Dublettenprüfung (UC-201), bleibt als Ausschluss gespeichert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Dublettenausschluss
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonAId { get; set; }

    public Guid PersonBId { get; set; }

    public Guid VorgangId { get; set; }
}
