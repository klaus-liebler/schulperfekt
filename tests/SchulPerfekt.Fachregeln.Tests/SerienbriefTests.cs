using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Anreden, Platzhalter und HTML-Bereinigung der Elternbriefe (Klaus, 24.11.2026).</summary>
public sealed class SerienbriefTests
{
    [Theory]
    [InlineData(Anredeart.Formal, Anredegeschlecht.Maennlich, "Sehr geehrter Herr Meier,")]
    [InlineData(Anredeart.Formal, Anredegeschlecht.Weiblich, "Sehr geehrte Frau Meier,")]
    [InlineData(Anredeart.Formal, Anredegeschlecht.Neutral, "Guten Tag Dieter Meier,")]
    [InlineData(Anredeart.Freundlich, Anredegeschlecht.Maennlich, "Guten Tag Herr Meier,")]
    [InlineData(Anredeart.Freundlich, Anredegeschlecht.Neutral, "Guten Tag Dieter Meier,")]
    [InlineData(Anredeart.FreundschaftlichSie, Anredegeschlecht.Maennlich, "Hallo Herr Meier,")]
    [InlineData(Anredeart.FreundschaftlichSie, Anredegeschlecht.Neutral, "Hallo Dieter Meier,")]
    [InlineData(Anredeart.Du, Anredegeschlecht.Maennlich, "Hallo Dieter,")]
    public void Anrede_je_Art_und_Geschlecht(Anredeart art, Anredegeschlecht g, string erwartet) =>
        Anrede.Bilden(art, g, "Dieter", "Meier").ShouldBe(erwartet);

    [Fact]
    public void Platzhalter_werden_eingesetzt_und_maskiert_unbekannte_bleiben_sichtbar()
    {
        var w = new Serienbriefwerte("Julia", "Berger", Anredegeschlecht.Weiblich, [("Mia", "Krause", "2b"), ("Ben", "Krause", "1a")]);
        var html = Serienbrief.Einsetzen("<p>{{Anrede formal}}</p><p>{{ vorname kind }} – {{Klasse}} – {{Name Eltern}} – {{Unsinn}}</p>", w);
        html.ShouldContain("Sehr geehrte Frau Berger,");
        html.ShouldContain("Mia und Ben – 2b und 1a – Julia Berger – {{Unsinn}}");
        Serienbrief.Unbekannte("{{Anrede Du}} {{Unsinn}}").ShouldBe(["Unsinn"]);
        Serienbrief.Einsetzen("{{Name Eltern}}", w with { ElternVorname = "<b>X</b>" }).ShouldNotContain("<b>");
    }

    [Fact]
    public void Bereinigung_entfernt_Skripte_Ereignisse_und_gefaehrliche_Links()
    {
        var roh = """<p onclick="alert(1)" style="color: red; position: absolute">Hallo <script>alert(2)</script><b>fett</b> <a href="javascript:alert(3)">x</a> """
                  + """<a href="https://lindenhof.example/info">Info</a><img src=x onerror=alert(4)><iframe src="https://boese.example"></iframe></p>""";
        var s = HtmlBereinigung.Bereinigen(roh);
        s.ShouldNotContain("script");
        s.ShouldNotContain("onclick");
        s.ShouldNotContain("onerror");
        s.ShouldNotContain("javascript");
        s.ShouldNotContain("iframe");
        s.ShouldNotContain("position");
        s.ShouldContain("""<p style="color: red">""");
        s.ShouldContain("<b>fett</b>");
        s.ShouldContain("""href="https://lindenhof.example/info" rel="noopener" target="_blank""");
        HtmlBereinigung.AlsText("<p>Liebe Eltern,</p><ul><li>eins</li></ul>").ShouldBe("Liebe Eltern,\n• eins");
    }
}
