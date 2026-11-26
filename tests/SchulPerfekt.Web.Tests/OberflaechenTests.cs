using System.Reflection;
using System.Text.Json;
using SchulPerfekt.Application.Kern;

namespace SchulPerfekt.Web.Tests;

/// <summary>
/// Tourprüfung (FK-11 R10): jedes Ziel jedes Tourschritts muss als sichtbarer Text in den Oberflächendateien vorkommen; wird eine Beschriftung
/// umbenannt, scheitert der Build und die Tour wird im selben Commit angepasst. Dazu Architekturregeln der Oberfläche.
/// </summary>
public sealed class OberflaechenTests
{
    private static string Wurzel()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "SchulPerfekt.slnx")))
        {
            d = d.Parent;
        }

        return d!.FullName;
    }

    public static TheoryData<string> Touren() => [.. Directory.GetFiles(Path.Combine(Wurzel(), "touren"), "*.json").Select(f => Path.GetFileName(f)!)];

    [Theory]
    [MemberData(nameof(Touren))]
    public void Jedes_Tourziel_steht_in_der_Oberflaeche(string datei)
    {
        var tour = JsonDocument.Parse(File.ReadAllText(Path.Combine(Wurzel(), "touren", datei))).RootElement;
        var seiten = string.Join("\n", Directory.GetFiles(Path.Combine(Wurzel(), "src", "SchulPerfekt.Web", "Components"), "*.razor", SearchOption.AllDirectories).Select(File.ReadAllText));
        foreach (var schritt in tour.GetProperty("schritte").EnumerateArray())
        {
            var ziel = schritt.GetProperty("ziel").GetString()!;
            seiten.ShouldContain(ziel, Case.Sensitive, $"Tour {datei}: Ziel „{ziel}“ fehlt in der Oberfläche");
        }

        var start = tour.GetProperty("start").GetString()!;
        seiten.ShouldContain($"@page \"/{start}", Case.Sensitive, $"Tour {datei}: Startseite /{start} fehlt");
    }

    [Fact]
    public void Nur_der_Postausgang_wirkt_nach_aussen_FK00_R10()
    {
        var anwendung = typeof(Ausfuehrung).Assembly;
        var verboten = anwendung.GetTypes()
            .Where(t => t.Name != "Postausgang")
            .Where(t => t.GetConstructors().Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(IZustellkanal)
                                                                               || p.ParameterType == typeof(IEnumerable<IZustellkanal>))))
            .Select(t => t.FullName).ToList();
        verboten.ShouldBeEmpty();
    }

    [Fact]
    public void Keine_Personendaten_in_Logausgaben()
    {
        // Logs nennen Personen nur pseudonym (Ids): kein Log-Aufruf mit Namen-Platzhaltern in Quelltexten.
        var quellen = Directory.GetFiles(Path.Combine(Wurzel(), "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));
        foreach (var datei in quellen)
        {
            foreach (var zeile in File.ReadLines(datei).Where(z => z.Contains(".Log", StringComparison.Ordinal)))
            {
                zeile.ShouldNotContain("{Name}", Case.Sensitive, datei);
                zeile.ShouldNotContain("{Nachname}", Case.Sensitive, datei);
                zeile.ShouldNotContain("{Vorname}", Case.Sensitive, datei);
            }
        }
    }

    [Fact]
    public void Jede_Seite_hat_eine_Rechteangabe()
    {
        var ohne = Directory.GetFiles(Path.Combine(Wurzel(), "src", "SchulPerfekt.Web", "Components", "Pages"), "*.razor", SearchOption.AllDirectories)
            .Where(f => !File.ReadAllText(f).Contains("[Authorize]", StringComparison.Ordinal) && !File.ReadAllText(f).Contains("[AllowAnonymous]", StringComparison.Ordinal))
            .Select(Path.GetFileName).ToList();
        ohne.ShouldBeEmpty();
    }

    [Fact]
    public void Gesperrte_Aktionen_werden_erklaert()
    {
        typeof(Web.Components.Bausteine.BegruendeterButton).GetProperty("Freigabe", BindingFlags.Public | BindingFlags.Instance).ShouldNotBeNull();
    }
}
