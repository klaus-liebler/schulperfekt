using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SchulPerfekt.Fachregeln;

public enum Anredeart
{
    /// <summary>„Sehr geehrte Frau Müller,“</summary>
    Formal,
    /// <summary>„Guten Tag Herr Meier,“</summary>
    Freundlich,
    /// <summary>„Hallo Herr Meier,“ (freundschaftlich, Sie)</summary>
    FreundschaftlichSie,
    /// <summary>„Hallo Dieter,“ (freundschaftlich, Du)</summary>
    Du,
}

public enum Anredegeschlecht
{
    Weiblich,
    Maennlich,
    /// <summary>divers oder ohne Angabe: geschlechtsneutrale Ausweich-Anrede mit vollem Namen.</summary>
    Neutral,
}

/// <summary>
/// Anreden und Platzhalter für Elternbriefe (Klaus, 24.11.2026). Bei diversem oder fehlendem Geschlecht gibt es keine „Frau/Herr“-Form; die
/// Ausweich-Anrede nutzt den vollen Namen: „Guten Tag Alex Müller,“ (formal und freundlich), „Hallo Alex Müller,“ (freundschaftlich-Sie).
/// </summary>
public static class Anrede
{
    public static string Bilden(Anredeart art, Anredegeschlecht geschlecht, string vorname, string nachname)
    {
        var anrede = geschlecht switch { Anredegeschlecht.Weiblich => "Frau", Anredegeschlecht.Maennlich => "Herr", _ => null };
        var voll = $"{vorname} {nachname}".Trim();
        return art switch
        {
            Anredeart.Formal => anrede switch
            {
                "Frau" => $"Sehr geehrte Frau {nachname}",
                "Herr" => $"Sehr geehrter Herr {nachname}",
                _ => $"Guten Tag {voll}",
            },
            Anredeart.Freundlich => anrede is null ? $"Guten Tag {voll}" : $"Guten Tag {anrede} {nachname}",
            Anredeart.FreundschaftlichSie => anrede is null ? $"Hallo {voll}" : $"Hallo {anrede} {nachname}",
            _ => $"Hallo {vorname}",
        } + ",";
    }
}

/// <summary>Werte für die Platzhalter eines Empfängers.</summary>
public sealed record Serienbriefwerte(string ElternVorname, string ElternNachname, Anredegeschlecht Geschlecht, IReadOnlyList<(string Vorname, string Nachname, string? Klasse)> Kinder);

/// <summary>Platzhalter in doppelten geschweiften Klammern, z. B. <c>{{Anrede formal}}</c>; Werte werden HTML-maskiert eingesetzt.</summary>
public static class Serienbrief
{
    public static readonly IReadOnlyList<(string Platzhalter, string Beschreibung)> Platzhalter =
    [
        ("{{Anrede formal}}", "Sehr geehrte Frau Müller, / Sehr geehrter Herr Meier,"),
        ("{{Anrede freundlich}}", "Guten Tag Herr Meier,"),
        ("{{Anrede Hallo}}", "Hallo Herr Meier, (freundschaftlich, Sie)"),
        ("{{Anrede Du}}", "Hallo Dieter,"),
        ("{{Name Eltern}}", "Vor- und Nachname der empfangenden Person"),
        ("{{Vorname Kind}}", "Vorname des Kindes (bei Geschwistern: Mia und Ben)"),
        ("{{Name Kind}}", "Vor- und Nachname des Kindes"),
        ("{{Klasse}}", "Klasse des Kindes"),
    ];

    private static readonly Regex Muster = new(@"\{\{\s*([^{}]+?)\s*\}\}", RegexOptions.Compiled);

    private static string Liste(IEnumerable<string> teile)
    {
        var l = teile.Distinct().ToList();
        return l.Count <= 1 ? string.Concat(l) : string.Join(", ", l.Take(l.Count - 1)) + " und " + l[^1];
    }

    public static string Wert(string name, Serienbriefwerte w) => name.ToLowerInvariant().Replace("  ", " ") switch
    {
        "anrede formal" => Anrede.Bilden(Anredeart.Formal, w.Geschlecht, w.ElternVorname, w.ElternNachname),
        "anrede freundlich" => Anrede.Bilden(Anredeart.Freundlich, w.Geschlecht, w.ElternVorname, w.ElternNachname),
        "anrede hallo" => Anrede.Bilden(Anredeart.FreundschaftlichSie, w.Geschlecht, w.ElternVorname, w.ElternNachname),
        "anrede du" => Anrede.Bilden(Anredeart.Du, w.Geschlecht, w.ElternVorname, w.ElternNachname),
        "name eltern" => $"{w.ElternVorname} {w.ElternNachname}".Trim(),
        "vorname kind" => Liste(w.Kinder.Select(k => k.Vorname)),
        "name kind" => Liste(w.Kinder.Select(k => $"{k.Vorname} {k.Nachname}")),
        "klasse" => Liste(w.Kinder.Where(k => k.Klasse is not null).Select(k => k.Klasse!)),
        _ => "{{" + name + "}}",
    };

    /// <summary>Setzt alle bekannten Platzhalter ein; unbekannte bleiben sichtbar stehen (damit Tippfehler auffallen).</summary>
    public static string Einsetzen(string html, Serienbriefwerte w) => Muster.Replace(html, m => WebUtility.HtmlEncode(Wert(m.Groups[1].Value, w)));

    /// <summary>Unbekannte Platzhalter (für einen Hinweis vor dem Versand).</summary>
    public static IReadOnlyList<string> Unbekannte(string html)
    {
        var bekannt = Platzhalter.Select(p => p.Platzhalter[2..^2].ToLowerInvariant()).ToHashSet();
        return Muster.Matches(html).Select(m => m.Groups[1].Value.Trim()).Where(n => !bekannt.Contains(n.ToLowerInvariant())).Distinct().ToList();
    }
}

/// <summary>
/// Bereinigung von Rich-Text aus dem Editor (Whitelist): erlaubt nur Textauszeichnung, Listen, Überschriften, Zitate, Tabellen und Links (http, https,
/// mailto); alle anderen Tags werden entfernt (Inhalt bleibt), Skripte und Stile samt Inhalt gelöscht, Attribute bis auf <c>href</c> und wenige
/// Stilangaben verworfen. So kann aus einem Elternbrief kein Skript in App, Portal oder Mail gelangen.
/// </summary>
public static partial class HtmlBereinigung
{
    private static readonly HashSet<string> Erlaubt =
        ["p", "br", "b", "strong", "i", "em", "u", "s", "ul", "ol", "li", "h1", "h2", "h3", "h4", "blockquote", "a", "span", "div", "table", "thead", "tbody", "tr", "td", "th", "hr"];

    private static readonly HashSet<string> Stile = ["text-align", "color", "background-color", "font-weight", "font-style", "text-decoration"];

    [GeneratedRegex(@"<(script|style|iframe|object|embed|noscript)[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Gefaehrlich();

    [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Kommentar();

    [GeneratedRegex(@"<\s*(/?)\s*([a-zA-Z0-9]+)([^>]*)>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"href\s*=\s*(""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase)]
    private static partial Regex Href();

    [GeneratedRegex(@"style\s*=\s*(""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase)]
    private static partial Regex Style();

    [GeneratedRegex(@"^[#a-zA-Z0-9(),.%\s-]+$")]
    private static partial Regex Stilwert();

    public static string Bereinigen(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return "";
        }

        var s = Gefaehrlich().Replace(html, "");
        s = Kommentar().Replace(s, "");
        return Tag().Replace(s, m =>
        {
            var zu = m.Groups[1].Value == "/";
            var name = m.Groups[2].Value.ToLowerInvariant();
            if (!Erlaubt.Contains(name))
            {
                return "";
            }

            if (zu)
            {
                return $"</{name}>";
            }

            var attr = new StringBuilder();
            if (name == "a" && Href().Match(m.Groups[3].Value) is { Success: true } h)
            {
                var url = WebUtility.HtmlDecode(h.Groups[2].Success ? h.Groups[2].Value : h.Groups[3].Value).Trim();
                if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    || url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                {
                    attr.Append($" href=\"{WebUtility.HtmlEncode(url)}\" rel=\"noopener\" target=\"_blank\"");
                }
            }

            if (Style().Match(m.Groups[3].Value) is { Success: true } st)
            {
                var gute = (st.Groups[2].Success ? st.Groups[2].Value : st.Groups[3].Value).Split(';', StringSplitOptions.RemoveEmptyEntries)
                    .Select(d => d.Split(':', 2)).Where(d => d.Length == 2 && Stile.Contains(d[0].Trim().ToLowerInvariant()) && Stilwert().IsMatch(d[1].Trim())
                                                            && !d[1].Contains("url", StringComparison.OrdinalIgnoreCase) && !d[1].Contains("expression", StringComparison.OrdinalIgnoreCase))
                    .Select(d => $"{d[0].Trim().ToLowerInvariant()}: {d[1].Trim()}").ToList();
                if (gute.Count > 0)
                {
                    attr.Append($" style=\"{string.Join("; ", gute)}\"");
                }
            }

            return $"<{name}{attr}>";
        });
    }

    /// <summary>Reiner Text (für Mail-Textteil, Push und Papier ohne HTML).</summary>
    public static string AlsText(string html)
    {
        var s = Regex.Replace(html, @"<\s*(br|/p|/li|/h[1-4]|/tr|/div)\s*/?>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, @"<\s*li[^>]*>", "• ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<[^>]+>", "");
        return Regex.Replace(WebUtility.HtmlDecode(s), @"\n{3,}", "\n\n").Trim();
    }

    /// <summary>Text ohne HTML (ältere Nachrichten) als HTML-Absätze.</summary>
    public static string AusText(string text) =>
        string.Join("", text.Replace("\r\n", "\n").Split("\n\n").Select(a => $"<p>{WebUtility.HtmlEncode(a).Replace("\n", "<br>")}</p>"));

    /// <summary>Enthält der Text HTML-Auszeichnung (der Editor liefert Text mit eingestreuten Tags, nicht immer mit einem Tag am Anfang)?</summary>
    public static bool IstHtml(string text) => Regex.IsMatch(text, @"<\s*/?\s*[a-zA-Z][a-zA-Z0-9]*(\s[^>]*)?/?>");
}
