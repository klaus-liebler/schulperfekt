using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Domain.Tests;

/// <summary>Pseudonyme aus dem Hash der vollen Id (NFA-20), nicht aus dem Zeitstempel-Präfix der UUIDv7.</summary>
public sealed class PseudonymTests
{
    [Fact]
    public void Ids_aus_derselben_Millisekunde_ergeben_verschiedene_Pseudonyme()
    {
        var zeitpunkt = new DateTimeOffset(2026, 11, 23, 8, 0, 0, TimeSpan.Zero);
        var ids = Enumerable.Range(0, 1000).Select(_ => Ids.Neu(zeitpunkt)).ToList();

        // Gegenprobe: der alte Präfix war für alle gleich
        ids.Select(id => $"Person {id:N}"[..15]).Distinct().Count().ShouldBe(1);

        ids.Select(Pseudonym.Person).Distinct().Count().ShouldBe(1000);
    }

    [Fact]
    public void Pseudonym_ist_stabil_und_kurz()
    {
        var id = Ids.Neu();
        Pseudonym.Person(id).ShouldBe(Pseudonym.Person(id));
        Pseudonym.Kurz(id).Length.ShouldBe(Pseudonym.Laenge);
        Pseudonym.Kurz(id).ShouldMatch("^[0-9a-f]+$");
        Pseudonym.Person(id).ShouldStartWith("Person ");
        id.ToString("N").ShouldNotContain(Pseudonym.Kurz(id));
    }
}
