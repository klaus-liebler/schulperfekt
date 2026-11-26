using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Geraete;

public enum Eigentumsmodell
{
    Schulgeraet,
    Leihgeraet,
    Privatgeraet,
}

/// <summary>Betriebssystem des Geräts; im Endausbau gleichrangig, umgesetzt zuerst Android (Entscheidung Klaus, 22.11.2026).</summary>
public enum Plattform
{
    Android,
    [Description("iOS/iPadOS")]
    Ios,
    Windows,
}

/// <summary>Verwaltetes Android-Gerät (architektur.md „Geräteverwaltung Android“, FA-1501, FA-1521).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Geraet
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    public Eigentumsmodell Eigentumsmodell { get; set; }

    /// <summary>Gerätezertifikat (DER), ausgestellt von der Schul-CA bei der Einrichtung.</summary>
    public byte[]? Zertifikat { get; set; }

    public string? Seriennummer { get; set; }

    /// <summary>Prüfwert des Geräte-Tokens für die Verbindung (zusätzlich zum Zertifikat, für den Emulator-Test ohne mTLS).</summary>
    public string? TokenPruefwert { get; set; }

    /// <summary>Letzter Abruf der Richtlinie durch das Gerät (Betriebswert, nicht versioniert; Grundlage für „Geräte ohne Kontakt“, FA-1517).</summary>
    public DateTimeOffset? LetzterKontakt { get; set; }

    /// <summary>Inventarnummer der Schule bzw. des Trägers (Etikett mit QR-Code, FA-1531).</summary>
    public string? Inventarnummer { get; set; }

    public string? Modell { get; set; }

    public Plattform Plattform { get; set; }

    /// <summary>Ausgesondert (defekt, verkauft, entsorgt): erscheint nicht mehr in Auswahlen; Befehle sind nicht mehr möglich (FA-1531).</summary>
    public DateOnly? AusgesondertAm { get; set; }
}

/// <summary>Gerätekoffer bzw. Pool (z. B. „Koffer 3 – Jahrgang 3“), optional einer Lerngruppe zugeordnet (FA-1531).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Geraetepool
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Name { get; set; } = string.Empty;
}

/// <summary>Zuordnung des Geräts zu einer Person bzw. Klasse, versioniert (Ausgabe, Rückgabe).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(GeraetId))]
public class Geraetezuordnung : BitemporaleVersion
{
    public Guid GeraetId { get; set; }

    public Guid? PersonId { get; set; }

    public Guid? LerngruppeId { get; set; }

    /// <summary>Gerät gehört zu einem Koffer bzw. Pool (statt oder zusätzlich zu Person bzw. Lerngruppe).</summary>
    public Guid? GeraetepoolId { get; set; }
}

/// <summary>Einmaliger Einrichtungscode für die QR-Code-Einrichtung (nur Prüfwert gespeichert).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Einrichtungscode
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Pruefwert { get; set; } = string.Empty;

    public string Bezeichnung { get; set; } = string.Empty;

    public Eigentumsmodell Eigentumsmodell { get; set; }

    public DateTimeOffset Ablauf { get; set; }

    public Guid? EingeloestFuerGeraetId { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Massenaufnahme (FA-1532): Code einer Lieferung gilt für alle erwarteten Geräte (Seriennummer muss passen), nicht nur für eines.</summary>
    public Guid? GeraetelieferungId { get; set; }
}

/// <summary>Lieferung neuer Geräte (Lieferschein bzw. CSV der Seriennummern, FA-1532) mit Ziel (Koffer oder Lerngruppe) und Eigentumsmodell.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Geraetelieferung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Lieferschein { get; set; } = string.Empty;

    public string Modell { get; set; } = string.Empty;

    public Plattform Plattform { get; set; }

    public Eigentumsmodell Eigentumsmodell { get; set; }

    public Guid? GeraetepoolId { get; set; }

    public Guid? LerngruppeId { get; set; }

    public DateOnly Eingang { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Erwartetes Gerät einer Lieferung; nach der Einrichtung verweist es auf das Gerät.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Geraeteerwartung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid GeraetelieferungId { get; set; }

    public string Seriennummer { get; set; } = string.Empty;

    public string Inventarnummer { get; set; } = string.Empty;

    public Guid? GeraetId { get; set; }
}

public enum Massenaktion
{
    [Description("zurücksetzen (Werkszustand)")]
    Zuruecksetzen,
    Sperren,
    Entsperren,
    [Description("Rückgabe erfassen und zurücksetzen")]
    Rueckgabe,
    [Description("einem Koffer zuordnen")]
    KofferZuordnen,
    [Description("einer Lerngruppe zuordnen")]
    LerngruppeZuordnen,
    Aussondern,
    [Description("Inventur (Kontakt prüfen)")]
    Inventur,
}

public enum Massenauftragsstatus
{
    [Description("wartet auf Freigabe")]
    WartetAufFreigabe,
    [Description("läuft")]
    Laeuft,
    Abgeschlossen,
    Abgelehnt,
}

/// <summary>
/// Massenaktion für viele Geräte (FA-1530): Auswahl, Aktion, Bestätigung durch Eingabe der Zahl, ab der Schwelle Vier-Augen-Freigabe; ausgeführt als
/// Hintergrundauftrag in Wellen mit Stand je Gerät.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Massenauftrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Massenaktion Aktion { get; set; }

    /// <summary>Ziel bei Zuordnungen (Koffer bzw. Lerngruppe) oder Sperrtext.</summary>
    public string? Parameter { get; set; }

    public string Titel { get; set; } = string.Empty;

    public Massenauftragsstatus Status { get; set; }

    public int Wellengroesse { get; set; } = 50;

    public Guid ErstelltDurchId { get; set; }

    public Guid? FreigegebenDurchId { get; set; }

    public DateTimeOffset? Abgeschlossen { get; set; }
}

public enum Massenschrittstatus
{
    Offen,
    [Description("Befehl erteilt – wartet auf das Gerät")]
    Erteilt,
    Erledigt,
    [Description("übersprungen")]
    Uebersprungen,
    Fehler,
}

/// <summary>Ein Gerät im Massenauftrag mit Stand, Versuchen und Hinweis (z. B. „nicht eingerichtet“); der Befehl ist verknüpft.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Massenauftragsgeraet
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid MassenauftragId { get; set; }

    public Guid GeraetId { get; set; }

    public int Welle { get; set; }

    public Massenschrittstatus Status { get; set; }

    public int Versuche { get; set; }

    public string? Hinweis { get; set; }

    public Guid? GeraetebefehlId { get; set; }
}

public enum Geraetebefehlsart
{
    Sperren,
    Entsperren,
    Pruefungsmodus,
    [Description("Prüfungsmodus beenden")]
    PruefungsmodusEnde,
    Zuruecksetzen,
    [Description("Bildschirm senden")]
    BildschirmSenden,
    [Description("Bildschirm zeigen")]
    BildschirmZeigen,
    [Description("Bildschirmübertragung beenden")]
    BildschirmEnde,
    /// <summary>Adresse im Browser öffnen (Podium-Runde mit Konto, FA-1426); Parameter = Adresse.</summary>
    [Description("Adresse öffnen")]
    AdresseOeffnen,
}

/// <summary>Befehl an ein Gerät (Fernsperre, Prüfungsmodus, Zurücksetzen bei Rückgabe) mit Ausführungsmeldung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Geraetebefehl
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid GeraetId { get; set; }

    public Geraetebefehlsart Art { get; set; }

    public string? Parameter { get; set; }

    public Guid VorgangId { get; set; }

    public DateTimeOffset Erteilt { get; set; }

    public DateTimeOffset? Ausgefuehrt { get; set; }
}

/// <summary>Ist-Stand, den das Gerät zurückmeldet (Abweichungen erscheinen im Geräte-Dashboard).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Geraetemeldung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid GeraetId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public string RichtlinienPruefwert { get; set; } = string.Empty;

    public bool DeviceOwner { get; set; }

    public bool Gesperrt { get; set; }

    public bool Kiosk { get; set; }

    public string? AndroidVersion { get; set; }

    public string? AppVersion { get; set; }
}

public enum Bildschirmrichtung
{
    /// <summary>Lehrkraft (oder ein weitergegebener Schülerbildschirm) erscheint im Vollbild auf den Geräten der Lerngruppe (FA-1526 a).</summary>
    [Description("an die Klasse")]
    AnDieKlasse,

    /// <summary>Schülergeräte senden ihren Bildschirm an die Lehrkraft (Kachelansicht, FA-1526 b).</summary>
    [Description("an die Lehrkraft")]
    AnDieLehrkraft,
}

/// <summary>
/// Bildschirmübertragung während einer Unterrichtsstunde (FA-1526, FA-1528). Bildinhalte werden nie gespeichert, nur im Arbeitsspeicher
/// weitergereicht; gespeichert wird nur wer, wann, welche Lerngruppe und welche Geräte.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Bildschirmuebertragung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Bildschirmrichtung Richtung { get; set; }

    /// <summary>Lehrkraft, die die Übertragung gestartet hat.</summary>
    public Guid PersonId { get; set; }

    public Guid LerngruppeId { get; set; }

    /// <summary>Stunde laut Plan; leer, wenn die Lehrkraft ohne Plan mit Begründung gestartet hat (NFA-21).</summary>
    public Guid? StundeninstanzId { get; set; }

    /// <summary>Begründung, wenn der Plan keine eigene Stunde mit der Lerngruppe zeigt (z. B. kurzfristige Vertretung); die Schulleitung erhält einen Hinweis.</summary>
    public string? GrundOhnePlan { get; set; }

    /// <summary>Bei „an die Klasse“: weitergegebener Schülerbildschirm aus einer laufenden Übertragung „an die Lehrkraft“ (sonst Bildschirm der Lehrkraft).</summary>
    public Guid? QuellUebertragungId { get; set; }

    public Guid? QuellGeraetId { get; set; }

    public DateTimeOffset Beginn { get; set; }

    /// <summary>Ende der Stunde: danach endet die Übertragung automatisch (FA-1528).</summary>
    public DateTimeOffset Ende { get; set; }

    public DateTimeOffset? BeendetUm { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Beteiligtes Gerät einer Bildschirmübertragung (Quelle bei „an die Lehrkraft“, Ziel bei „an die Klasse“).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Bildschirmteilnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid BildschirmuebertragungId { get; set; }

    public Guid GeraetId { get; set; }
}
