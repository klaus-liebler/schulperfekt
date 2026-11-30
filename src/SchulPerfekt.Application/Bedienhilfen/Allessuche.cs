using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Fachregeln;

namespace SchulPerfekt.Application.Bedienhilfen;

/// <summary>Ein Treffer der Alles-Suche mit Sprungziel.</summary>
public sealed record Suchtreffer(string Gruppe, string Titel, string? Zusatz, string Ziel, int Bewertung);

/// <summary>Ergebnis der Alles-Suche: Treffer je Gruppe (begrenzt) und die Gesamtzahl je Gruppe.</summary>
public sealed record Suchergebnis(IReadOnlyList<Suchtreffer> Treffer, IReadOnlyDictionary<string, int> Anzahl);

/// <summary>
/// Alles-Suche in der Kopfzeile (FA-3231, nach VhsPerfekt QA-12/QA-55): ein Eingabefeld für Personen, Klassen, Räume, Schlüssel und Mängel,
/// fehlertolerant (FA-3227). <b>Streng nur mit Leserecht:</b> Jeder Treffer wird mit derselben Prüfung gefiltert, die beim Öffnen gilt
/// (Personen wie die Akte, Klassen wie die Mitgliederliste, Gebäude und Räume wie ihre Seiten); was nicht gelesen werden darf, taucht
/// nicht auf – auch nicht als Zahl. Funktionen (Seiten) ergänzt die Oberfläche aus ihrer bereits gefilterten Navigation.
/// </summary>
public sealed class Allessuche(Datenbank db, Ausfuehrung ausfuehrung, Rechtepruefer rechte, Personenverzeichnis verzeichnis)
{
    public const string Personen = "Personen", Klassen = "Klassen", Raeume = "Räume", Schluessel = "Schlüssel", Maengel = "Mängel";

    public async Task<Suchergebnis> SuchenAsync(string text, int jeGruppe = 6, CancellationToken abbruch = default)
    {
        if (Unscharf.Woerter(text).Count == 0 || ausfuehrung.SchuleId is not { } schule)
        {
            return new([], new Dictionary<string, int>());
        }

        var tag = ausfuehrung.Heute;
        var alle = new List<Suchtreffer>();

        // Personen: wie Personenakte.AkteAsync (Bereich mit Klasse und Person)
        var stammdaten = await rechte.LeserechtAsync(Datenkategorie.Stammdaten, abbruch);
        foreach (var p in await verzeichnis.SuchenAsync(schule, text, tag, 500, abbruch))
        {
            if (stammdaten(new Gegenstandsbereich(schule, p.KlasseId is { } k ? [k] : null, p.Id)))
            {
                alle.Add(new(Personen, p.Anzeigename, p.Klasse is null ? null : "Klasse " + p.Klasse, $"personen/{p.Id}",
                    Unscharf.Bewertung(text, $"{p.Vorname} {p.Nachname} {p.Anzeigename}")));
            }
        }

        // Klassen: wie Personenakte.MitgliederAsync
        var klassen = await (from g in db.Q<Lerngruppe>()
                             join a in db.Gueltig<Lerngruppenangaben>(tag) on g.Id equals a.LerngruppeId
                             where g.SchuleId == schule && g.Art == Lerngruppenart.Klasse
                             select new { g.Id, a.Name, a.Jahrgang }).ToListAsync(abbruch);
        foreach (var k in klassen)
        {
            var b = Math.Max(Unscharf.Bewertung(text, k.Name), Unscharf.Bewertung(text, "Klasse " + k.Name));
            if (b > 0 && stammdaten(new Gegenstandsbereich(schule, [k.Id])))
            {
                alle.Add(new(Klassen, "Klasse " + k.Name, k.Jahrgang is { } j ? $"Jahrgang {j}" : null, $"personen?klasse={k.Id}", b));
            }
        }

        // Räume: wie RaumDienst.BelegungAsync
        if ((await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Raeume, Gegenstandsbereich.Schule(schule), abbruch)).Erlaubt)
        {
            var raeume = await (from r in db.Q<Raum>().Where(r => r.SchuleId == schule)
                                join a in db.Gueltig<Raumangaben>(tag) on r.Id equals a.RaumId
                                select new { a.Name, a.Plaetze }).ToListAsync(abbruch);
            alle.AddRange(raeume.Select(r => new Suchtreffer(Raeume, r.Name, $"{r.Plaetze} Plätze", "raeume", Unscharf.Bewertung(text, r.Name))).Where(t => t.Bewertung > 0));
        }

        // Schlüssel und Mängel: wie GebaeudeDienst
        if ((await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Gebaeude, Gegenstandsbereich.Schule(schule), abbruch)).Erlaubt)
        {
            var schluessel = await db.Q<Domain.Organisation.Schluessel>().Where(s => s.SchuleId == schule).Select(s => new { s.Nummer, s.Schliessbereich }).ToListAsync(abbruch);
            alle.AddRange(schluessel.Select(s => new Suchtreffer(Schluessel, "Schlüssel " + s.Nummer, s.Schliessbereich, "schluessel",
                Unscharf.Bewertung(text, $"{s.Nummer} {s.Schliessbereich} Schlüssel"))).Where(t => t.Bewertung > 0));
            var maengel = await db.Q<Mangel>().Where(m => m.SchuleId == schule).OrderByDescending(m => m.Zeitpunkt).Take(300)
                .Select(m => new { m.Titel, m.Zeitpunkt }).ToListAsync(abbruch);
            alle.AddRange(maengel.Select(m => new Suchtreffer(Maengel, m.Titel, $"gemeldet {Domain.Gemeinsam.Schulzeit.Lokal(m.Zeitpunkt):dd.MM.yyyy}", "maengel",
                Unscharf.Bewertung(text, m.Titel))).Where(t => t.Bewertung > 0));
        }

        var anzahl = alle.GroupBy(t => t.Gruppe).ToDictionary(g => g.Key, g => g.Count());
        var treffer = alle.GroupBy(t => t.Gruppe)
            .OrderByDescending(g => g.Max(t => t.Bewertung))
            .SelectMany(g => g.OrderByDescending(t => t.Bewertung).ThenBy(t => t.Titel, StringComparer.CurrentCulture).Take(jeGruppe))
            .ToList();
        return new(treffer, anzahl);
    }
}
