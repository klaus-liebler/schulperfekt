using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Klassenbuch;

/// <summary>Klassenbuchseite einer Stundeninstanz (FK-07). Korrektur = neuer Eintrag mit Verweis und Grund.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Stundeneintrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid StundeninstanzId { get; set; }

    public string Thema { get; set; } = string.Empty;

    public string? Material { get; set; }

    public string? Bemerkung { get; set; }

    public Guid PersonId { get; set; }

    public Guid VorgangId { get; set; }

    /// <summary>Dieser Eintrag ersetzt den genannten (Korrektur mit Grund im Vorgang).</summary>
    public Guid? KorrigiertId { get; set; }
}

public enum Aufgabenart
{
    Hausaufgabe,
    Langzeitaufgabe,
    [Description("Lern-App-Aufgabe")]
    LernAppAufgabe,
}

/// <summary>Hausaufgabe als eigener Gegenstand (FK-07, vorbereitet für Langzeit- und Lern-App-Aufgaben).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class AufgabeAnLerngruppe
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid LerngruppeId { get; set; }

    public Guid? StundeninstanzId { get; set; }

    public Aufgabenart Art { get; set; }

    public string Text { get; set; } = string.Empty;

    public DateOnly? Frist { get; set; }

    public int? AufwandMinuten { get; set; }

    public string Quelle { get; set; } = "SchulPerfekt";

    public string? ExterneKennung { get; set; }

    public decimal? Zielwert { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Zwischenstand einer Aufgabe je Person (Phase 2; Fortschritt wird berechnet, R10).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Zwischenstand
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid AufgabeId { get; set; }

    public Guid PersonId { get; set; }

    public decimal Wert { get; set; }

    public string Quelle { get; set; } = string.Empty;

    public DateTimeOffset Zeitpunkt { get; set; }
}

/// <summary>Anwesenheitserfassung einer Stunde: Grundannahme „alle anwesend“ plus Beobachtungen (R1). Gerätezeit für Offline (R4).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Anwesenheitserfassung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid StundeninstanzId { get; set; }

    public Guid PersonId { get; set; }

    public string? Geraet { get; set; }

    public DateTimeOffset Geraetezeit { get; set; }

    public DateTimeOffset Eingangszeit { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Beobachtungsart
{
    Anwesend,
    Abwesend,
    Verspaetet,
    [Description("vorzeitig gegangen")]
    VorzeitigGegangen,
    [Description("anwesend, nicht teilnehmend")]
    AnwesendNichtTeilnehmend,
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Beobachtung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid ErfassungId { get; set; }

    public Guid PersonId { get; set; }

    public Beobachtungsart Art { get; set; }

    public int? Minuten { get; set; }

    public TimeOnly? Uhrzeit { get; set; }
}

/// <summary>Nachgereichte Entschuldigung (UC-505). Entscheidung der Klassenleitung als eigenes Ereignis.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Entschuldigung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid KindId { get; set; }

    public DateOnly Von { get; set; }

    public DateOnly Bis { get; set; }

    public bool Attest { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Bemerkung { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Entschuldigungsentscheidung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid EntschuldigungId { get; set; }

    public bool Angenommen { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Wöchentliche Abzeichnung der Klassenleitung (UC-508).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Abzeichnung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid KlasseId { get; set; }

    public DateOnly Wochenbeginn { get; set; }

    public Guid PersonId { get; set; }

    public Guid VorgangId { get; set; }
}

public enum Befreiungsart
{
    Sport,
    Schwimmen,
    Religion,
}

/// <summary>Befreiung mit Zeitraum (z. B. Sport mit Attest) als Erklärung (UC-503).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(KindId), nameof(Art))]
public class Befreiung : BitemporaleVersion
{
    public Guid KindId { get; set; }

    public Befreiungsart Art { get; set; }

    public Guid? FachId { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public string? Nachweis { get; set; }
}

public enum Veranstaltungsart
{
    Ausflug,
    Klassenfahrt,
    [Description("Schulfest bzw. Feier")]
    Schulfest,
    Wettbewerb,
    Sonstiges,
}

/// <summary>
/// Schulische Veranstaltung (Ausflug, Fahrt, Fest, Wettbewerb; FA-903, Wirkungskette W6) mit Teilnehmenden – Erklärung „schulisch veranlasst“
/// im Klassenbuch. Genehmigt die Schulleitung, gehen Elternbrief mit Zusage/Absage und die Abwesenheit der Begleitung (für die Vertretung) raus.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class SchulischeVeranstaltung
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public string Bezeichnung { get; set; } = string.Empty;

    public DateOnly Von { get; set; }

    public DateOnly Bis { get; set; }

    public Veranstaltungsart Art { get; set; }

    /// <summary>Lerngruppe, die teilnimmt (null: Teilnehmende einzeln).</summary>
    public Guid? LerngruppeId { get; set; }

    public string Ort { get; set; } = string.Empty;

    /// <summary>Kosten je Kind in Euro (Obergrenze laut Fahrtenkonzept ⚑).</summary>
    public decimal? KostenJeKind { get; set; }

    /// <summary>Elternbrief mit Zusage/Absage (entsteht mit der Genehmigung).</summary>
    public Guid? NachrichtId { get; set; }

    public Guid ErstelltDurchId { get; set; }

    public Guid? GenehmigtDurchId { get; set; }

    /// <summary>Auf öffentlichen Monitoren (Foyer) unter „Demnächst“ zeigen (FA-911); sonst nur im Lehrerzimmer.</summary>
    public bool Oeffentlich { get; set; }
}

/// <summary>Begleitende Beschäftigte einer Veranstaltung (wirkt als Abwesenheit „Fahrt“ auf die Vertretungsplanung).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VeranstaltungId), nameof(PersonId))]
public class Veranstaltungsbegleitung : BitemporaleVersion
{
    public Guid VeranstaltungId { get; set; }

    public Guid PersonId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Bitemporal, nameof(VeranstaltungId), nameof(PersonId))]
public class Veranstaltungsteilnahme : BitemporaleVersion
{
    public Guid VeranstaltungId { get; set; }

    public Guid PersonId { get; set; }
}
