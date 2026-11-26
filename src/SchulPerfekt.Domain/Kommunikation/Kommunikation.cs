using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Domain.Kommunikation;

public enum Schuelerabwesenheitsart
{
    Krank,
    Sonstiges,
}

/// <summary>Krankmeldung bzw. Abwesenheitsmeldung für ein Kind (FK-08) – eine Erklärung für das Klassenbuch.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Schuelerabwesenheit
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public Guid GemeldetDurchId { get; set; }
}

/// <summary>Zeitraum und Art der Meldung, versioniert (verlängern, früher gesund, zurückziehen = beenden).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(SchuelerabwesenheitId))]
public class Schuelerabwesenheitszeitraum : BitemporaleVersion
{
    public Guid SchuelerabwesenheitId { get; set; }

    public Schuelerabwesenheitsart Art { get; set; }

    public int? AbStunde { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Bemerkung { get; set; }

    public DateOnly LetzterTag => (GueltigBis ?? DateOnly.MaxValue).AddDays(-1);
}

/// <summary>Kenntnisnahme einer Meldung durch Klassenleitung/Lehrkraft, für Eltern sichtbar (FA-818).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Meldungskenntnisnahme
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuelerabwesenheitId { get; set; }

    public Guid PersonId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}

/// <summary>Beurlaubungsantrag (UC-802). Zuständige Rolle wird beim Antrag berechnet und gespeichert (Begründung für die Zuständigkeit).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Beurlaubungsantrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public DateOnly Von { get; set; }

    /// <summary>Letzter Tag (inklusive).</summary>
    public DateOnly Bis { get; set; }

    public string Anlass { get; set; } = string.Empty;

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Text { get; set; }

    public Identitaet.Rolle ZustaendigeRolle { get; set; }

    public string Zustaendigkeitsgrund { get; set; } = string.Empty;

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Beurlaubungsentscheidung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AntragId { get; set; }

    public bool Genehmigt { get; set; }

    public string Begruendung { get; set; } = string.Empty;

    public Guid? BescheidId { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Wichtigkeit
{
    Info,
    Wichtig,
    Dringend,
}

public enum Bestaetigungsregel
{
    Keine,
    [Description("mindestens ein Sorgeberechtigter")]
    MindestensEinSorgeberechtigter,
    [Description("alle Sorgeberechtigten")]
    AlleSorgeberechtigten,
    [Description("Schüler/in selbst")]
    SchuelerSelbst,
}

public enum Bestaetigungsart
{
    Gelesen,
    [Description("Zusage/Absage")]
    ZusageAbsage,
    Auswahl,
    Einwilligung,
}

/// <summary>Elternbrief oder Mitteilung; ab Versand eingefroren (F6).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Nachricht
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>Absender; <c>null</c> bei Automatik (Nachfrage, Erinnerung).</summary>
    public Guid? AbsenderPersonId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string Inhalt { get; set; } = string.Empty;

    public Wichtigkeit Wichtigkeit { get; set; }

    public Bestaetigungsregel Bestaetigungsregel { get; set; }

    public Bestaetigungsart Bestaetigungsart { get; set; }

    public DateOnly? Frist { get; set; }

    /// <summary>Erinnerung nach so vielen Tagen an Pflichtige mit offenem Stand (R9); <c>null</c> = keine.</summary>
    public int? ErinnerungNachTagen { get; set; }

    /// <summary>Bei Einwilligung: Zweck und Textversion.</summary>
    public Guid? EinwilligungstextId { get; set; }

    /// <summary>Automatische Nachfrage bei unerklärtem Fehlen (FK-07 R6) statt Elternbrief.</summary>
    public bool IstNachfrage { get; set; }

    public DateTimeOffset? Versandzeitpunkt { get; set; }

    public Guid VorgangId { get; set; }

    public Guid? VersandVorgangId { get; set; }

    /// <summary>Rahmen des Briefs; der Inhalt ist bereinigtes HTML aus dem Editor (ältere Nachrichten: reiner Text).</summary>
    public Briefgestaltung Gestaltung { get; set; }
}

/// <summary>Gestaltung eines Elternbriefs (fester Rahmen): schlicht, mit Schulbriefkopf oder mit jahreszeitlichem Motiv.</summary>
public enum Briefgestaltung
{
    Schlicht,
    Schulbriefkopf,
    [System.ComponentModel.Description("Weihnachten")]
    Weihnachten,
    [System.ComponentModel.Description("Frühling")]
    Fruehling,
    Sommer,
}

public enum Zielart
{
    Lerngruppe,
    Jahrgang,
    Schule,
    Kind,
    Kollegium,
}

/// <summary>Zielgruppe einer Nachricht als Ausdruck über Kinder (normalisiert).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Nachrichtenziel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid NachrichtId { get; set; }

    public Zielart Art { get; set; }

    public Guid? LerngruppeId { get; set; }

    public int? Jahrgang { get; set; }

    public Guid? KindId { get; set; }
}

/// <summary>Antwortmöglichkeit bei Bestätigungsart „Auswahl“ (z. B. Nachfrage: krank / unterwegs / weiß nicht).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Antwortoption
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid NachrichtId { get; set; }

    public int Nummer { get; set; }

    public string Text { get; set; } = string.Empty;
}

/// <summary>
/// Beim Versand eingefrorene Zuordnung Nachricht × Kind × empfangende Person (F6). Bei Familienänderung werden nur offene Pflichten neu
/// berechnet (R8): entfallene bekommen <see cref="EntfallenDurchId"/>, neu Befugte eine neue Zeile.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Empfaengerzuordnung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid NachrichtId { get; set; }

    public Guid KindId { get; set; }

    public Guid? PersonId { get; set; }

    public Guid? OrganisationId { get; set; }

    /// <summary>Befugnisgrundlage, z. B. „gemeinsames Sorgerecht“ oder „volljährig“.</summary>
    public string Befugnisgrundlage { get; set; } = string.Empty;

    public Guid? HaushaltId { get; set; }

    public bool Pflichtig { get; set; }

    public Guid VorgangId { get; set; }

    public Guid? EntfallenDurchId { get; set; }
}

public enum Zustellkanal
{
    Portal,
    Push,
    Mail,
    Papier,
    Sms,
}

public enum Zustellstatus
{
    Zugestellt,
    Gelesen,
    Fehlgeschlagen,
    Gedruckt,
}

/// <summary>Eine Zustellung an eine Person, ggf. für mehrere Kinder zusammengefasst (FA-815).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Zustellung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid NachrichtId { get; set; }

    public Guid? PersonId { get; set; }

    public Guid? OrganisationId { get; set; }

    public Zustellkanal Kanal { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }

    public Guid? PostausgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class ZustellungEmpfaenger
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid ZustellungId { get; set; }

    public Guid EmpfaengerzuordnungId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Zustellstatuswechsel
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid ZustellungId { get; set; }

    public Zustellstatus Status { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}

public enum Rueckkanal
{
    Portal,
    Papier,
    Telefon,
}

/// <summary>Bestätigung je Nachricht, Kind und Person (R6: Stand wird berechnet).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Bestaetigung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid NachrichtId { get; set; }

    public Guid KindId { get; set; }

    public Guid PersonId { get; set; }

    /// <summary>Antwort: „gelesen“, „zusage“, „absage“, Nummer der Antwortoption oder „einwilligung“/„ablehnung“.</summary>
    public string Antwort { get; set; } = string.Empty;

    public Rueckkanal Kanal { get; set; }

    public string Befugnisgrundlage { get; set; } = string.Empty;

    public Guid VorgangId { get; set; }
}

/// <summary>Zweck einer Einwilligung (z. B. Fotos in der Klassenliste).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Einwilligungszweck
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Schluessel { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public Bestaetigungsregel Regel { get; set; } = Bestaetigungsregel.AlleSorgeberechtigten;

    /// <summary>Telefonische Einwilligung zulässig (R10 ⚑ prüfen).</summary>
    public bool TelefonErlaubt { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Eingefroren)]
public class Einwilligungstext
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid ZweckId { get; set; }

    public int Version { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateOnly GueltigAb { get; set; }
}

/// <summary>Einwilligung bzw. Widerruf einer Person für ein Kind zu genau einer Textversion.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindId), nameof(ZweckId), nameof(ErteiltDurchId))]
[Schutzstufe(Schutzstufe.Sensibel)]
public class Einwilligung : BitemporaleVersion
{
    public Guid KindId { get; set; }

    public Guid ZweckId { get; set; }

    public Guid TextId { get; set; }

    public bool Erteilt { get; set; }

    public Guid ErteiltDurchId { get; set; }

    public Rueckkanal Kanal { get; set; }
}

/// <summary>Kontaktänderung aus dem Elternportal als Antrag (UC-809, FA-810).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Kontaktaenderungsantrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid PersonId { get; set; }

    public Kontaktart Art { get; set; }

    public string NeuerWert { get; set; } = string.Empty;

    public Kontaktverwendung Verwendung { get; set; }

    public Guid VorgangId { get; set; }

    public bool? Uebernommen { get; set; }

    public Guid? EntscheidungVorgangId { get; set; }
}
