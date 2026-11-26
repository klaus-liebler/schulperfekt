using System.Collections.Concurrent;
using System.ComponentModel;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace SchulPerfekt.Domain.Gemeinsam;

/// <summary>Auswahleintrag für Listen in der Oberfläche (Wert und Anzeigetext).</summary>
public sealed record Auswahl<T>(T Wert, string Text);

/// <summary>
/// Anzeigetexte für Aufzählungswerte (Designschema „Bausteine“, NFA-16): Die Oberfläche zeigt nie interne Namen wie „Schulgeraet“
/// oder „InBearbeitung“. Mehrwortige oder besondere Werte tragen <see cref="DescriptionAttribute"/>; einwortige Werte werden
/// mit Umlauten geschrieben (ae/oe/ue → ä/ö/ü, außer nach Vokal oder q, etwa in „Steuer“ oder „Quelle“).
/// </summary>
public static partial class Anzeige
{
    private static readonly ConcurrentDictionary<Enum, string> Zwischenspeicher = new();

    /// <summary>Anzeigetext eines Aufzählungswerts.</summary>
    public static string Anzeigetext(this Enum wert) => Zwischenspeicher.GetOrAdd(wert, Ermitteln);

    /// <summary>Alle Werte einer Aufzählung als Auswahl (für Auswahllisten mit TextProperty „Text“, ValueProperty „Wert“).</summary>
    public static IReadOnlyList<Auswahl<T>> Liste<T>(IEnumerable<T>? werte = null) where T : struct, Enum =>
        (werte ?? Enum.GetValues<T>()).Select(w => new Auswahl<T>(w, w.Anzeigetext())).ToList();

    /// <summary>Hat der Wert einen ausdrücklichen Anzeigetext?</summary>
    public static bool HatBeschreibung(Enum wert) => Feld(wert)?.GetCustomAttribute<DescriptionAttribute>() is not null;

    private static FieldInfo? Feld(Enum wert) => wert.GetType().GetField(wert.ToString(), BindingFlags.Public | BindingFlags.Static);

    private static string Ermitteln(Enum wert)
    {
        if (Feld(wert)?.GetCustomAttribute<DescriptionAttribute>() is { } d)
        {
            return d.Description;
        }

        // ohne Beschreibung: Wortgrenzen trennen (Ersatz, der Architekturtest verlangt Beschreibungen für Mehrwort-Werte)
        var name = Wortgrenze().Replace(wert.ToString(), " ");
        return Umlaute(name);
    }

    /// <summary>ae/oe/ue (auch Ae/Oe/Ue) als Umlaut schreiben, außer nach Vokal oder q („Steuer“, „Quelle“, „aktuell“ bleibt).</summary>
    public static string Umlaute(string text)
    {
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (i + 1 < text.Length && text[i + 1] == 'e' && "aouAOU".Contains(c, StringComparison.Ordinal) && !NachVokalOderQ(text, i)
                && !(c == 'u' && text.AsSpan(i).StartsWith("uell", StringComparison.Ordinal)))
            {
                sb.Append(c switch { 'a' => 'ä', 'o' => 'ö', 'u' => 'ü', 'A' => 'Ä', 'O' => 'Ö', _ => 'Ü' });
                i++;
                continue;
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    private static bool NachVokalOderQ(string text, int i) => i > 0 && "aeiouqAEIOUQ".Contains(text[i - 1], StringComparison.Ordinal);

    [GeneratedRegex("(?<=[a-zäöüß])(?=[A-ZÄÖÜ])")]
    private static partial Regex Wortgrenze();
}
