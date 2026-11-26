using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;

namespace SchulPerfekt.Application.Personen;

public enum Importstatus
{
    Neu,
    [System.ComponentModel.Description("mögliche Dublette")]
    MoeglicheDublette,
    [System.ComponentModel.Description("schon an der Schule")]
    SchonAnDerSchule,
    Fehler,
}

/// <summary>Eine Zeile der Vorschau: gelesene Werte, Dublettentreffer, Status und – bei Fehlern – die Erklärung.</summary>
public sealed record Schildzeile(int Nr, string Vorname, string Nachname, DateOnly? Geburtsdatum, Geschlecht? Geschlecht, string? Klasse, string? Strasse,
    string? Postleitzahl, string? Ort, Importstatus Status, string? Hinweis, IReadOnlyList<Dublettentreffer> Dubletten);

/// <summary>
/// Import aus einem SchILD-NRW-Textexport (UC-207, FA-208; Fahrplan I5) ⚑ Feldnamen und Kodierung gegen einen echten Export prüfen.
/// Spalten werden über die Kopfzeile erkannt (mit gängigen Synonymen), Trennzeichen Semikolon oder Komma. Erst Vorschau mit Dublettenprüfung,
/// dann Übernahme der gewählten Zeilen: Person, Zugehörigkeit, Klasse und Haushalt mit Anschrift. Fehlerhafte Zeilen halten den Rest nicht auf (NFA-21).
/// </summary>
public sealed class SchildImport(Datenbank db, Ausfuehrung ausfuehrung, Vorgaenge vorgaenge, Rechtepruefer rechte, PersonenDienst personen)
{
    private static readonly Dictionary<string, string> Spalten = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Nachname"] = "Nachname", ["Name"] = "Nachname", ["Familienname"] = "Nachname",
        ["Vorname"] = "Vorname", ["Rufname"] = "Vorname", ["Vornamen"] = "Vorname",
        ["Geburtsdatum"] = "Geburtsdatum", ["Geb.-Datum"] = "Geburtsdatum", ["Gebdat"] = "Geburtsdatum",
        ["Geschlecht"] = "Geschlecht",
        ["Klasse"] = "Klasse",
        ["Straße"] = "Strasse", ["Strasse"] = "Strasse", ["Straße und Hausnummer"] = "Strasse",
        ["PLZ"] = "Postleitzahl", ["Postleitzahl"] = "Postleitzahl",
        ["Ort"] = "Ort", ["Wohnort"] = "Ort",
    };

    public async Task<IReadOnlyList<Schildzeile>> VorschauAsync(string inhalt, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Erfassen, Datenkategorie.Stammdaten, Gegenstandsbereich.Schule(ausfuehrung.Schule), abbruch);
        var zeilen = inhalt.Split('\n').Select(z => z.TrimEnd('\r')).Where(z => z.Trim().Length > 0).ToList();
        if (zeilen.Count < 2)
        {
            throw new FachlicherFehler("LEER", "Die Datei enthält keine Datenzeilen (erste Zeile: Spaltennamen).");
        }

        var kopf = Untis.Felder(zeilen[0]).Select(f => Spalten.GetValueOrDefault(f.Trim('﻿')) ?? "").ToList();
        foreach (var pflicht in new[] { "Nachname", "Vorname", "Geburtsdatum" })
        {
            if (!kopf.Contains(pflicht))
            {
                throw new FachlicherFehler("SPALTE_FEHLT", $"Spalte „{pflicht}“ fehlt in der Kopfzeile. Erkannt werden u. a.: {string.Join(", ", Spalten.Keys.Take(12))} …");
            }
        }

        var ergebnis = new List<Schildzeile>();
        for (var i = 1; i < zeilen.Count; i++)
        {
            var f = Untis.Felder(zeilen[i]);
            string? Wert(string name) => kopf.IndexOf(name) is var k and >= 0 && k < f.Count && f[k].Length > 0 ? f[k] : null;
            var vor = Wert("Vorname") ?? "";
            var nach = Wert("Nachname") ?? "";
            var geb = DateOnly.TryParseExact(Wert("Geburtsdatum") ?? "", ["dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var g)
                ? g : (DateOnly?)null;
            var geschlecht = (Wert("Geschlecht") ?? "").ToLowerInvariant() switch
            {
                "m" or "männlich" or "3" => Geschlecht.Maennlich, // 3/4: SchILD-Schlüssel ⚑ prüfen
                "w" or "weiblich" or "4" => Geschlecht.Weiblich,
                "d" or "divers" => Geschlecht.Divers,
                "" => (Geschlecht?)null,
                _ => Geschlecht.OhneAngabe,
            };
            string? fehler = vor.Length == 0 || nach.Length == 0 ? "Vor- oder Nachname fehlt" : geb is null ? $"Geburtsdatum „{Wert("Geburtsdatum")}“ nicht lesbar" : null;
            IReadOnlyList<Dublettentreffer> treffer = fehler is null ? await personen.DublettenAsync(vor, nach, geb!.Value, abbruch) : [];
            var status = fehler is not null ? Importstatus.Fehler
                : treffer.Any(t => t.AnDieserSchule) ? Importstatus.SchonAnDerSchule
                : treffer.Count > 0 ? Importstatus.MoeglicheDublette : Importstatus.Neu;
            ergebnis.Add(new Schildzeile(i, vor, nach, geb, geschlecht, Wert("Klasse"), Wert("Strasse"), Wert("Postleitzahl"), Wert("Ort"), status,
                fehler ?? (treffer.Count > 0 ? treffer[0].Grund : null), treffer));
        }

        return ergebnis;
    }

    /// <summary>Übernimmt die gewählten Zeilen (nur „neu“; Dubletten werden in der Personenakte geklärt). Liefert die Zahl der Übernahmen und Hinweise.</summary>
    public async Task<(int Uebernommen, IReadOnlyList<string> Hinweise)> UebernehmenAsync(string inhalt, IReadOnlyCollection<int> zeilen, DateOnly ab,
        CancellationToken abbruch = default)
    {
        var vorschau = await VorschauAsync(inhalt, abbruch);
        var hinweise = new List<string>();
        var sj = await db.Q<Schuljahr>().Where(s => s.SchuleId == ausfuehrung.Schule && s.Beginn <= ab && s.Ende >= ab).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(abbruch);
        var klassen = sj is null ? new Dictionary<string, Guid>() : await (from l in db.Q<Lerngruppe>().Where(l => l.SchuljahrId == sj && l.Art == Lerngruppenart.Klasse)
                                                                          join a in db.Gueltig<Lerngruppenangaben>(ab) on l.Id equals a.LerngruppeId
                                                                          select new { a.Name, l.Id }).ToDictionaryAsync(x => x.Name, x => x.Id, StringComparer.OrdinalIgnoreCase, abbruch);
        var anzahl = 0;
        foreach (var z in vorschau.Where(z => zeilen.Contains(z.Nr)))
        {
            if (z.Status != Importstatus.Neu)
            {
                hinweise.Add($"Zeile {z.Nr} ({z.Nachname}, {z.Vorname}): nicht übernommen – {z.Status.Anzeigetext()}{(z.Hinweis is { } h ? $": {h}" : "")}");
                continue;
            }

            var e = await personen.AufnehmenAsync(new Neuaufnahme(z.Vorname, z.Nachname, z.Geburtsdatum!.Value, z.Geschlecht ?? Geschlecht.OhneAngabe, ab), abbruch);
            var v = vorgaenge.Neu("SchILD-Import: Klasse und Anschrift", Umkehrbarkeit.Umkehrbar);
            vorgaenge.Bezug(v, "Person", e.Wert);
            if (z.Klasse is { } k)
            {
                if (klassen.TryGetValue(k, out var lg))
                {
                    db.Add(Zeitachse.Erfassen(new Lerngruppenmitgliedschaft { LerngruppeId = lg, PersonId = e.Wert, Anlass = Mitgliedschaftsanlass.Aufnahme }, ab, null, v));
                }
                else
                {
                    hinweise.Add($"Zeile {z.Nr}: Klasse „{k}“ gibt es nicht – {z.Vorname} {z.Nachname} ist ohne Klasse aufgenommen.");
                }
            }

            if (z.Strasse is { } strasse && z.Ort is { } ort)
            {
                var h = new Haushalt { Bezeichnung = $"{z.Nachname}, {strasse}" };
                db.Add(h);
                db.Add(Zeitachse.Erfassen(new Anschrift { HaushaltId = h.Id, Strasse = strasse, Postleitzahl = z.Postleitzahl ?? "", Ort = ort }, ab, null, v));
                db.Add(Zeitachse.Erfassen(new Haushaltsmitgliedschaft { HaushaltId = h.Id, PersonId = e.Wert, Rolle = Haushaltsrolle.Kind }, ab, null, v));
            }

            await db.SaveChangesAsync(abbruch);
            anzahl++;
        }

        return (anzahl, hinweise);
    }
}
