using System.ComponentModel;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Podium;

// Podium – Audience-Response im Unterricht (FA-1407, FA-1421 ff.). Spiellogik, Leinwand und Ablauf stammen aus „Podium“ von Klaus Liebler (MIT-Lizenz,
// Herkunft in podium/HERKUNFT.md); Quizze und Ergebnisse liegen normalisiert in der SchulPerfekt-Datenbank.

/// <summary>Quiz einer Lehrkraft (Fragen in <see cref="Quizfrage"/>). Ein Quiz mit gespielten Runden wird nicht mehr geändert, nur kopiert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Quiz
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    /// <summary>Lehrkraft, der das Quiz gehört; andere Lehrkräfte der Schule können es kopieren, wenn es geteilt ist.</summary>
    public Guid BesitzerPersonId { get; set; }

    public string Titel { get; set; } = string.Empty;

    public string Beschreibung { get; set; } = string.Empty;

    public Guid? FachId { get; set; }

    /// <summary>Im Kollegium sichtbar (zum Kopieren und Spielen).</summary>
    public bool Geteilt { get; set; }

    /// <summary>Herkunft beim Import (z. B. „Podium-Export“), sonst leer.</summary>
    public string? Herkunft { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Quizfrage
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid QuizId { get; set; }

    public int Reihenfolge { get; set; }

    public string Text { get; set; } = string.Empty;

    /// <summary>Antwortzeit in Sekunden (5 bis 240).</summary>
    public int Sekunden { get; set; } = 20;

    /// <summary>Punktefaktor: 0 = ohne Punkte, 1 = normal, 2 = doppelt.</summary>
    public int Punktefaktor { get; set; } = 1;

    /// <summary>Fragetyp; bei <see cref="Quizfragenart.Reihenfolge"/> ist die Reihenfolge der Antwortoptionen die richtige.</summary>
    public Quizfragenart Art { get; set; }

    /// <summary>Optional: Erklärung, die mit der Lösung auf Leinwand und Geräten erscheint (Markdown).</summary>
    public string Erklaerung { get; set; } = string.Empty;

    /// <summary>Optional: Notizen der Lehrkraft, nur auf der Fernbedienung sichtbar.</summary>
    public string Notizen { get; set; } = string.Empty;

    /// <summary>Schätzfrage: richtiger Wert, Toleranz (± absolut) und Einheit; sonst leer.</summary>
    public double? Wert { get; set; }

    public double? Toleranz { get; set; }

    public string Einheit { get; set; } = string.Empty;
}

/// <summary>Fragetypen (wie Podium: choice, estimate, order).</summary>
public enum Quizfragenart
{
    /// <summary>2 bis 6 Antworten, mindestens eine richtig (auch Wahr/Falsch).</summary>
    Auswahl,

    /// <summary>Zahl schätzen; richtig innerhalb der Toleranz.</summary>
    [Description("Schätzfrage")]
    Schaetzfrage,

    /// <summary>2 bis 6 Elemente in die richtige Reihenfolge bringen (gemischt angezeigt).</summary>
    Reihenfolge,
}

/// <summary>
/// Bild in einer Quizfrage oder Antwort (Markdown <c>![…](api/media/&lt;Schluessel&gt;.&lt;endung&gt;)</c>). Inhalt einmal je Schule in
/// <see cref="Dateien.Dateiinhalt"/>; abrufbar über den nicht erratbaren Schlüssel auch für Geräte ohne Anmeldung (Spitznamen-Runden).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Quizbild
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid BesitzerPersonId { get; set; }

    /// <summary>32 Hexadezimalzeichen und Endung, z. B. „3f…a1.png“.</summary>
    public string Schluessel { get; set; } = string.Empty;

    public string Inhaltstyp { get; set; } = string.Empty;

    public Guid DateiinhaltId { get; set; }

    public Guid VorgangId { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Quizantwortoption
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid QuizfrageId { get; set; }

    public int Reihenfolge { get; set; }

    public string Text { get; set; } = string.Empty;

    public bool Richtig { get; set; }
}

public enum Quizteilnahmeart
{
    /// <summary>Alle Kinder der Lerngruppe nehmen mit ihrem SchulPerfekt-Konto teil; Ergebnisse können als Lernzielkontrolle übernommen werden.</summary>
    [Description("Pflichtteilnahme mit Konto")]
    MitKonto,

    /// <summary>Beitritt per QR-Code oder PIN mit Spitzname; Ergebnisse nur anonym je Frage.</summary>
    [Description("Spitzname per QR/PIN, anonym")]
    Pseudonym,
}

/// <summary>
/// Gespielte Runde: wer sie wann für welche Lerngruppe gestartet hat, in welcher Teilnahmeart. Die PIN gilt nur, solange die Runde
/// läuft, und wird nicht gespeichert. Eine Runde ohne Quiz ist eine Live-Fragerunde (nur Blitzfragen).
/// </summary>
[Zeitlichkeit(Zeitlichkeitsart.Stammsatz)]
public class Quizrunde
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid SchuleId { get; set; }

    public Guid? QuizId { get; set; }

    public Guid? LerngruppeId { get; set; }

    public Guid PersonId { get; set; }

    public Quizteilnahmeart Teilnahmeart { get; set; }

    public DateTimeOffset Beginn { get; set; }

    public DateTimeOffset? Ende { get; set; }

    /// <summary>Als Lernzielkontrolle ins Notenbuch übernommen (nur mit Konto).</summary>
    public Guid? LeistungsnachweisId { get; set; }

    public Guid VorgangId { get; set; }
}

/// <summary>Antwort auf eine Quizfrage. Mit Konto: Person; mit Spitzname: ohne Person (anonym). Richtig/falsch und Punkte werden berechnet.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Quizantwort
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid QuizrundeId { get; set; }

    public Guid QuizfrageId { get; set; }

    [Schutzstufe(Schutzstufe.Sensibel)]
    public Guid? PersonId { get; set; }

    /// <summary>Antwortzeit in Millisekunden seit Beginn der Frage (für die Punkte).</summary>
    public int Millisekunden { get; set; }

    /// <summary>Schätzfrage: geschätzter Wert (sonst leer).</summary>
    public double? Zahl { get; set; }
}

/// <summary>Gewählte Option; bei Reihenfolge-Fragen mit Position (0 = zuerst), sonst ist die Position bedeutungslos (0).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Quizantwortwahl
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid QuizantwortId { get; set; }

    public Guid QuizantwortoptionId { get; set; }

    public int Position { get; set; }
}

public enum Blitzfrageart
{
    Auswahl,
    Zahl,
    Text,
}

/// <summary>Spontane Frage während einer Runde (Live-Fragerunde); Antworten werden immer anonym gespeichert.</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Blitzfrage
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid QuizrundeId { get; set; }

    public string Text { get; set; } = string.Empty;

    public Blitzfrageart Art { get; set; }

    public bool Mehrfach { get; set; }

    public double? Minimum { get; set; }

    public double? Maximum { get; set; }

    public string Einheit { get; set; } = string.Empty;

    public DateTimeOffset Zeitpunkt { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Blitzfrageoption
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid BlitzfrageId { get; set; }

    public int Reihenfolge { get; set; }

    public string Text { get; set; } = string.Empty;
}

/// <summary>Anonyme Antwort auf eine Blitzfrage (ohne Person, ohne Spitzname).</summary>
[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Blitzantwort
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid BlitzfrageId { get; set; }

    public double? Zahl { get; set; }

    public string? Text { get; set; }
}

[Zeitlichkeit(Zeitlichkeitsart.Ereignis)]
public class Blitzantwortwahl
{
    public Guid Id { get; set; } = Ids.Neu();

    public Guid BlitzantwortId { get; set; }

    public Guid BlitzfrageoptionId { get; set; }
}
