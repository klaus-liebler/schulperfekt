using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Application.Kern;

/// <summary>
/// Einheitliche Korrekturregel für erfasste Einträge (Klaus, 24.11.2026): Wer etwas eingetragen hat, darf es 30 Minuten lang ohne Begründung
/// zurückziehen bzw. berichtigen (⚑ Schulregel); danach – und für die zuständige Verwaltung jederzeit – nur mit Begründung. Der ursprüngliche
/// Eintrag bleibt erhalten (Storno statt Löschen), damit alles nachvollziehbar bleibt.
/// </summary>
public static class Korrekturregel
{
    public static readonly TimeSpan Fenster = TimeSpan.FromMinutes(30);

    /// <summary>Wirft einen fachlichen Fehler, wenn die Korrektur nicht zulässig ist.</summary>
    public static void Pruefen(bool eigener, DateTimeOffset eingetragen, DateTimeOffset jetzt, bool verwaltung, string? grund, string wer = "die eintragende Person und die Verwaltung")
    {
        if (!eigener && !verwaltung)
        {
            throw new FachlicherFehler("KEIN_RECHT", $"Zurückziehen bzw. berichtigen dürfen {wer}.");
        }

        if ((!eigener || jetzt > eingetragen + Fenster) && string.IsNullOrWhiteSpace(grund))
        {
            throw new FachlicherFehler("GRUND_FEHLT",
                $"Nach {Fenster.TotalMinutes:0} Minuten (oder für fremde Einträge) braucht eine Korrektur eine Begründung; der ursprüngliche Eintrag bleibt erhalten.");
        }
    }

    /// <summary>Ob die Person noch ohne Begründung korrigieren darf (für die Anzeige).</summary>
    public static bool OhneGrund(bool eigener, DateTimeOffset eingetragen, DateTimeOffset jetzt) => eigener && jetzt <= eingetragen + Fenster;

    public static string Grund(string? grund) => string.IsNullOrWhiteSpace(grund) ? "Fehleingabe, von der eintragenden Person zurückgezogen" : grund.Trim();
}
