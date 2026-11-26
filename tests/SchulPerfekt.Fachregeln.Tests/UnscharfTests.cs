using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Fehlertolerante Suche (FA-3227): so treffen, wie Menschen tippen.</summary>
public sealed class UnscharfTests
{
    [Theory]
    [InlineData("brenner", "Annette Brenner")]
    [InlineData("Bren", "Annette Brenner")]
    [InlineData("brener", "Annette Brenner")]          // fehlender Buchstabe
    [InlineData("brenenr", "Annette Brenner")]         // vertauschte Nachbarn
    [InlineData("anette brener", "Annette Brenner")]   // zwei Wörter, beide mit Fehler
    [InlineData("kathrin lornz", "Katrin Lorenz")]
    [InlineData("müller", "Jonas Mueller")]             // ü = ue
    [InlineData("muller", "Jonas Müller")]              // Umlaut ohne e
    [InlineData("strasse", "Hauptstraße")]              // ß = ss, Wortinneres
    [InlineData("jose", "José Álvarez")]                // Akzente
    [InlineData("meyer-schmidt", "Lena Meyer Schmidt")] // Bindestrich
    [InlineData("2b", "Klasse 2b")]
    public void Trifft(string eingabe, string text) => Unscharf.Passt(eingabe, text).ShouldBeTrue();

    [Theory]
    [InlineData("brenner", "Katrin Lorenz")]
    [InlineData("xy", "Annette Brenner")]
    [InlineData("anna", "Paul Winter")]
    [InlineData("", "Annette Brenner")]
    [InlineData("hansen weber", "Peter Hansen")]        // jedes Wort muss passen
    public void Trifft_nicht(string eingabe, string text) => Unscharf.Passt(eingabe, text).ShouldBeFalse();

    [Fact]
    public void Genaue_Treffer_vor_Anfaengen_vor_Tippfehlern()
    {
        var namen = new[] { "Lena Brennermann", "Annette Brener", "Annette Brenner" };
        Unscharf.Ordnen("brenner", namen, n => n).ShouldBe(["Annette Brenner", "Lena Brennermann", "Annette Brener"]);
    }

    [Fact]
    public void Abstand_kennt_Vertauschungen() => Unscharf.Abstand("brenenr", "brenner").ShouldBe(1);
}
