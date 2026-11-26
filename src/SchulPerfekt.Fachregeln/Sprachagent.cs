using System.Globalization;
using System.Text.RegularExpressions;

namespace SchulPerfekt.Fachregeln;

public enum Anrufschritt
{
    Anliegen,
    Identifikation,
    KindWaehlen,
    Dauer,
    Bestaetigung,
    Fertig,
    Weiterleitung,
    Rueckruf,
}

public enum Anrufanliegen
{
    Unbekannt,
    KrankmeldungKind,
    KrankmeldungSelbst,
    Notfall,
}

/// <summary>Wer anruft, laut hinterlegter Rufnummer: Elternteil mit Kindern (Krankmeldebefugnis) oder Beschäftigte/r.</summary>
public sealed record Anrufer(Guid PersonId, string Name, bool Beschaeftigt, DateOnly? Geburtsdatum, IReadOnlyList<Anrufkind> Kinder);

public sealed record Anrufkind(Guid Id, string Vorname, DateOnly? Geburtsdatum);

/// <summary>Stand eines Gesprächs; der Sprachagent ist zustandslos, der Stand wandert mit.</summary>
public sealed record Anrufzustand(Anrufschritt Schritt, Anrufanliegen Anliegen, Anrufer? Anrufer, bool Identifiziert, Guid? KindId, string? KindName, DateOnly? Bis,
    int Fehlversuche, IReadOnlyList<string> Verlauf)
{
    public static Anrufzustand Neu(Anrufer? anrufer) => new(Anrufschritt.Anliegen, Anrufanliegen.Unbekannt, anrufer, false, null, null, null, 0, []);
}

/// <summary>Was der Agent nach einer Eingabe sagt und ob jetzt etwas einzutragen ist.</summary>
public sealed record Agentenantwort(Anrufzustand Zustand, string Ansage, bool Eintragen, bool RueckrufAnlegen);

/// <summary>
/// Gesprächsablauf des Sprachagenten (Modul 31, FA-3102 bis FA-3105) als feste, prüfbare Schritte – ohne Sprachmodell: Anliegen erkennen,
/// Identifikation (hinterlegte Rufnummer <b>und</b> Geburtsdatum, FA-3103), Kind wählen, Dauer, Wiederholung zur Bestätigung (FA-3104), dann
/// eintragen. Notfallwörter oder Unsicherheit führen sofort zu Weiterleitung und Hinweis auf 110/112 (FA-3105); alles andere wird Rückrufaufgabe.
/// Spracherkennung und Sprachausgabe liefern nur Text hinein und lesen Text vor (Adapter austauschbar).
/// </summary>
public static class Sprachagent
{
    public const string Begruessung = "Guten Tag, hier ist der Telefonassistent der Schule. Das Gespräch wird nicht aufgezeichnet; eine kurze Zusammenfassung " +
                                      "speichern wir für das Sekretariat. Worum geht es?";

    private static readonly string[] Notfallwoerter = ["notfall", "feuer", "brand", "brennt", "rauch", "unfall", "verletzt", "blut", "polizei", "bedroh", "waffe", "amok", "bewusstlos"];
    private static readonly string[] Krankwoerter = ["krank", "fieber", "übel", "uebel", "erbrochen", "bauchweh", "kopfweh", "kommt nicht", "nicht kommen", "zu hause bleiben"];
    private static readonly string[] Ja = ["ja", "genau", "richtig", "stimmt", "korrekt", "jawohl"];
    private static readonly string[] Nein = ["nein", "falsch", "nicht richtig", "stimmt nicht"];

    public static Agentenantwort Weiter(Anrufzustand z, string eingabe, DateOnly heute)
    {
        var text = (eingabe ?? "").Trim();
        var klein = text.ToLowerInvariant();
        var verlauf = z.Verlauf.Append($"Anrufer: {text}").ToList();
        Agentenantwort Antwort(Anrufzustand neu, string ansage, bool eintragen = false, bool rueckruf = false) =>
            new(neu with { Verlauf = [.. verlauf, $"Agent: {ansage}"] }, ansage, eintragen, rueckruf);

        // Notfall geht immer vor, in jedem Schritt (FA-3105)
        if (Notfallwoerter.Any(klein.Contains))
        {
            return Antwort(z with { Schritt = Anrufschritt.Weiterleitung, Anliegen = Anrufanliegen.Notfall },
                "Bei Lebensgefahr legen Sie bitte auf und rufen Sie 112, bei einer Bedrohung 110. Ich verbinde Sie jetzt mit einem Menschen.");
        }

        switch (z.Schritt)
        {
            case Anrufschritt.Anliegen:
                if (!Krankwoerter.Any(klein.Contains))
                {
                    return Antwort(z with { Schritt = Anrufschritt.Rueckruf },
                        "Das gebe ich an das Sekretariat weiter; Sie werden zurückgerufen. Bitte sagen Sie kurz, worum es geht.", rueckruf: false);
                }

                if (z.Anrufer is null)
                {
                    return Antwort(z with { Schritt = Anrufschritt.Rueckruf },
                        "Ihre Rufnummer ist bei uns nicht hinterlegt, deshalb kann ich nichts eintragen. Sagen Sie bitte Ihren Namen und den Namen des Kindes – das Sekretariat ruft zurück.");
                }

                var selbst = z.Anrufer.Beschaeftigt && (klein.Contains("ich ") || klein.StartsWith("ich", StringComparison.Ordinal)) && !z.Anrufer.Kinder.Any(k => klein.Contains(k.Vorname.ToLowerInvariant()));
                return Antwort(z with { Schritt = Anrufschritt.Identifikation, Anliegen = selbst ? Anrufanliegen.KrankmeldungSelbst : Anrufanliegen.KrankmeldungKind },
                    selbst ? "Gute Besserung! Zur Sicherheit: Wie lautet Ihr Geburtsdatum?" : "Gute Besserung! Zur Sicherheit: Wie lautet das Geburtsdatum des Kindes?");

            case Anrufschritt.Identifikation:
                var datum = Datum(klein, heute, nurVergangenheit: true);
                var anrufer = z.Anrufer!;
                Anrufkind? kind = null;
                var ok = z.Anliegen == Anrufanliegen.KrankmeldungSelbst
                    ? datum is not null && datum == anrufer.Geburtsdatum
                    : datum is not null && (kind = anrufer.Kinder.FirstOrDefault(k => k.Geburtsdatum == datum)) is not null;
                if (!ok)
                {
                    return z.Fehlversuche >= 1
                        ? Antwort(z with { Schritt = Anrufschritt.Rueckruf }, "Das passt leider nicht zu unseren Daten. Ich lege eine Rückrufbitte an; das Sekretariat meldet sich.", rueckruf: true)
                        : Antwort(z with { Fehlversuche = z.Fehlversuche + 1 }, "Das habe ich nicht zuordnen können. Bitte nennen Sie das Datum noch einmal, zum Beispiel „12. März 2018“.");
                }

                return Antwort(z with
                    {
                        Schritt = Anrufschritt.Dauer, Identifiziert = true, KindId = kind?.Id ?? anrufer.PersonId, KindName = kind?.Vorname ?? anrufer.Name, Fehlversuche = 0,
                    },
                    $"Danke. {(kind is null ? "Sie" : kind.Vorname)} {(kind is null ? "sind" : "ist")} also krank. Bis wann voraussichtlich? Zum Beispiel „heute“, „bis Freitag“ oder „zwei Tage“.");

            case Anrufschritt.Dauer:
                var bis = Datum(klein, heute, nurVergangenheit: false) ?? Tage(klein, heute);
                if (bis is null || bis < heute || bis > heute.AddDays(14))
                {
                    return Antwort(z with { Fehlversuche = z.Fehlversuche + 1 }, "Bis wann? Bitte sagen Sie „heute“, „morgen“, einen Wochentag oder ein Datum innerhalb von zwei Wochen.");
                }

                return Antwort(z with { Schritt = Anrufschritt.Bestaetigung, Bis = bis, Fehlversuche = 0 },
                    $"Ich habe verstanden: {z.KindName} ist krank bis einschließlich {bis.Value.ToString("dddd, d. MMMM", CultureInfo.GetCultureInfo("de-DE"))}. Stimmt das?");

            case Anrufschritt.Bestaetigung:
                if (Ja.Any(w => Regex.IsMatch(klein, $@"\b{w}\b")))
                {
                    return Antwort(z with { Schritt = Anrufschritt.Fertig },
                        "Eingetragen. Sie bekommen gleich eine schriftliche Bestätigung in der App. Gute Besserung und auf Wiederhören!", eintragen: true);
                }

                if (Nein.Any(klein.Contains))
                {
                    return Antwort(z with { Schritt = Anrufschritt.Dauer, Bis = null }, "Dann noch einmal: Bis wann?");
                }

                return Antwort(z, "Bitte antworten Sie mit „ja“ oder „nein“.");

            case Anrufschritt.Rueckruf:
                return Antwort(z with { Schritt = Anrufschritt.Fertig }, "Danke, das Sekretariat ruft Sie zurück. Auf Wiederhören!", rueckruf: true);

            default:
                return Antwort(z, "Das Gespräch ist beendet.");
        }
    }

    private static readonly string[] Wochentage = ["sonntag", "montag", "dienstag", "mittwoch", "donnerstag", "freitag", "samstag"];
    private static readonly string[] Monate = ["januar", "februar", "märz", "april", "mai", "juni", "juli", "august", "september", "oktober", "november", "dezember"];

    /// <summary>Datum aus gesprochener Form: „12.03.2018“, „12. März 2018“, „heute“, „morgen“, „Freitag“.</summary>
    public static DateOnly? Datum(string text, DateOnly heute, bool nurVergangenheit)
    {
        var m = Regex.Match(text, @"(\d{1,2})\.\s*(\d{1,2})\.\s*(\d{2,4})?");
        if (m.Success)
        {
            var jahr = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : heute.Year;
            jahr = jahr < 100 ? 2000 + jahr : jahr;
            return Gueltig(jahr, int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
        }

        for (var i = 0; i < Monate.Length; i++)
        {
            var mm = Regex.Match(text, $@"(\d{{1,2}})\.?\s*{Monate[i]}\s*(\d{{4}})?");
            if (mm.Success)
            {
                return Gueltig(mm.Groups[2].Success ? int.Parse(mm.Groups[2].Value, CultureInfo.InvariantCulture) : heute.Year, i + 1,
                    int.Parse(mm.Groups[1].Value, CultureInfo.InvariantCulture));
            }
        }

        if (nurVergangenheit)
        {
            return null;
        }

        if (text.Contains("übermorgen") || text.Contains("uebermorgen"))
        {
            return heute.AddDays(2);
        }

        if (text.Contains("morgen"))
        {
            return heute.AddDays(1);
        }

        if (text.Contains("heute"))
        {
            return heute;
        }

        for (var i = 0; i < Wochentage.Length; i++)
        {
            if (text.Contains(Wochentage[i]))
            {
                var tage = ((i - (int)heute.DayOfWeek) + 7) % 7;
                return heute.AddDays(tage);
            }
        }

        return null;
    }

    private static DateOnly? Tage(string text, DateOnly heute)
    {
        var zahlen = new Dictionary<string, int> { ["einen"] = 1, ["ein"] = 1, ["zwei"] = 2, ["drei"] = 3, ["vier"] = 4, ["fünf"] = 5 };
        var m = Regex.Match(text, @"(\d+|einen|ein|zwei|drei|vier|fünf)\s*tag");
        if (!m.Success)
        {
            return null;
        }

        var n = int.TryParse(m.Groups[1].Value, out var z) ? z : zahlen[m.Groups[1].Value];
        return heute.AddDays(Math.Max(0, n - 1));
    }

    private static DateOnly? Gueltig(int jahr, int monat, int tag) =>
        monat is >= 1 and <= 12 && tag >= 1 && tag <= DateTime.DaysInMonth(jahr, monat) ? new DateOnly(jahr, monat, tag) : null;
}
