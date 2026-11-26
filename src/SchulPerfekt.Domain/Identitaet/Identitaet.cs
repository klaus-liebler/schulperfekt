using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Identitaet;

public enum Kontoart
{
    Beschaeftigte,
    Schueler,
    Eltern,
    Gast,
    Dienst,
}

public enum Kontostatus
{
    Vorbereitet,
    Aktiv,
    Gesperrt,
    Geloescht,
}

/// <summary>Zugang einer Person zur Installation; genau eins je Person (FK-01).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Konto
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonId { get; set; }

    public Kontoart Art { get; set; }

    public string Benutzername { get; set; } = string.Empty;

    public string Sprache { get; set; } = "de";

    /// <summary>Für Dienstkonten (Monitor): angezeigter Name; Personenkonten haben den Namen der Person.</summary>
    public string? Dienstbezeichnung { get; set; }
}

/// <summary>Status des Kontos, versioniert (vorbereitet, aktiv, gesperrt, gelöscht).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KontoId))]
public class KontoStatusVersion : BitemporaleVersion
{
    public Guid KontoId { get; set; }

    public Kontostatus Status { get; set; }
}

public enum Anmeldeart
{
    Passwort,
    [Description("externer Anbieter")]
    ExternerAnbieter,
    Einmalcode,
}

/// <summary>Weg, sich als Konto auszuweisen (FK-01). Passwort nur als PBKDF2-Prüfwert; TOTP-Geheimnis verschlüsselt.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Anmeldeverfahren
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KontoId { get; set; }

    public Anmeldeart Art { get; set; }

    public string? ExterneKennung { get; set; }

    public string? PasswortPruefwert { get; set; }

    /// <summary>TOTP-Geheimnis, in der Anwendung verschlüsselt (Schlüssel außerhalb der Datenbank).</summary>
    public byte[]? ZweiterFaktorGeheimnis { get; set; }

    public DateTimeOffset EingerichtetAm { get; set; }

    public DateTimeOffset? WiderrufenAm { get; set; }

    public bool HatZweitenFaktor => ZweiterFaktorGeheimnis is not null;
}

/// <summary>Einmaliger Zugangscode (Zugangsbrief, Elterneinladung je Sorgebeziehung, UC-102). Gespeichert wird nur der Prüfwert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Zugangscode
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid? KontoId { get; set; }

    /// <summary>Bei Eltern: die Sorgebeziehung, für die eingeladen wird (nicht je Kind).</summary>
    public Guid? SorgebeziehungId { get; set; }

    public string Pruefwert { get; set; } = string.Empty;

    public DateTimeOffset Ablauf { get; set; }

    public DateTimeOffset? EingeloestAm { get; set; }

    public Guid ErzeugtDurchId { get; set; }
}

/// <summary>Rollen (FK-01 „Standardrollen“). Vergebene Rollen werden gespeichert, abgeleitete berechnet.</summary>
public enum Rolle
{
    // vergeben
    Schulleitung,
    Sekretariat,
    Vertretungsplanung,
    Stundenplanung,
    Koordination,
    Systemverwaltung,
    Datenschutzbeauftragte,
    Krisenteam,
    /// <summary>Schulsozialarbeit und Vertrauenslehrkräfte (Modul 24): anonyme Meldungen aus dem Kummerkasten.</summary>
    [Description("Beratungsteam")]
    Beratungsteam,

    /// <summary>Schulverwaltungsamt bzw. Gebäudemanagement des Trägers (Modul 18): nur Zahlen ohne Personenbezug und Gebäudedaten.</summary>
    [Description("Schulträger")]
    Schultraeger,

    /// <summary>Schulamt bzw. Bezirksregierung (Modul 19): Meldungen der Schule und Kennzahlen ohne Einzeldaten.</summary>
    Schulaufsicht,

    // abgeleitet
    Lehrkraft,
    Paedagogik,
    Unterrichtend,
    Klassenleitung,
    /// <summary>Beratungslehrkraft einer Jahrgangsstufe der Oberstufe (abgeleitet aus der Stufenzuordnung, Funktion „Beratung“).</summary>
    [Description("Beratungslehrkraft")]
    Beratung,
    [Description("Vertretung in der Stunde")]
    VertretungInStunde,
    Schueler,
    Sorgeberechtigt,
    Fachschaftsmitglied,
    /// <summary>Beschäftigte ohne pädagogische Aufgabe (Verwaltung, Hausmeister): Pläne lesen, im Notfall melden.</summary>
    [Description("Beschäftigte/r")]
    Beschaeftigt,
    /// <summary>Gewähltes Amt in einem Klassengremium (Vorsitz der Klassenpflegschaft, Klassensprecher/in): schreibt an die eigene Gruppe ohne Adressen (FA-3306).</summary>
    [Description("Gremienamt")]
    Gremienamt,
    /// <summary>Haustechnik (abgeleitet aus der Beschäftigung „Hausmeister“): Mängel, Prüffristen, Schlüssel.</summary>
    Haustechnik,

    // vergeben (FK-16): bekommt Hilferufe bei medizinischen Notfällen
    [Description("Ersthelfer/in")]
    Ersthelfer,

    // vergeben (Module 23, 28)
    [Description("Förderverein (Vorstand)")]
    Foerderverein,
    [Description("Sicherheitsbeauftragte/r")]
    Sicherheitsbeauftragte,
    [Description("Ausbildungsbeauftragte/r")]
    Ausbildungsbeauftragte,

    /// <summary>Schulbegleitung (abgeleitet aus <c>Schulbegleitung</c>, FA-705): nur für das begleitete Kind.</summary>
    Schulbegleitung,
}

/// <summary>Worauf eine Rolle wirkt.</summary>
public enum Bereichsart
{
    Schule,
    Standort,
    Jahrgang,
    Lerngruppe,
    Fachschaft,
    Person,
}

/// <summary>Von Hand vergebene Rolle mit Gültigkeit und Grund (UC-104).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(PersonId), nameof(SchuleId), nameof(Rolle), nameof(Bereichsart), nameof(BereichId))]
public class Rollenvergabe : BitemporaleVersion
{
    public Guid PersonId { get; set; }

    public Guid SchuleId { get; set; }

    public Rolle Rolle { get; set; }

    public Bereichsart Bereichsart { get; set; }

    /// <summary>Id von Jahrgang (als Zahl in <see cref="Jahrgang"/>), Lerngruppe, Fach oder Person; bei Schule = SchuleId.</summary>
    public Guid BereichId { get; set; }

    public int? Jahrgang { get; set; }
}

/// <summary>Manuelle Gruppe für Kommunikation (FK-01); abgeleitete Gruppen werden berechnet.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class ManuelleGruppe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Zweck { get; set; } = string.Empty;
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(GruppeId), nameof(PersonId))]
public class Gruppenmitgliedschaft : BitemporaleVersion
{
    public Guid GruppeId { get; set; }

    public Guid PersonId { get; set; }

    public bool Verantwortlich { get; set; }
}

/// <summary>
/// Web-Push-Abonnement eines Kontos auf einem Gerät bzw. Browser (Fahrplan I6, RFC 8030/8291). Der Endpunkt gehört dem Push-Dienst des
/// Browsers; die Nutzlast ist Ende-zu-Ende verschlüsselt. Beendet beim Abmelden oder wenn der Push-Dienst das Abo nicht mehr kennt.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Pushabonnement
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KontoId { get; set; }

    public string Endpunkt { get; set; } = string.Empty;

    /// <summary>Öffentlicher Schlüssel des Browsers (P-256, unkomprimiert, Base64url).</summary>
    public string P256dh { get; set; } = string.Empty;

    /// <summary>Authentisierungsgeheimnis des Browsers (16 Byte, Base64url).</summary>
    public string Auth { get; set; } = string.Empty;

    public DateTimeOffset Angelegt { get; set; }

    public DateTimeOffset? BeendetUm { get; set; }

    public string? Endegrund { get; set; }
}
