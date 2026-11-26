using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Dokumente;

public enum Dokumentart
{
    Schulbescheinigung,
    [Description("Bescheid Beurlaubung")]
    BescheidBeurlaubung,
    Elternbrief,
    Zugangsbrief,
    [Description("Bericht Trockenlauf")]
    BerichtTrockenlauf,
    [Description("Aufnahmebescheid")]
    BescheidAufnahme,
    Losprotokoll,
    Probesignatur,
    Unfallanzeige,
    [Description("Bericht Notfall bzw. Übung")]
    Notfallbericht,
    [Description("Meldung an die Schulaufsicht")]
    Aufsichtsmeldung,
    Zeugnis,
    [Description("Warnung Versetzungsgefährdung")]
    Leistungswarnung,
    [Description("Förderplan")]
    Foerderplan,
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Dokumentvorlage
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Dokumentart Art { get; set; }
}

/// <summary>Text der Vorlage mit Platzhaltern ({Kind.Name}, {Schule.Name} …), versioniert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VorlageId), nameof(Sprache))]
public class Dokumentvorlagenversion : BitemporaleVersion
{
    public Guid VorlageId { get; set; }

    public string Sprache { get; set; } = "de";

    public string Titel { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}

/// <summary>
/// Erzeugtes Dokument: aufgelöster Text, PDF und SHA-256; wird nie verändert (FK-09 R5). Neuausstellung nur bewusst mit Grund.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Dokument
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Dokumentart Art { get; set; }

    public Guid? VorlagenversionId { get; set; }

    public string Bezugsart { get; set; } = string.Empty;

    public Guid BezugId { get; set; }

    public DateOnly Stichtag { get; set; }

    public string Titel { get; set; } = string.Empty;

    /// <summary>Aufgelöster Text zum Stichtag.</summary>
    public string Inhalt { get; set; } = string.Empty;

    public byte[] Pdf { get; set; } = [];

    /// <summary>SHA-256 des PDF (hex).</summary>
    public string Pruefsumme { get; set; } = string.Empty;

    /// <summary>Zugang zur Übersetzungs- und Prüfseite ohne Anmeldung (befristet, R6).</summary>
    public string Pruefcode { get; set; } = string.Empty;

    public DateOnly Archivfrist { get; set; }

    public Guid? NeuausstellungVonId { get; set; }

    public Ausfuehrungskontext Kontext { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Schuleigene Zertifizierungsstelle (architektur.md „Signatur“). Ausstellerschlüssel verschlüsselt, verlässt den Server nicht.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SchuleId))]
public class Zertifizierungsstelle : BitemporaleVersion
{
    public Guid SchuleId { get; set; }

    public byte[] Zertifikat { get; set; } = [];

    public byte[] SchluesselVerschluesselt { get; set; } = [];

    public string Name { get; set; } = string.Empty;
}

/// <summary>Zertifikat einer Person je Gerät/Browser (R12). Der private Schlüssel liegt nur im Browser (WebCrypto, nicht exportierbar).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Nutzerzertifikat
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid PersonId { get; set; }

    public string Geraetebezeichnung { get; set; } = string.Empty;

    /// <summary>Öffentlicher Schlüssel (SubjectPublicKeyInfo, DER).</summary>
    public byte[] OeffentlicherSchluessel { get; set; } = [];

    public byte[] Zertifikat { get; set; } = [];

    public string Seriennummer { get; set; } = string.Empty;

    public DateTimeOffset GueltigVon { get; set; }

    public DateTimeOffset GueltigBis { get; set; }

    public Ausfuehrungskontext Kontext { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Sperrung eines Zertifikats; frühere Signaturen bleiben gültig (R15).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Zertifikatsperre
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid ZertifikatId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Schulsiegel für automatische Ausgänge (FA-2111), Schlüssel nur auf dem Server.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SchuleId))]
public class Schulsiegel : BitemporaleVersion
{
    public Guid SchuleId { get; set; }

    public byte[] Zertifikat { get; set; } = [];

    public byte[] SchluesselVerschluesselt { get; set; } = [];
}

public enum Signaturart
{
    Persoenlich,
    Schulsiegel,
    Uebung,
}

/// <summary>Signatur über den Prüfwert (SHA-256) eines eingefrorenen Dokuments, einer Nachricht oder eines Ausgangs.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Signatur
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Gegenstandsart { get; set; } = string.Empty;

    public Guid GegenstandId { get; set; }

    public Signaturart Art { get; set; }

    public Guid? NutzerzertifikatId { get; set; }

    public Guid? SchulsiegelId { get; set; }

    /// <summary>SHA-256 des signierten Inhalts (hex).</summary>
    public string Pruefwert { get; set; } = string.Empty;

    /// <summary>ECDSA-Signatur (IEEE P1363, wie WebCrypto sie liefert).</summary>
    public byte[] Signaturwert { get; set; } = [];

    public DateTimeOffset Zeitpunkt { get; set; }

    /// <summary>Funktion der signierenden Person für die Prüfseite (R16), z. B. „Klassenleitung 2b“.</summary>
    public string Funktion { get; set; } = string.Empty;
}
