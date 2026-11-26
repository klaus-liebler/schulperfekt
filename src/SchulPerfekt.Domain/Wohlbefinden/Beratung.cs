using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Wohlbefinden;

// Modul 24, zweite Ausbaustufe: Fallbearbeitung im Beratungsteam (FA-2402), Feedback an Lehrkräfte (FA-2404) und Beschwerdemanagement (FA-2405).

public enum Dringlichkeit
{
    [Description("niedrig")]
    Niedrig,
    [Description("mittel")]
    Mittel,
    [Description("hoch")]
    Hoch,
}

/// <summary>
/// Fall im Beratungsteam (UC-2402): aus einer anonymen Meldung übernommen oder direkt angelegt, mit Einschätzung, Wiedervorlage und Abschluss.
/// Eigene Vertraulichkeitsstufe (Datenkategorie Beratung): nur das Beratungsteam, nicht die Schulleitung. Das Kind ist optional (anonyme Fälle).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Beratungsfall
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>Kurzbezeichnung, möglichst ohne Namen, z. B. „Streit in der Pause 4b“.</summary>
    public string Bezeichnung { get; set; } = string.Empty;

    public Guid? KindId { get; set; }

    public Guid? KummermeldungId { get; set; }

    public Guid VerantwortlichId { get; set; }

    public Dringlichkeit Dringlichkeit { get; set; }

    public DateOnly AngelegtAm { get; set; }

    public DateOnly? Wiedervorlage { get; set; }

    public DateOnly? AbgeschlossenAm { get; set; }

    /// <summary>Übergang in einen Kinderschutzvorgang (FA-704), falls nötig.</summary>
    public Guid? KinderschutzvorgangId { get; set; }
}

public enum Beratungseintragsart
{
    [Description("Gespräch")]
    Gespraech,
    [Description("Einschätzung")]
    Einschaetzung,
    [Description("Maßnahme")]
    Massnahme,
    [Description("Notiz")]
    Notiz,
    [Description("Abschluss")]
    Abschluss,
}

/// <summary>Protokolleintrag eines Beratungsfalls; Text verschlüsselt, nicht änderbar.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Beratungseintrag
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid BeratungsfallId { get; set; }

    public Beratungseintragsart Art { get; set; }

    public byte[] Text { get; set; } = [];

    public Guid AutorId { get; set; }

    public DateTimeOffset Zeitpunkt { get; set; }
}

public enum Feedbackaspekt
{
    [Description("Ich verstehe die Erklärungen.")]
    Erklaeren = 1,
    [Description("Ich werde fair behandelt.")]
    Fairness = 2,
    [Description("Ich traue mich, Fragen zu stellen.")]
    Fragen = 3,
    [Description("Der Unterricht ist abwechslungsreich.")]
    Abwechslung = 4,
}

/// <summary>
/// Feedbackrunde einer Lehrkraft in einer ihrer Lerngruppen (UC-2404, FA-2404): Ergebnisse sieht nur die Lehrkraft, die Schulleitung nur nach
/// ausdrücklicher Freigabe durch die Lehrkraft. Ab Jahrgang 3, höchstens 14 Tage offen.
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Feedbackrunde
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid LehrkraftId { get; set; }

    public Guid LerngruppeId { get; set; }

    public DateOnly Beginn { get; set; }

    public DateOnly Ende { get; set; }

    public bool FuerSchulleitungFreigegeben { get; set; }
}

/// <summary>Eine anonyme Feedbackantwort: nur Runde, Tag und optional ein kurzer Wunsch – ohne Person; zufällige Kennung.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Feedbackantwort
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid FeedbackrundeId { get; set; }

    public DateOnly Tag { get; set; }

    public string? Wunsch { get; set; }
}

/// <summary>Wert einer Antwort zu einem Aspekt (1 = stimmt gar nicht … 4 = stimmt genau).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Feedbackwert
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid FeedbackantwortId { get; set; }

    public Feedbackaspekt Aspekt { get; set; }

    public int Wert { get; set; }
}

/// <summary>Dass ein Kind an der Runde teilgenommen hat – ohne Verweis auf die Antwort.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Feedbackteilnahme
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid FeedbackrundeId { get; set; }

    public Guid PersonId { get; set; }
}

public enum Beschwerdekanal
{
    Telefon,
    [Description("E-Mail")]
    EMail,
    Brief,
    [Description("persönlich")]
    Persoenlich,
    App,
}

/// <summary>
/// Beschwerde von Eltern oder Dritten (UC-2406, FA-2405): Eingang, Zuständigkeit, Frist und Antwort. „Überfällig“ wird zur Laufzeit abgeleitet
/// und erscheint bei der Schulleitung (Eskalation).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Beschwerde
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public DateOnly Eingang { get; set; }

    public Beschwerdekanal Kanal { get; set; }

    /// <summary>Name, wie angegeben; bei bekannten Eltern zusätzlich die Person.</summary>
    public string Absender { get; set; } = string.Empty;

    public Guid? AbsenderPersonId { get; set; }

    public string Betreff { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;

    public Guid ZustaendigId { get; set; }

    public DateOnly Frist { get; set; }

    public string? Antwort { get; set; }

    public DateOnly? BeantwortetAm { get; set; }

    public Guid VorgangId { get; set; }
}
