using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Fachregeln.Tests;

/// <summary>Grenzfälle aus FK-07 und FK-08 als Testfälle (architektur.md „Tests“).</summary>
public sealed class FehlzeitregelTests
{
    private static readonly Bewertungsregeln Regeln = new(true, 3, 4);
    private static readonly DateTimeOffset Beginn = new(2026, 9, 14, 6, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FristEnde = Beginn.AddDays(5);

    [Fact]
    public void Krankmeldung_nach_der_Erfassung_entschuldigt_nicht_automatisch()
    {
        // Kind fehlt in der 1. Stunde, Mutter meldet um 8:20 (nach Beginn): Beobachtung bleibt, Bewertung offen.
        var e = Fehlzeitregel.Bewerten(Beobachtungswert.Abwesend, [new Erklaerung(Erklaerungsart.Krankmeldung, Beginn.AddMinutes(20))],
            Beginn, 1, FristEnde, Beginn.AddHours(2), Regeln);
        e.Bewertung.ShouldBe(Fehlzeitbewertung.Offen);
    }

    [Fact]
    public void Krankmeldung_vor_Beginn_gilt_als_entschuldigt_E1()
    {
        var e = Fehlzeitregel.Bewerten(Beobachtungswert.Abwesend, [new Erklaerung(Erklaerungsart.Krankmeldung, Beginn.AddMinutes(-50))],
            Beginn, 1, FristEnde, Beginn.AddHours(2), Regeln);
        e.Bewertung.ShouldBe(Fehlzeitbewertung.Entschuldigt);
        e.Begruendung.ShouldContain("Krankmeldung bis Unterrichtsbeginn");
    }

    [Fact]
    public void Krank_gemeldet_aber_anwesend_ist_keine_Fehlzeit()
    {
        var e = Fehlzeitregel.Bewerten(Beobachtungswert.Anwesend, [new Erklaerung(Erklaerungsart.Krankmeldung, Beginn.AddHours(-1))],
            Beginn, 1, FristEnde, Beginn, Regeln);
        e.IstFehlzeit.ShouldBeFalse();
    }

    [Fact]
    public void Ohne_Erklaerung_nach_Frist_unentschuldigt()
    {
        Fehlzeitregel.Bewerten(Beobachtungswert.Abwesend, [], Beginn, 1, FristEnde, FristEnde.AddMinutes(1), Regeln)
            .Bewertung.ShouldBe(Fehlzeitbewertung.Unentschuldigt);
    }

    [Fact]
    public void Attestpflicht_ab_Tag_4_verlangt_Attest()
    {
        var ohne = Fehlzeitregel.Bewerten(Beobachtungswert.Abwesend, [new Erklaerung(Erklaerungsart.Entschuldigung, Beginn, Angenommen: true)],
            Beginn, 4, FristEnde, Beginn, Regeln);
        ohne.Bewertung.ShouldBe(Fehlzeitbewertung.Offen);
        var mit = Fehlzeitregel.Bewerten(Beobachtungswert.Abwesend, [new Erklaerung(Erklaerungsart.Entschuldigung, Beginn, true, Attest: true)],
            Beginn, 4, FristEnde, Beginn, Regeln);
        mit.Bewertung.ShouldBe(Fehlzeitbewertung.Entschuldigt);
    }

    [Fact]
    public void Klassenfahrt_ist_schulisch_veranlasst()
    {
        Fehlzeitregel.Bewerten(null, [new Erklaerung(Erklaerungsart.SchulischeVeranstaltung, Beginn)], Beginn, 1, FristEnde, Beginn, Regeln)
            .Bewertung.ShouldBe(Fehlzeitbewertung.SchulischVeranlasst);
    }
}

public sealed class BestaetigungsregelTests
{
    private static readonly Guid Mutter = Guid.NewGuid();
    private static readonly Guid Vater = Guid.NewGuid();

    [Fact]
    public void Regel_alle_bei_getrennten_Eltern_erst_teilweise_dann_erfuellt()
    {
        var pflichtige = new[] { new Pflichtige(Mutter, true), new Pflichtige(Vater, true) };
        Bestaetigungsregel.Stand(Bestaetigungspflicht.Alle, pflichtige, [new Antwort(Mutter, "gelesen")]).ShouldBe(Bestaetigungsstand.Teilweise);
        Bestaetigungsregel.Stand(Bestaetigungspflicht.Alle, pflichtige, [new Antwort(Mutter, "gelesen"), new Antwort(Vater, "gelesen")])
            .ShouldBe(Bestaetigungsstand.Erfuellt);
    }

    [Fact]
    public void Widersprechende_Antworten_ergeben_Konflikt_R7()
    {
        var pflichtige = new[] { new Pflichtige(Mutter, true), new Pflichtige(Vater, true) };
        Bestaetigungsregel.Stand(Bestaetigungspflicht.MindestensEiner, pflichtige, [new Antwort(Mutter, "zusage"), new Antwort(Vater, "absage")])
            .ShouldBe(Bestaetigungsstand.Konflikt);
    }

    [Fact]
    public void Familie_ohne_Portal_ist_nicht_zustellbar_bis_Papier_zurueck()
    {
        Bestaetigungsregel.Stand(Bestaetigungspflicht.MindestensEiner, [new Pflichtige(Mutter, false)], []).ShouldBe(Bestaetigungsstand.NichtZustellbar);
    }
}

public sealed class FamilienregelTests
{
    [Theory]
    [InlineData(SorgeartRegel.GemeinsamesSorgerecht, BefugnisRegel.Zustellung, true)]
    [InlineData(SorgeartRegel.ElternteilOhneSorgerecht, BefugnisRegel.Auskunft, false)]
    [InlineData(SorgeartRegel.Erziehungsbeauftragt, BefugnisRegel.Krankmeldung, true)]
    [InlineData(SorgeartRegel.Erziehungsbeauftragt, BefugnisRegel.Zustellung, false)]
    [InlineData(SorgeartRegel.Pflegeeltern, BefugnisRegel.Einwilligung, false)]
    public void Standardbefugnisse_je_Art(SorgeartRegel art, BefugnisRegel befugnis, bool erwartet) =>
        Befugnisregel.Standard(art, befugnis).ShouldBe(erwartet);

    [Fact]
    public void Volljaehrigkeit_am_Geburtstag()
    {
        var geburt = new DateOnly(2009, 3, 15);
        Lebensalter.Volljaehrig(geburt, new DateOnly(2027, 3, 14)).ShouldBeFalse();
        Lebensalter.Volljaehrig(geburt, new DateOnly(2027, 3, 15)).ShouldBeTrue();
    }

    [Fact]
    public void Beurlaubung_vor_Ferien_entscheidet_die_Schulleitung()
    {
        var ferien = new[] { (new DateOnly(2026, 12, 23), new DateOnly(2027, 1, 6)) };
        Beurlaubungsregel.Bestimmen(new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 22), 1, 1, ferien).Klassenleitung.ShouldBeFalse();
        Beurlaubungsregel.Bestimmen(new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 25), 1, 1, ferien).Klassenleitung.ShouldBeTrue();
    }
}
