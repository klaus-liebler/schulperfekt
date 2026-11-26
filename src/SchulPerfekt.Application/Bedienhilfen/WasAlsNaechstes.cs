using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Kern;

namespace SchulPerfekt.Application.Bedienhilfen;

/// <summary>Eintrag in „Was als Nächstes?“ (FK-11): Art, Text, warum er dort steht, Sprungziel, Dringlichkeit.</summary>
public sealed record AnstehenderSchritt(string Quelle, string Text, string Warum, string Sprungziel, DateTimeOffset ZuSpaetAb, int Ablaufreihenfolge = 50);

/// <summary>Quelle anstehender Schritte (Aufgaben, Stunden ohne Eintrag, offene Bestätigungen …). Liefert nur, was die Person selbst tun darf (R4).</summary>
public interface IAnstehendQuelle
{
    Task<IReadOnlyList<AnstehenderSchritt>> AnstehendAsync(CancellationToken abbruch);
}

/// <summary>Aufgaben als Quelle (FK-09): Dringlichkeit = Fälligkeit, eskaliert = höchste.</summary>
public sealed class AufgabenQuelle(AufgabenDienst aufgaben) : IAnstehendQuelle
{
    public async Task<IReadOnlyList<AnstehenderSchritt>> AnstehendAsync(CancellationToken abbruch) =>
        (await aufgaben.MeineAsync(abbruch)).Select(z => new AnstehenderSchritt("Aufgabe", z.Aufgabe.Titel,
            z.Eskaliert ? "eskaliert – Frist überschritten" : $"fällig {Domain.Gemeinsam.Schulzeit.Lokal(z.Aufgabe.Faelligkeit):dd.MM. HH:mm}",
            z.Aufgabe.Sprungziel, z.Eskaliert ? DateTimeOffset.MinValue : z.Aufgabe.Faelligkeit, 40)).ToList();
}

/// <summary>
/// „Was als Nächstes?“ (FA-3205, UC-3204): berechnet, nicht gespeichert (R2); Reihenfolge nach Dringlichkeit, dann Ablaufreihenfolge (R1).
/// </summary>
public sealed class WasAlsNaechstes(IEnumerable<IAnstehendQuelle> quellen)
{
    public async Task<IReadOnlyList<AnstehenderSchritt>> ListeAsync(CancellationToken abbruch = default)
    {
        var alle = new List<AnstehenderSchritt>();
        foreach (var q in quellen)
        {
            alle.AddRange(await q.AnstehendAsync(abbruch));
        }

        return alle.OrderBy(s => s.ZuSpaetAb).ThenBy(s => s.Ablaufreihenfolge).ToList();
    }
}
