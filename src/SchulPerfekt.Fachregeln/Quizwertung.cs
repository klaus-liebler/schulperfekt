namespace SchulPerfekt.Fachregeln;

/// <summary>
/// Wertung einer Quizrunde (FA-1421, übernommen aus Podium): nur die exakt richtige Auswahl zählt; bis 1000 Punkte, linear auf 500 fallend über
/// die Antwortzeit, plus Serienbonus 100 je weiterer richtiger Antwort in Folge (höchstens 500), mal Punktefaktor. Rein und deterministisch,
/// damit die Punkte aus den gespeicherten Antworten jederzeit neu berechnet werden können.
/// </summary>
public static class Quizwertung
{
    public static int Punkte(bool richtig, int millisekunden, int sekunden, int serie, int faktor)
    {
        if (!richtig)
        {
            return 0;
        }

        var anteil = Math.Clamp(millisekunden / (sekunden * 1000.0), 0, 1);
        var grund = (int)Math.Round(1000 * (1 - anteil / 2));
        var bonus = Math.Min(Math.Max(serie - 1, 0) * 100, 500);
        return (grund + bonus) * Math.Clamp(faktor, 0, 2);
    }

    public static bool Richtig<T>(IReadOnlyCollection<T> gewaehlt, IReadOnlyCollection<T> richtige) where T : IComparable<T> =>
        gewaehlt.Count > 0 && gewaehlt.Order().SequenceEqual(richtige.Order());

    /// <summary>Reihenfolge-Frage: richtig nur, wenn alle Elemente in genau der richtigen Reihenfolge stehen (wie Podium).</summary>
    public static bool ReihenfolgeRichtig<T>(IReadOnlyList<T> gelegt, IReadOnlyList<T> richtig) =>
        gelegt.Count > 0 && gelegt.SequenceEqual(richtig);

    /// <summary>Schätzfrage: richtig, wenn die Schätzung höchstens um die Toleranz vom richtigen Wert abweicht (Rundungsfehler ausgeglichen).</summary>
    public static bool SchaetzungRichtig(double? schaetzung, double? wert, double? toleranz) =>
        schaetzung is { } s && wert is { } w && double.IsFinite(s) && Math.Abs(s - w) <= Math.Max(0, toleranz ?? 0) + Math.Abs(w) * 1e-9 + 1e-12;

    /// <summary>
    /// Notenvorschlag aus dem Anteil richtiger Antworten (Lernzielkontrolle). Übliche Prozentskala ⚑ prüfen – die Lehrkraft übernimmt oder ändert;
    /// der Vorschlag entscheidet nichts (FA-604).
    /// </summary>
    public static (int Note, int Tendenz) Notenvorschlag(int richtig, int gesamt)
    {
        if (gesamt <= 0)
        {
            return (6, 0);
        }

        var p = 100.0 * richtig / gesamt;
        return p switch
        {
            >= 95 => (1, 0),
            >= 87 => (1, -1),
            >= 80 => (2, 0),
            >= 73 => (2, -1),
            >= 66 => (3, 0),
            >= 59 => (3, -1),
            >= 52 => (4, 0),
            >= 45 => (4, -1),
            >= 30 => (5, 0),
            >= 18 => (5, -1),
            _ => (6, 0),
        };
    }

    /// <summary>Punkte aller Teilnehmenden über eine Runde (Serie je Teilnehmer in Fragenreihenfolge).</summary>
    public static IReadOnlyDictionary<TSchluessel, (int Punkte, int Richtig)> Gesamt<TSchluessel>(
        IReadOnlyList<(int Sekunden, int Faktor)> fragen,
        IReadOnlyDictionary<TSchluessel, IReadOnlyDictionary<int, (bool Richtig, int Millisekunden)>> antworten) where TSchluessel : notnull
    {
        var ergebnis = new Dictionary<TSchluessel, (int, int)>();
        foreach (var (wer, liste) in antworten)
        {
            int punkte = 0, richtig = 0, serie = 0;
            for (var i = 0; i < fragen.Count; i++)
            {
                if (liste.TryGetValue(i, out var a) && a.Richtig)
                {
                    serie++;
                    richtig++;
                    punkte += Punkte(true, a.Millisekunden, fragen[i].Sekunden, serie, fragen[i].Faktor);
                }
                else
                {
                    serie = 0;
                }
            }

            ergebnis[wer] = (punkte, richtig);
        }

        return ergebnis;
    }
}
