namespace SchulPerfekt.Fachregeln;

/// <summary>Ein Schritt des Monitors: eine Seite der SchulPerfekt-Ansicht oder eine Folie einer Präsentation, mit Dauer.</summary>
public sealed record Monitorschritt(string Art, int Index, int Sekunden);

/// <summary>
/// Ablauf eines Monitors (FA-417): Die SchulPerfekt-Ansicht (ggf. mehrere Seiten bei langen Listen) wechselt mit den Folien der gültigen
/// Präsentationen. Mit <c>planNachFolien</c> = k kommt nach jeweils k Folien wieder die Ansicht; 0 = erst nach allen Folien. Ohne Folien gibt es nur
/// die Ansicht. Reine Funktion – der Browser des Monitors spielt die Liste in Schleife ab.
/// </summary>
public static class Monitorablauf
{
    public static IReadOnlyList<Monitorschritt> Berechnen(int planSeiten, int folien, int planSekunden, int folieSekunden, int planNachFolien)
    {
        planSeiten = Math.Max(1, planSeiten);
        planSekunden = Math.Clamp(planSekunden, 5, 600);
        folieSekunden = Math.Clamp(folieSekunden, 3, 600);
        var plan = Enumerable.Range(0, planSeiten).Select(i => new Monitorschritt("plan", i, planSekunden)).ToList();
        if (folien <= 0)
        {
            return plan;
        }

        var block = planNachFolien <= 0 ? folien : Math.Min(planNachFolien, folien);
        var schritte = new List<Monitorschritt>();
        for (var start = 0; start < folien; start += block)
        {
            schritte.AddRange(plan);
            for (var f = start; f < Math.Min(folien, start + block); f++)
            {
                schritte.Add(new Monitorschritt("folie", f, folieSekunden));
            }
        }

        return schritte;
    }

    /// <summary>Zeilen auf Seiten verteilen (lange Vertretungspläne blättern), mindestens eine Seite.</summary>
    public static int Seiten(int zeilen, int jeSeite) => Math.Max(1, (zeilen + jeSeite - 1) / Math.Max(1, jeSeite));
}
