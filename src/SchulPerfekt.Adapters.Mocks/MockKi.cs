using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Ki;

namespace SchulPerfekt.Adapters.Mocks;

/// <summary>
/// KI-Mock (FK-10): übersetzt typische deutsche Wunschsätze regelbasiert in Bausteine – wie ein Sprachmodell mit Ausgabeschema, aber
/// reproduzierbar und ohne Netz. Ein Cloud-Adapter (z. B. Claude) setzt denselben Port um; Pseudonymisierung und Prüfung bleiben gleich.
/// </summary>
public sealed class MockKiAnbieter : IKiAnbieter
{
    private static readonly Dictionary<string, string> Tage = new(StringComparer.OrdinalIgnoreCase)
    {
        ["montag"] = "Mo", ["dienstag"] = "Di", ["mittwoch"] = "Mi", ["donnerstag"] = "Do", ["freitag"] = "Fr",
    };

    private static readonly TimeSpan Grenze = TimeSpan.FromSeconds(1);

    public string Name => "Mock (regelbasiert)";

    public bool Lokal => true;

    public Task<KiAntwort> AufrufenAsync(KiAnfrage anfrage, CancellationToken abbruch)
    {
        var person = anfrage.Kontext["person"];
        var faecher = anfrage.Kontext.GetValueOrDefault("faecher", "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(f => f.Split('=')).Where(f => f.Length == 2).ToDictionary(f => f[1], f => f[0], StringComparer.OrdinalIgnoreCase);
        var zeiten = anfrage.Kontext.GetValueOrDefault("zeitraster", "").Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(z => z.Split('=')).Where(z => z.Length == 2)
            .Select(z => (Nr: int.Parse(z[0], CultureInfo.InvariantCulture), Beginn: TimeOnly.Parse(z[1].Split('-')[0], CultureInfo.InvariantCulture))).ToList();
        var regeln = new List<KiRegel>();
        var nicht = new List<KiNichtAbbildbar>();
        foreach (var satz in Regex.Split(anfrage.Eingabe, @"(?<![0-9])[.!?]\s*", RegexOptions.None, Grenze).Select(s => s.Trim()).Where(s => s.Length > 0))
        {
            var erkannt = false;
            var tage = Regex.Matches(satz, @"\b(montag|dienstag|mittwoch|donnerstag|freitag)s?\b", RegexOptions.IgnoreCase, Grenze)
                .Select(m => Tage[m.Groups[1].Value]).Distinct().ToList();
            var alleTage = tage.Count == 0 ? "Mo,Di,Mi,Do,Fr" : string.Join(",", tage);

            var ab = Regex.Match(satz, @"(erst ab der|nicht vor der|ab der)\s+(\d)\.", RegexOptions.IgnoreCase, Grenze);
            if (ab.Success && int.Parse(ab.Groups[2].Value, CultureInfo.InvariantCulture) > 1)
            {
                regeln.Add(Regel("NichtVerfuegbar", ("person", person), ("tage", alleTage), ("von", "1"), ("bis", (int.Parse(ab.Groups[2].Value, CultureInfo.InvariantCulture) - 1).ToString(CultureInfo.InvariantCulture))));
                erkannt = true;
            }

            var uhr = Regex.Match(satz, @"nie vor\s+(\d{1,2})(?::(\d{2}))?\s*Uhr", RegexOptions.IgnoreCase, Grenze);
            if (uhr.Success && zeiten.Count > 0)
            {
                var grenze = new TimeOnly(int.Parse(uhr.Groups[1].Value, CultureInfo.InvariantCulture), uhr.Groups[2].Success ? int.Parse(uhr.Groups[2].Value, CultureInfo.InvariantCulture) : 0);
                var vorher = zeiten.Where(z => z.Beginn < grenze).Select(z => z.Nr).DefaultIfEmpty(0).Max();
                if (vorher > 0)
                {
                    regeln.Add(Regel("NichtVerfuegbar", ("person", person), ("tage", alleTage), ("von", "1"), ("bis", vorher.ToString(CultureInfo.InvariantCulture))));
                    erkannt = true;
                }
            }

            var nichtIn = Regex.Match(satz, @"nicht in der\s+(\d)\.(?:\s*(?:und|bis|-)\s*(\d)\.)?", RegexOptions.IgnoreCase, Grenze);
            if (nichtIn.Success)
            {
                var von = nichtIn.Groups[1].Value;
                regeln.Add(Regel("NichtVerfuegbar", ("person", person), ("tage", alleTage), ("von", von), ("bis", nichtIn.Groups[2].Success ? nichtIn.Groups[2].Value : von)));
                erkannt = true;
            }

            foreach (var (name, kuerzel) in faecher)
            {
                if (Regex.IsMatch(satz, $@"(ungern|nicht gern|lieber kein|möglichst kein)\w*\s+(\w+\s+)?{Regex.Escape(name)}", RegexOptions.IgnoreCase, Grenze))
                {
                    regeln.Add(Regel("UngernFach", ("person", person), ("fach", kuerzel)));
                    erkannt = true;
                }
            }

            var hoechstens = Regex.Match(satz, @"höchstens\s+(\d+)\s+Vertretung\w*\s+(?:pro|je|am|in der)\s+(Tag|Woche)", RegexOptions.IgnoreCase, Grenze);
            if (hoechstens.Success)
            {
                regeln.Add(Regel(hoechstens.Groups[2].Value.Equals("Tag", StringComparison.OrdinalIgnoreCase) ? "HoechstensJeTag" : "HoechstensJeWoche",
                    ("person", person), ("anzahl", hoechstens.Groups[1].Value)));
                erkannt = true;
            }

            if (Regex.IsMatch(satz, @"\bL_\d{2}\b", RegexOptions.None, Grenze) && !satz.Contains(person, StringComparison.Ordinal) || Regex.IsMatch(satz, @"\bmit (Herrn?|Frau)\b", RegexOptions.IgnoreCase, Grenze))
            {
                nicht.Add(new KiNichtAbbildbar(satz, "Der Wunsch bezieht sich auf eine dritte Person; dafür gibt es keinen Baustein (F4)."));
                continue;
            }

            if (!erkannt)
            {
                nicht.Add(new KiNichtAbbildbar(satz, "Passt in keinen Baustein des Katalogs; wird als Hinweis für die planende Person gespeichert."));
            }
        }

        var ausgabe = JsonSerializer.Serialize(new KiUebersetzung(regeln, nicht, []), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        return Task.FromResult(new KiAntwort("mock-1", ausgabe, 0m));
    }

    private static KiRegel Regel(string baustein, params (string, string)[] p) =>
        new(baustein, p.ToDictionary(x => x.Item1, x => x.Item2), "weich", baustein == "NichtVerfuegbar" ? "Hoch" : "Mittel", baustein);
}

public static partial class Registrierung
{
    static partial void KiRegistrierung(IServiceCollection dienste) => dienste.AddSingleton<IKiAnbieter, MockKiAnbieter>();
}
