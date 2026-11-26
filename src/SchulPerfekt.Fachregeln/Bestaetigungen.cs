namespace SchulPerfekt.Fachregeln;

/// <summary>Bestätigungsregel einer Nachricht (FA-812).</summary>
public enum Bestaetigungspflicht
{
    Keine,
    MindestensEiner,
    Alle,
    SchuelerSelbst,
}

/// <summary>Bestätigungsstand je Kind (FK-08, berechnet, nie gespeichert).</summary>
public enum Bestaetigungsstand
{
    Erfuellt,
    Teilweise,
    Offen,
    NichtZustellbar,
    Konflikt,
    NichtErforderlich,
}

/// <param name="PersonId">Pflichtige Person.</param>
/// <param name="Erreichbar">Hat die Person Portal/Push/Mail? Sonst Papier ausstehend.</param>
public sealed record Pflichtige(Guid PersonId, bool Erreichbar);

/// <param name="Wert">„gelesen“, „zusage“, „absage“, Nummer einer Auswahl, „einwilligung“, „ablehnung“.</param>
public sealed record Antwort(Guid PersonId, string Wert);

/// <summary>Bestätigungsstand je Kind nach der Tabelle in FK-08 inkl. Konflikt (R7).</summary>
public static class Bestaetigungsregel
{
    public static Bestaetigungsstand Stand(Bestaetigungspflicht regel, IReadOnlyCollection<Pflichtige> pflichtige, IReadOnlyCollection<Antwort> antworten)
    {
        if (regel == Bestaetigungspflicht.Keine)
        {
            return Bestaetigungsstand.NichtErforderlich;
        }

        var relevante = antworten.Where(a => pflichtige.Any(p => p.PersonId == a.PersonId)).ToList();
        if (relevante.Select(a => a.Wert).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
        {
            return Bestaetigungsstand.Konflikt;
        }

        var bestaetigt = relevante.Select(a => a.PersonId).Distinct().Count();
        if (pflichtige.Count == 0)
        {
            return Bestaetigungsstand.NichtZustellbar;
        }

        switch (regel)
        {
            case Bestaetigungspflicht.MindestensEiner:
            case Bestaetigungspflicht.SchuelerSelbst:
                if (bestaetigt >= 1)
                {
                    return Bestaetigungsstand.Erfuellt;
                }

                break;
            case Bestaetigungspflicht.Alle:
                if (bestaetigt >= pflichtige.Count)
                {
                    return Bestaetigungsstand.Erfuellt;
                }

                if (bestaetigt > 0)
                {
                    return Bestaetigungsstand.Teilweise;
                }

                break;
        }

        return pflichtige.Any(p => p.Erreichbar) ? Bestaetigungsstand.Offen : Bestaetigungsstand.NichtZustellbar;
    }

    public static string Text(Bestaetigungsstand stand) => stand switch
    {
        Bestaetigungsstand.Erfuellt => "erfüllt",
        Bestaetigungsstand.Teilweise => "teilweise",
        Bestaetigungsstand.Offen => "offen",
        Bestaetigungsstand.NichtZustellbar => "nicht zustellbar – Papier ausstehend",
        Bestaetigungsstand.Konflikt => "Konflikt – Antworten widersprechen sich",
        _ => "keine Bestätigung nötig",
    };
}
