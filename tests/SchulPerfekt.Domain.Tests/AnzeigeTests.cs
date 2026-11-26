using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Schuljahreswechsel;

namespace SchulPerfekt.Domain.Tests;

/// <summary>Anzeigetexte statt interner Namen (Designschema „Bausteine“).</summary>
public sealed class AnzeigeTests
{
    [Fact]
    public void Aufzaehlungswerte_erscheinen_als_Klartext()
    {
        Eigentumsmodell.Schulgeraet.Anzeigetext().ShouldBe("Schulgerät");
        Wechselstatus.InBearbeitung.Anzeigetext().ShouldBe("in Bearbeitung");
        Wechselstatus.Zurueckgenommen.Anzeigetext().ShouldBe("Zurückgenommen");
        Zugehoerigkeitsart.Schueler.Anzeigetext().ShouldBe("Schüler/in");
        Geschlecht.Maennlich.Anzeigetext().ShouldBe("Männlich");
        Kontaktart.Mail.Anzeigetext().ShouldBe("E-Mail");
    }

    [Theory]
    [InlineData("Fehlzeitgruende", "Fehlzeitgründe")]
    [InlineData("Aendern", "Ändern")]
    [InlineData("Ueberspringen", "Überspringen")]
    [InlineData("Steuer", "Steuer")]
    [InlineData("Quelle", "Quelle")]
    [InlineData("aktuell", "aktuell")]
    [InlineData("Bauer", "Bauer")]
    public void Umlaute_nur_wo_sie_hingehoeren(string ein, string aus) => Anzeige.Umlaute(ein).ShouldBe(aus);

    [Fact]
    public void Auswahlliste_traegt_Wert_und_Text()
    {
        var liste = Anzeige.Liste<Eigentumsmodell>();
        liste.Count.ShouldBe(3);
        liste.ShouldContain(a => a.Wert == Eigentumsmodell.Leihgeraet && a.Text == "Leihgerät");
    }
}
