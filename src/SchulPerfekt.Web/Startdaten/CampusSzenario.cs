using SchulPerfekt.Application.Campus;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Campus;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>Demodaten zu Modul 25 (Ausweise, Besucher, Schließfächer, Mensa), über die echten Dienste. Alles erfunden.</summary>
public static partial class Ergaenzungen
{
    private static async Task CampusAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await AlsAsync(dienste, demo, "sekretariat", async sp =>
        {
            var c = sp.GetRequiredService<CampusDienst>();
            var m = sp.GetRequiredService<MensaDienst>();
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;
            var plan = sp.GetRequiredService<StundenplanDienst>();

            // Ausweise für die 4d (Bibliothek, Mensa)
            var vierD = await plan.MitgliederAsync(demo.Klassen["4d"], heute);
            foreach (var kind in vierD)
            {
                await c.AusweisAusstellenAsync(kind);
            }

            // Besucher: ein Handwerker ist im Haus, eine Hospitation ist angekündigt
            await c.BesuchAsync("Herr Krämer (Heizungsbau Lindner)", "Wartung Heizung", null, heute, true, 3);
            await c.BesuchAsync("Frau Dr. Albers (Schulamt)", "Unterrichtsbesuch", null, heute.AddDays(2), false);

            // Schließfächer im Flur der 3. und 4. Klassen, sechs vergeben, Warteliste mit zwei Kindern
            for (var i = 1; i <= 12; i++)
            {
                await c.SchliessfachAsync(i.ToString(), "Flur 1. OG", $"Code {1000 + i * 37}");
            }

            var faecher = await c.SchliessfaecherAsync();
            for (var i = 0; i < Math.Min(6, vierD.Count); i++)
            {
                await c.VergebenAsync(faecher[i].Id, vierD[i]);
            }

            for (var i = 6; i < Math.Min(8, vierD.Count); i++)
            {
                await c.WunschAsync(vierD[i]);
            }

            // Mensa: Speiseplan für zwei Wochen (Schultage), Guthaben und Bestellungen der 4d
            string[] gerichte =
            [
                "Spaghetti mit Tomatensoße", "Hähnchenkeule mit Reis und Möhren", "Gemüselasagne mit Salat", "Fischstäbchen mit Kartoffelpüree", "Milchreis mit Apfelmus",
                "Linsensuppe mit Brötchen", "Kartoffel-Gemüse-Pfanne mit Kräuterquark", "Putengeschnetzeltes mit Nudeln", "Pfannkuchen mit Obst", "Chili sin Carne mit Reis",
            ];
            Allergene[] allergene =
            [
                Allergene.Gluten, Allergene.Keine, Allergene.Gluten | Allergene.Milch | Allergene.Eier, Allergene.Fisch | Allergene.Gluten | Allergene.Milch, Allergene.Milch,
                Allergene.Gluten | Allergene.Sellerie, Allergene.Milch, Allergene.Gluten | Allergene.Milch, Allergene.Gluten | Allergene.Eier | Allergene.Milch, Allergene.Keine,
            ];
            bool[] vegetarisch = [true, false, true, false, true, true, true, false, true, true];
            var essen = new List<(DateOnly Tag, Guid Id)>();
            var n = 0;
            for (var t = heute; t <= heute.AddDays(14); t = t.AddDays(1))
            {
                if (t.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                {
                    continue;
                }

                var i = n++ % gerichte.Length;
                essen.Add((t, await m.EssenAsync(t, gerichte[i], vegetarisch[i], allergene[i], 3.80m)));
            }

            foreach (var (kind, nr) in vierD.Select((k, i) => (k, i)))
            {
                await m.AufladenAsync(kind, nr % 4 == 0 ? 10m : 40m, "Überweisung");
                foreach (var (tag, id) in essen.Where(e => e.Tag > heute).Take(5))
                {
                    if ((nr + tag.DayNumber) % 3 != 0)
                    {
                        try
                        {
                            await m.BestellenAsync(id, kind);
                        }
                        catch (Domain.Gemeinsam.FachlicherFehler)
                        {
                            // Guthaben reicht nicht: bleibt als Beispiel unbestellt
                        }
                    }
                }
            }
        });
    }
}
