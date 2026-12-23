using SchulPerfekt.Domain.Gemeinsam;
using Korrekturfrist = CorePerfect.Ablauf.Korrekturfrist;

namespace SchulPerfekt.Application.Kern;

/// <summary>
/// Einheitliche Korrekturregel für erfasste Einträge (Klaus, 24.11.2026): Wer etwas eingetragen hat, darf es 30 Minuten lang ohne Begründung
/// zurückziehen bzw. berichtigen (⚑ Schulregel); danach – und für die zuständige Verwaltung jederzeit – nur mit Begründung. Der ursprüngliche
/// Eintrag bleibt erhalten (Storno statt Löschen), damit alles nachvollziehbar bleibt.
/// </summary>
public static class Korrekturregel
{
    public static TimeSpan Fenster => Korrekturfrist.Vorgabe;

    /// <summary>Wirft einen fachlichen Fehler, wenn die Korrektur nicht zulässig ist.</summary>
    public static void Pruefen(bool eigener, DateTimeOffset eingetragen, DateTimeOffset jetzt, bool verwaltung, string? grund, string wer = "die eintragende Person und die Verwaltung")
    {
        var f = Korrekturfrist.Pruefen(eigener, verwaltung, eingetragen, jetzt, grund, wer);
        if (!f.Erlaubt)
        {
            throw new FachlicherFehler(f.Grundcode, f.Text);
        }
    }

    /// <summary>Ob die Person noch ohne Begründung korrigieren darf (für die Anzeige).</summary>
    public static bool OhneGrund(bool eigener, DateTimeOffset eingetragen, DateTimeOffset jetzt) => Korrekturfrist.OhneGrund(eigener, eingetragen, jetzt);

    public static string Grund(string? grund) => Korrekturfrist.Grund(grund);
}
