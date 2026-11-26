using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Sprachagent (FA-3102 ff.): fester Ablauf, Identifikation vor Eintragung, Notfall immer zum Menschen.</summary>
public sealed class SprachagentTests
{
    private static readonly DateOnly Heute = new(2026, 11, 24); // Dienstag
    private static readonly Anrufkind Mia = new(Guid.NewGuid(), "Mia", new DateOnly(2018, 3, 12));
    private static readonly Anrufer Mutter = new(Guid.NewGuid(), "Julia Berger", false, new DateOnly(1988, 2, 2), [Mia]);

    [Fact]
    public void Krankmeldung_nach_Identifikation_und_Bestaetigung()
    {
        var a = Sprachagent.Weiter(Anrufzustand.Neu(Mutter), "Mia ist krank, sie hat Fieber", Heute);
        a.Zustand.Schritt.ShouldBe(Anrufschritt.Identifikation);
        a = Sprachagent.Weiter(a.Zustand, "12. März 2018", Heute);
        a.Zustand.Identifiziert.ShouldBeTrue();
        a.Zustand.KindId.ShouldBe(Mia.Id);
        a = Sprachagent.Weiter(a.Zustand, "bis Freitag", Heute);
        a.Zustand.Bis.ShouldBe(new DateOnly(2026, 11, 27));
        a.Ansage.ShouldContain("Freitag");
        a.Eintragen.ShouldBeFalse("erst nach Bestätigung");
        a = Sprachagent.Weiter(a.Zustand, "Ja, genau", Heute);
        a.Eintragen.ShouldBeTrue();
        a.Zustand.Schritt.ShouldBe(Anrufschritt.Fertig);
    }

    [Fact]
    public void Falsches_Geburtsdatum_zweimal_wird_Rueckruf()
    {
        var a = Sprachagent.Weiter(Anrufzustand.Neu(Mutter), "Mia ist krank", Heute);
        a = Sprachagent.Weiter(a.Zustand, "01.01.2019", Heute);
        a.Zustand.Schritt.ShouldBe(Anrufschritt.Identifikation);
        a = Sprachagent.Weiter(a.Zustand, "02.01.2019", Heute);
        a.Zustand.Schritt.ShouldBe(Anrufschritt.Rueckruf);
        a.RueckrufAnlegen.ShouldBeTrue();
        a.Eintragen.ShouldBeFalse();
    }

    [Theory]
    [InlineData("Es brennt in der Turnhalle!")]
    [InlineData("Mia hatte einen Unfall")]
    [InlineData("Da ist jemand mit einer Waffe")]
    public void Notfall_geht_sofort_an_einen_Menschen(string satz)
    {
        var a = Sprachagent.Weiter(Anrufzustand.Neu(Mutter), satz, Heute);
        a.Zustand.Schritt.ShouldBe(Anrufschritt.Weiterleitung);
        a.Ansage.ShouldContain("112");
    }

    [Fact]
    public void Unbekannte_Nummer_und_anderes_Anliegen_werden_Rueckruf()
    {
        Sprachagent.Weiter(Anrufzustand.Neu(null), "Paul ist krank", Heute).Zustand.Schritt.ShouldBe(Anrufschritt.Rueckruf);
        var a = Sprachagent.Weiter(Anrufzustand.Neu(Mutter), "Ich habe eine Frage zum Ausflug", Heute);
        a.Zustand.Schritt.ShouldBe(Anrufschritt.Rueckruf);
        Sprachagent.Weiter(a.Zustand, "Wann fährt der Bus?", Heute).RueckrufAnlegen.ShouldBeTrue();
    }

    [Fact]
    public void Dauer_wird_verstanden()
    {
        Sprachagent.Datum("morgen", Heute, false).ShouldBe(Heute.AddDays(1));
        Sprachagent.Datum("heute", Heute, false).ShouldBe(Heute);
        Sprachagent.Datum("bis zum 26.11.", Heute, false).ShouldBe(new DateOnly(2026, 11, 26));
        Sprachagent.Datum("montag", Heute, false).ShouldBe(new DateOnly(2026, 11, 30));
        Sprachagent.Datum("morgen", Heute, nurVergangenheit: true).ShouldBeNull();
    }
}
