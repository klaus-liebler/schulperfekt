using System.Globalization;

using CorePerfect.Sprache;
using CorePerfect.Sprache.Werkzeug;

namespace SchulPerfekt.Web.Tests;

/// <summary>Mehrsprachige Oberfläche (coreperfect, WK-701 ff.): Sprachpakete der Web-Oberfläche vollständig und eingebettet.</summary>
public sealed class SprachenTests
{
    private static string Wurzel([System.Runtime.CompilerServices.CallerFilePath] string quelle = "")
    {
        var verzeichnis = new FileInfo(quelle).Directory;
        while (verzeichnis is not null && !File.Exists(Path.Combine(verzeichnis.FullName, "SchulPerfekt.slnx")))
        {
            verzeichnis = verzeichnis.Parent;
        }

        return verzeichnis?.FullName ?? throw new InvalidOperationException("SchulPerfekt.slnx nicht gefunden");
    }

    [Fact]
    public void Texte_der_Oberflaeche_sind_in_allen_Sprachen_uebersetzt()
    {
        var befunde = Pruefung.Projekt(Path.Combine(Wurzel(), "src", "SchulPerfekt.Web"), ["en", "es", "ar", "uk"]);
        befunde.Where(b => b.Fehler).Select(b => b.ToString()).ShouldBeEmpty();
    }

    [Fact]
    public void Menue_erscheint_in_der_gewaehlten_Sprache()
    {
        var texte = new Texte(Sprachpakete.AusAssemblies(typeof(SchulPerfekt.Web.Components.App).Assembly));
        var (formate, oberflaeche) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            Kultur.Setzen(CorePerfect.Sprache.Sprachen.Arabisch);
            texte["Heute"].ShouldBe("اليوم");
            texte["Klassenbuch"].ShouldBe("سجل الصف");
            Kultur.Setzen(CorePerfect.Sprache.Sprachen.Deutsch);
            texte["Heute"].ShouldBe("Heute");
        }
        finally
        {
            CultureInfo.CurrentCulture = formate;
            CultureInfo.CurrentUICulture = oberflaeche;
        }
    }
}
