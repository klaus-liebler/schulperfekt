using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Domain.Tests;

/// <summary>Änderung ab Datum, Korrektur und Beenden auf der Zeitachse (FK-00, UC-203).</summary>
public sealed class ZeitachseTests
{
    private static Vorgang V(string? grund = null) => new() { Art = "Test", Zeitpunkt = DateTimeOffset.UtcNow, Grund = grund };

    private static readonly Guid Person = Guid.NewGuid();

    [Fact]
    public void Aenderung_ab_Datum_grenzt_alte_Version_ab()
    {
        var alt = Zeitachse.Erfassen(new Kontaktweg { PersonId = Person, Wert = "0171 1" }, new DateOnly(2026, 1, 1), null, V());
        var neu = new Kontaktweg { PersonId = Person, Wert = "0171 2" };
        var a = Zeitachse.Setzen([alt], neu, new DateOnly(2026, 9, 1), null, V(), Erfassungsart.AenderungAbDatum);

        a.Ersetzt.ShouldBe([alt]);
        alt.IstAktuell.ShouldBeFalse();
        a.Neu.Count.ShouldBe(2);
        var links = a.Neu.Single(n => n.Erfassungsart == Erfassungsart.Abgrenzung);
        links.Wert.ShouldBe("0171 1");
        links.GueltigBis.ShouldBe(new DateOnly(2026, 9, 1));
        neu.GueltigVon.ShouldBe(new DateOnly(2026, 9, 1));
        neu.GueltigBis.ShouldBeNull();
    }

    [Fact]
    public void Zeitraum_in_der_Mitte_laesst_rechten_Teil_stehen()
    {
        var alt = Zeitachse.Erfassen(new Kontaktweg { PersonId = Person, Wert = "A" }, new DateOnly(2026, 1, 1), null, V());
        var a = Zeitachse.Setzen([alt], new Kontaktweg { PersonId = Person, Wert = "B" }, new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 1), V(),
            Erfassungsart.AenderungAbDatum);
        a.Neu.Select(n => (n.Wert, n.GueltigVon, n.GueltigBis)).OrderBy(x => x.GueltigVon).ShouldBe([
            ("A", new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 1)),
            ("B", new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 1)),
            ("A", new DateOnly(2026, 4, 1), (DateOnly?)null),
        ]);
    }

    [Fact]
    public void Korrektur_braucht_Grund()
    {
        var alt = Zeitachse.Erfassen(new Kontaktweg { PersonId = Person, Wert = "A" }, new DateOnly(2026, 1, 1), null, V());
        Should.Throw<FachlicherFehler>(() => Zeitachse.Setzen([alt], new Kontaktweg { PersonId = Person, Wert = "B" }, alt.GueltigVon, null, V(),
            Erfassungsart.Korrektur)).Grundcode.ShouldBe("GRUND_FEHLT");
    }

    [Fact]
    public void Beenden_ohne_neuen_Wert()
    {
        var alt = Zeitachse.Erfassen(new Kontaktweg { PersonId = Person, Wert = "A" }, new DateOnly(2026, 1, 1), null, V());
        var a = Zeitachse.Setzen<Kontaktweg>([alt], null, new DateOnly(2026, 6, 1), null, V(), Erfassungsart.AenderungAbDatum);
        a.Neu.Single().GueltigBis.ShouldBe(new DateOnly(2026, 6, 1));
    }

    [Fact]
    public void Stundeninstanz_Id_ist_deterministisch()
    {
        var u = Guid.NewGuid();
        Stundenplan.Stundeninstanz.IdFuer(new DateOnly(2026, 9, 14), 3, u).ShouldBe(Stundenplan.Stundeninstanz.IdFuer(new DateOnly(2026, 9, 14), 3, u));
        Stundenplan.Stundeninstanz.IdFuer(new DateOnly(2026, 9, 14), 3, u).ShouldNotBe(Stundenplan.Stundeninstanz.IdFuer(new DateOnly(2026, 9, 14), 4, u));
    }
}
