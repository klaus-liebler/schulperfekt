using System.Globalization;
using System.Text;

namespace SchulPerfekt.Application.Stundenplan;

/// <summary>
/// Leser für den Untis-Stundenplanexport GPU001.TXT (Fahrplan I5, FA-301 ff.) ⚑ prüfen gegen einen echten Export.
/// Erwartete Spalten: Unterrichtsnummer, Klasse, Lehrkraft, Fach, Raum, Tag (1 = Montag … 5 = Freitag), Stunde; weitere Spalten werden ignoriert.
/// Trennzeichen Komma oder Semikolon, Felder mit oder ohne Anführungszeichen. Ergebnis sind Zeilen im SchulPerfekt-Importformat
/// „Wochentag;Stunde;Klasse;Kürzel;Fach;Raum“; nicht lesbare Zeilen bleiben stehen und erscheinen im Import als Befund (NFA-21: nichts verschwindet still).
/// </summary>
public static class Untis
{
    private static readonly string[] Tage = ["", "Mo", "Di", "Mi", "Do", "Fr", "Sa"];

    /// <summary>Sieht der Inhalt wie GPU001 aus (7 oder mehr Felder, Tag und Stunde als Zahlen an Position 6 und 7)?</summary>
    public static bool IstGpu001(string inhalt)
    {
        var erste = Zeilen(inhalt).FirstOrDefault();
        if (erste is null)
        {
            return false;
        }

        var f = Felder(erste);
        return f.Count >= 7 && int.TryParse(f[5], CultureInfo.InvariantCulture, out var tag) && tag is >= 1 and <= 6
               && int.TryParse(f[6], CultureInfo.InvariantCulture, out _);
    }

    public static string InPlanzeilen(string gpu001)
    {
        var sb = new StringBuilder();
        foreach (var zeile in Zeilen(gpu001))
        {
            var f = Felder(zeile);
            if (f.Count >= 7 && int.TryParse(f[5], CultureInfo.InvariantCulture, out var tag) && tag is >= 1 and <= 6
                && int.TryParse(f[6], CultureInfo.InvariantCulture, out var stunde) && f[1].Length > 0 && f[3].Length > 0)
            {
                sb.Append(Tage[tag]).Append(';').Append(stunde.ToString(CultureInfo.InvariantCulture)).Append(';').Append(f[1]).Append(';').Append(f[2]).Append(';')
                    .Append(f[3]).Append(';').Append(f[4]).Append('\n');
            }
            else
            {
                sb.Append(zeile.Replace(';', ',')).Append('\n'); // unverändert durchreichen → Befund „Format nicht lesbar“
            }
        }

        return sb.ToString();
    }

    private static IEnumerable<string> Zeilen(string inhalt) =>
        inhalt.Split('\n').Select(z => z.Trim().TrimEnd('\r')).Where(z => z.Length > 0 && !z.StartsWith('#'));

    /// <summary>Felder einer CSV-Zeile mit Komma oder Semikolon, Anführungszeichen optional („"1a","KRA"“).</summary>
    public static IReadOnlyList<string> Felder(string zeile)
    {
        var trenner = zeile.Count(c => c == ';') > zeile.Count(c => c == ',') ? ';' : ',';
        var felder = new List<string>();
        var sb = new StringBuilder();
        var inAnfuehrung = false;
        foreach (var c in zeile)
        {
            if (c == '"')
            {
                inAnfuehrung = !inAnfuehrung;
            }
            else if (c == trenner && !inAnfuehrung)
            {
                felder.Add(sb.ToString().Trim());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }

        felder.Add(sb.ToString().Trim());
        return felder;
    }
}
