namespace SchulPerfekt.Fachregeln;

/// <summary>Beobachtung der Lehrkraft (FK-07): nur ob jemand da ist, nie warum.</summary>
public enum Beobachtungswert
{
    Anwesend,
    Abwesend,
    Verspaetet,
    VorzeitigGegangen,
    AnwesendNichtTeilnehmend,
}

/// <summary>Art einer Erklärung aus anderen Abläufen (FK-07 „Erklärung“).</summary>
public enum Erklaerungsart
{
    Krankmeldung,
    Beurlaubung,
    SchulischeVeranstaltung,
    Befreiung,
    Entschuldigung,
}

/// <summary>Bewertung einer Fehlzeit (berechnet, nie gespeichert).</summary>
public enum Fehlzeitbewertung
{
    KeineFehlzeit,
    Offen,
    Entschuldigt,
    Unentschuldigt,
    SchulischVeranlasst,
    Befreit,
}

/// <summary>Eine Erklärung, die eine Stunde abdeckt.</summary>
/// <param name="EingegangenAm">Zeitpunkt der Meldung (für „bis Unterrichtsbeginn“, E1).</param>
/// <param name="Angenommen">Bei Entschuldigung: von der Klassenleitung angenommen; bei Beurlaubung: genehmigt.</param>
public sealed record Erklaerung(Erklaerungsart Art, DateTimeOffset EingegangenAm, bool Angenommen = true, bool Attest = false);

/// <summary>Schulregeln, die die Bewertung beeinflussen (mit Quelle für die Begründung, FK-00 R17).</summary>
public sealed record Bewertungsregeln(
    bool KrankmeldungBisBeginnEntschuldigt,
    int EntschuldigungsfristTage,
    int AttestAbTag,
    string Quelle = "Schulregel");

/// <summary>Ergebnis mit Begründung (FK-00 R17).</summary>
public sealed record Fehlzeitergebnis(Fehlzeitbewertung Bewertung, string Begruendung)
{
    public bool IstFehlzeit => Bewertung is Fehlzeitbewertung.Offen or Fehlzeitbewertung.Entschuldigt or Fehlzeitbewertung.Unentschuldigt;
}

/// <summary>
/// Bewertung einer Fehlzeit für Person P und Stundeninstanz S nach FK-07 „Bewertung einer Fehlzeit“ (Festlegung F2:
/// Beobachtung und Erklärung getrennt, Zusammenführung erst hier). Reine Funktion, läuft im Server und in der PWA.
/// </summary>
public static class Fehlzeitregel
{
    /// <param name="beobachtung">Letzte Beobachtung der Person in der Stunde (R4: je Person gilt die spätere Gerätezeit); <c>null</c> = keine Erfassung.</param>
    /// <param name="erklaerungen">Erklärungen, die die Stunde abdecken.</param>
    /// <param name="stundenbeginn">Beginn der Stunde (UTC).</param>
    /// <param name="krankheitstag">Wievielter Tag der Krankmeldung (für Attestpflicht), 1-basiert.</param>
    /// <param name="fristEnde">Ende der Entschuldigungsfrist (UTC).</param>
    /// <param name="jetzt">Bewertungszeitpunkt.</param>
    public static Fehlzeitergebnis Bewerten(
        Beobachtungswert? beobachtung,
        IReadOnlyCollection<Erklaerung> erklaerungen,
        DateTimeOffset stundenbeginn,
        int krankheitstag,
        DateTimeOffset fristEnde,
        DateTimeOffset jetzt,
        Bewertungsregeln regeln)
    {
        // Schritt 1: Beobachtung „anwesend“ oder „verspätet“ → keine Fehlzeit.
        if (beobachtung is Beobachtungswert.Anwesend or Beobachtungswert.Verspaetet)
        {
            return new(Fehlzeitbewertung.KeineFehlzeit, beobachtung == Beobachtungswert.Verspaetet ? "verspätet (wird getrennt gezählt)" : "anwesend");
        }

        if (beobachtung is Beobachtungswert.AnwesendNichtTeilnehmend)
        {
            return new(Fehlzeitbewertung.Befreit, "anwesend, nicht teilnehmend");
        }

        if (beobachtung is null && erklaerungen.Count == 0)
        {
            return new(Fehlzeitbewertung.KeineFehlzeit, "keine Erfassung und keine Erklärung");
        }

        // Schritt 2: schulische Veranstaltung oder Befreiung.
        if (erklaerungen.Any(e => e.Art == Erklaerungsart.SchulischeVeranstaltung))
        {
            return new(Fehlzeitbewertung.SchulischVeranlasst, "schulische Veranstaltung (zählt nicht als Fehlzeit)");
        }

        if (erklaerungen.Any(e => e.Art == Erklaerungsart.Befreiung))
        {
            return new(Fehlzeitbewertung.Befreit, "Befreiung");
        }

        // Schritt 3: genehmigte Beurlaubung.
        if (erklaerungen.Any(e => e.Art == Erklaerungsart.Beurlaubung && e.Angenommen))
        {
            return new(Fehlzeitbewertung.Entschuldigt, "genehmigte Beurlaubung");
        }

        // Schritt 5 vorgezogen: angenommene Entschuldigung (mit Attest, wenn die Attestpflicht greift).
        var entschuldigung = erklaerungen.FirstOrDefault(e => e.Art == Erklaerungsart.Entschuldigung && e.Angenommen);
        var attestNoetig = krankheitstag >= regeln.AttestAbTag;
        if (entschuldigung is not null && (!attestNoetig || entschuldigung.Attest))
        {
            return new(Fehlzeitbewertung.Entschuldigt, entschuldigung.Attest ? "Entschuldigung mit Attest angenommen" : "Entschuldigung angenommen");
        }

        // Schritt 4: Krankmeldung bis Unterrichtsbeginn (E1, Schulregel).
        var krankmeldung = erklaerungen.Where(e => e.Art == Erklaerungsart.Krankmeldung).OrderBy(e => e.EingegangenAm).FirstOrDefault();
        if (krankmeldung is not null && regeln.KrankmeldungBisBeginnEntschuldigt && krankmeldung.EingegangenAm <= stundenbeginn && !attestNoetig)
        {
            return new(Fehlzeitbewertung.Entschuldigt, $"Krankmeldung vor Unterrichtsbeginn ({regeln.Quelle} „Krankmeldung bis Unterrichtsbeginn“)");
        }

        // Schritt 6: Frist abgelaufen → unentschuldigt, sonst offen.
        if (jetzt > fristEnde)
        {
            return new(Fehlzeitbewertung.Unentschuldigt, $"Entschuldigungsfrist ({regeln.EntschuldigungsfristTage} Tage) abgelaufen");
        }

        var grund = krankmeldung is null ? "unerklärt" : attestNoetig ? $"krank gemeldet, Attest ab Tag {regeln.AttestAbTag} nötig" : "krank gemeldet nach Unterrichtsbeginn, Entschuldigung ausstehend";
        return new(Fehlzeitbewertung.Offen, grund);
    }
}
