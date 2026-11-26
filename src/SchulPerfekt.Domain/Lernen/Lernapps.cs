using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Lernen;

/// <summary>
/// Lern-App im Katalog der Schule (UC-1412): Name, Anbieter, ob ein Vertrag zur Auftragsverarbeitung vorliegt, welche Angaben übermittelt
/// werden dürfen. Ohne Vertrag gibt es keinen Export (Datenschutz).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Lernapp
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Anbieter { get; set; } = string.Empty;

    public string Adresse { get; set; } = string.Empty;

    /// <summary>Wie die App eingebunden ist (FA-1413): Link mit Klassenliste, LTI 1.3 oder ein in SchulPerfekt gehostetes Werkzeug.</summary>
    public Einbindung Einbindung { get; set; }

    /// <summary>Paketname der Android-App (z. B. <c>org.example.lesen</c>), damit Unterrichtsprofile sie auf Schulgeräten freigeben können (FA-1510).</summary>
    public string? AndroidPaket { get; set; }
}

/// <summary>Freigabe der App durch die Schule (versioniert): Auftragsverarbeitung geprüft, übermittelte Angaben, Altersfreigabe.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(LernappId))]
public class Lernappfreigabe : BitemporaleVersion
{
    public Guid LernappId { get; set; }

    public bool AuftragsverarbeitungLiegtVor { get; set; }

    /// <summary>Vorname statt Pseudonym übermitteln (sonst nur Pseudonym und Klasse).</summary>
    public bool VornameErlaubt { get; set; }

    public int AbJahrgang { get; set; } = 1;
}

/// <summary>Freischaltung für eine Lerngruppe (UC-1412); die Mitglieder werden beim Export bzw. Abgleich zur Laufzeit gelesen.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(LernappId), nameof(LerngruppeId))]
public class Lernappnutzung : BitemporaleVersion
{
    public Guid LernappId { get; set; }

    public Guid LerngruppeId { get; set; }
}

public enum Einbindung
{
    /// <summary>Adresse und Klassenliste (CSV) – Anmeldung beim Anbieter.</summary>
    [Description("Link mit Klassenliste")]
    Link,

    /// <summary>Start aus SchulPerfekt über LTI 1.3 (SchulPerfekt ist Plattform, Pseudonym statt Klarname).</summary>
    [Description("LTI 1.3")]
    Lti13,

    /// <summary>GeoGebra, selbst gehostet (Bundle der Schule); Zustand wird beim Kind gespeichert.</summary>
    [Description("GeoGebra")]
    GeoGebra,

    /// <summary>H5P-Inhalte (.h5p), in SchulPerfekt abgespielt; Ergebnis (Punkte) wird gespeichert.</summary>
    [Description("H5P")]
    H5P,

    /// <summary>Excalidraw-Zeichenfläche, in SchulPerfekt gehostet; Zeichnung wird beim Kind gespeichert.</summary>
    [Description("Zeichenfläche (Excalidraw)")]
    Excalidraw,
}

/// <summary>LTI-1.3-Anbindung einer App (Werkzeugseite): Client-Kennung, Adresse für den Anmeldestart (OIDC) und Startadresse.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Ltiwerkzeug
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LernappId { get; set; }

    public string ClientId { get; set; } = string.Empty;

    public string DeploymentId { get; set; } = string.Empty;

    /// <summary>OIDC-Anmeldestart des Werkzeugs (third-party initiated login).</summary>
    public string LoginAdresse { get; set; } = string.Empty;

    /// <summary>Startadresse (target_link_uri) und zugleich registrierte Rücksprungadresse.</summary>
    public string ZielAdresse { get; set; } = string.Empty;
}

/// <summary>Signaturschlüssel der Schule als LTI-Plattform (RS256); der private Teil liegt nur verschlüsselt vor, der öffentliche unter /lti/jwks.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Ltischluessel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Kennung { get; set; } = string.Empty;

    public byte[] OeffentlicherSchluessel { get; set; } = [];

    public byte[] SchluesselVerschluesselt { get; set; } = [];

    public DateTimeOffset Erstellt { get; set; }
}

/// <summary>
/// Einsatz eines Werkzeugs in einer Lerngruppe (FA-1427): die Lehrkraft startet ihn aus der Stunde mit Titel, Auftrag und optionaler Vorlage
/// (GeoGebra-Datei, H5P-Paket, Zeichnung). Die Kinder öffnen ihn auf Tablet oder Rechner; ihr Stand wird bei ihnen gespeichert.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Werkzeugeinsatz
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid LernappId { get; set; }

    public Guid LerngruppeId { get; set; }

    public Guid PersonId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string Auftrag { get; set; } = string.Empty;

    /// <summary>Vorlage (Inhalt im Dateispeicher der Schule), z. B. .ggb, .h5p oder .excalidraw.</summary>
    public Guid? VorlageInhaltId { get; set; }

    public DateTimeOffset Beginn { get; set; }

    public DateTimeOffset? Ende { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Gespeicherter Stand eines Kindes: Version der Datei in seinem persönlichen Ordner, bei H5P mit Punkten.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Werkzeugabgabe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid WerkzeugeinsatzId { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public Guid PersonId { get; set; }

    public Guid DateiversionId { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public decimal? Punkte { get; set; }

    public decimal? Hoechstpunkte { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}

/// <summary>Art einer Unterrichts-App (FK-15 R1): abgeleitet aus der Einbindung, nie gespeichert.</summary>
public static class Unterrichtsapps
{
    /// <summary>Eingebaut: läuft in SchulPerfekt bzw. auf dem Schulserver, keine Daten an Dritte (FK-15 R2).</summary>
    public static bool Eingebaut(this Einbindung e) => e is Einbindung.GeoGebra or Einbindung.H5P or Einbindung.Excalidraw;
}
