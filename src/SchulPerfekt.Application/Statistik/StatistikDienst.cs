using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Vertretung;

namespace SchulPerfekt.Application.Statistik;

/// <summary>Ausfall je Zeitraum: vertreten (auch Betreuung, Zusammenlegung, eigenverantwortliches Arbeiten ⚑ Zählweise prüfen), entfallen, verlegt, sonstige (Raumtausch).</summary>
public sealed record Ausfallzeile(string Zeitraum, int Geplant, int Vertreten, int Entfallen, int Verlegt, int Sonstige)
{
    public decimal AusfallQuote => Geplant == 0 ? 0 : Math.Round(100m * Entfallen / Geplant, 1);
}

public sealed record Statistikzeile(int Jahrgang, int Gesamt, int Weiblich, int Maennlich, int Divers, int OhneAngabe, int NichtDeutsch, int Ganztag);

public sealed record Plausibilitaet(string Text, int Anzahl, string Sprungziel);

public sealed record Amtlich(DateOnly Stichtag, IReadOnlyList<Statistikzeile> Zeilen, IReadOnlyList<Plausibilitaet> Befunde);

/// <summary>
/// Statistik (Modul 17, Fahrplan I9): Unterrichtsausfall aus dem Tagesplan mit Vertretungsmaßnahmen (FA-1702) und Kontrollzahlen zur amtlichen
/// Statistik zum Stichtag mit Plausibilitätsprüfung (FA-1701, FA-1707). Alles wird zur Laufzeit aus versionierten Daten berechnet; die amtliche
/// Meldung selbst geht in NRW über SchILD-NRW ⚑ prüfen – SchulPerfekt liefert Zahlen und Befunde, der CSV-Export wird protokolliert (FA-1705).
/// </summary>
public sealed class StatistikDienst(Datenbank db, Ausfuehrung ausfuehrung, Rechtepruefer rechte, StundenplanDienst plan, IProtokoll protokoll)
{
    private Gegenstandsbereich Schulbereich => Gegenstandsbereich.Schule(ausfuehrung.Schule);

    /// <summary>Ausfall je Monat im Zeitraum (nur Unterrichtstage, Stunden laut freigegebenem Plan).</summary>
    public async Task<IReadOnlyList<Ausfallzeile>> AusfallAsync(DateOnly von, DateOnly bis, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Statistik, Schulbereich, abbruch);
        if (bis < von || bis.DayNumber - von.DayNumber > 370)
        {
            throw new FachlicherFehler("ZEITRAUM_UNGUELTIG", "Zeitraum bis höchstens ein Jahr, „bis“ nicht vor „von“.");
        }

        var monate = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
        for (var tag = von; tag <= bis; tag = tag.AddDays(1))
        {
            if (!(await plan.KalendertagAsync(ausfuehrung.Schule, tag, null, abbruch)).Unterricht)
            {
                continue;
            }

            var schluessel = tag.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var z = monate.TryGetValue(schluessel, out var w) ? w : monate[schluessel] = new int[5];
            foreach (var s in await plan.TagesplanAsync(ausfuehrung.Schule, tag, abbruch))
            {
                z[0]++;
                switch (s.Massnahme)
                {
                    case Massnahmenart.Vertretung or Massnahmenart.Zusammenlegung or Massnahmenart.Betreuung or Massnahmenart.Eva:
                        z[1]++;
                        break;
                    case Massnahmenart.Entfall:
                        z[2]++;
                        break;
                    case Massnahmenart.Verlegung:
                        z[3]++;
                        break;
                    case not null:
                        z[4]++;
                        break;
                }
            }
        }

        var zeilen = monate.Select(m => new Ausfallzeile(DateTime.ParseExact(m.Key, "yyyy-MM", CultureInfo.InvariantCulture).ToString("MMMM yyyy", CultureInfo.GetCultureInfo("de-DE")),
            m.Value[0], m.Value[1], m.Value[2], m.Value[3], m.Value[4])).ToList();
        zeilen.Add(new Ausfallzeile("gesamt", zeilen.Sum(z => z.Geplant), zeilen.Sum(z => z.Vertreten), zeilen.Sum(z => z.Entfallen), zeilen.Sum(z => z.Verlegt), zeilen.Sum(z => z.Sonstige)));
        return zeilen;
    }

    /// <summary>Kontrollzahlen zum Stichtag je Jahrgang und Plausibilitätsprüfung mit Sprung zur Korrektur (FA-1701, FA-1706).</summary>
    public async Task<Amtlich> AmtlichAsync(DateOnly stichtag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Lesen, Datenkategorie.Statistik, Schulbereich, abbruch);
        var kinder = await db.Gueltig<Zugehoerigkeit>(stichtag).Where(z => z.SchuleId == ausfuehrung.Schule && z.Art == Zugehoerigkeitsart.Schueler).Select(z => z.PersonId).ToListAsync(abbruch);
        var kern = await db.Gueltig<Personenkern>(stichtag).Where(k => kinder.Contains(k.PersonId)).ToDictionaryAsync(k => k.PersonId, abbruch);
        var klassen = await (from m in db.Gueltig<Lerngruppenmitgliedschaft>(stichtag).Where(m => kinder.Contains(m.PersonId))
                             join l in db.Q<Lerngruppe>().Where(l => l.Art == Lerngruppenart.Klasse) on m.LerngruppeId equals l.Id
                             join a in db.Gueltig<Lerngruppenangaben>(stichtag) on l.Id equals a.LerngruppeId
                             select new { m.PersonId, a.Jahrgang }).ToListAsync(abbruch);
        var jahrgang = klassen.GroupBy(k => k.PersonId).ToDictionary(g => g.Key, g => g.First().Jahrgang ?? 0);
        async Task<Dictionary<Guid, string>> MerkmalAsync(string schluessel)
        {
            var art = await db.Q<Merkmalart>().Where(m => m.Schluessel == schluessel).Select(m => m.Id).FirstOrDefaultAsync(abbruch);
            return await db.Gueltig<Merkmal>(stichtag).Where(m => m.MerkmalartId == art && kinder.Contains(m.PersonId)).ToDictionaryAsync(m => m.PersonId, m => m.Wert, abbruch);
        }

        var staat = await MerkmalAsync("staatsangehoerigkeit");
        var ganztag = await MerkmalAsync("ganztag");
        var masern = await MerkmalAsync("masernschutz");
        var zeilen = kinder.GroupBy(k => jahrgang.GetValueOrDefault(k)).OrderBy(g => g.Key).Select(g => new Statistikzeile(g.Key, g.Count(),
            g.Count(k => kern.GetValueOrDefault(k)?.Geschlecht == Geschlecht.Weiblich), g.Count(k => kern.GetValueOrDefault(k)?.Geschlecht == Geschlecht.Maennlich),
            g.Count(k => kern.GetValueOrDefault(k)?.Geschlecht == Geschlecht.Divers), g.Count(k => kern.GetValueOrDefault(k)?.Geschlecht is null or Geschlecht.OhneAngabe),
            g.Count(k => staat.TryGetValue(k, out var s) && s != "deutsch"), g.Count(k => ganztag.GetValueOrDefault(k) == "ja"))).ToList();
        var befunde = new List<Plausibilitaet>
        {
            new("ohne Klasse am Stichtag", kinder.Count(k => !jahrgang.ContainsKey(k)), "personen"),
            new("Geschlecht ohne Angabe", kinder.Count(k => kern.GetValueOrDefault(k)?.Geschlecht is null or Geschlecht.OhneAngabe), "personen"),
            new("Staatsangehörigkeit fehlt", kinder.Count(k => !staat.ContainsKey(k)), "personen"),
            new("Masernschutz nicht nachgewiesen", kinder.Count(k => masern.GetValueOrDefault(k) != "ja"), "personen"),
            new("Alter passt nicht zum Jahrgang (mehr als 2 Jahre Abweichung)", kinder.Count(k => jahrgang.TryGetValue(k, out var j) && j > 0
                && kern.GetValueOrDefault(k)?.Geburtsdatum is { } geb && Math.Abs(stichtag.Year - geb.Year - (j + 5)) > 2), "personen"),
        };
        return new Amtlich(stichtag, zeilen, befunde.Where(b => b.Anzahl > 0).ToList());
    }

    /// <summary>CSV der Kontrollzahlen (keine Personendaten, nur Zahlen); der Export wird trotzdem protokolliert.</summary>
    public async Task<string> ExportAsync(DateOnly stichtag, CancellationToken abbruch = default)
    {
        await rechte.SicherstellenAsync(Taetigkeit.Exportieren, Datenkategorie.Statistik, Schulbereich, abbruch);
        var a = await AmtlichAsync(stichtag, abbruch);
        var sb = new StringBuilder("Stichtag;Jahrgang;Gesamt;weiblich;männlich;divers;ohne Angabe;nicht deutsch;Ganztag\n");
        foreach (var z in a.Zeilen)
        {
            sb.AppendLine(string.Join(';', stichtag.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture), z.Jahrgang, z.Gesamt, z.Weiblich, z.Maennlich, z.Divers, z.OhneAngabe,
                z.NichtDeutsch, z.Ganztag));
        }

        await protokoll.SchreibenAsync(Protokollart.Lesezugriff, ausfuehrung.Schule, ausfuehrung.KontoId, "Statistik", null, $"Export Kontrollzahlen Stichtag {stichtag:dd.MM.yyyy}", abbruch);
        return sb.ToString();
    }
}
