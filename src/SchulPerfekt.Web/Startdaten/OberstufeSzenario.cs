using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Oberstufe;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Oberstufe;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Oberstufe im Demo-Gymnasium (FA-308, FA-309, FA-602) über die echten Dienste: Die Q1 hat (rückblickend) gewählt, die Kurse sind gebildet und
/// übernommen; die EF wählt gerade für die Q1 2027/28 (die meisten fertig, einige mit offenen Belegregeln, einige noch gar nicht); die Q1 wählt
/// ihre Projektkurse für die Projektwoche. Die Wahlen folgen festen Mustern (keine Zufallszahlen).
/// </summary>
public static partial class Ergaenzungen
{
    private static readonly (string Lk1, string Lk2)[] LkPaare = [("M", "PH"), ("D", "E"), ("BI", "CH"), ("E", "GE"), ("M", "BI"), ("D", "KU"), ("E", "SW"), ("BI", "EK")];

    public static async Task OberstufeAsync(IServiceProvider dienste, Demoschuldaten gy)
    {
        async Task Als(string konto, Func<IServiceProvider, Task> arbeit)
        {
            await using var scope = dienste.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var k = await sp.GetRequiredService<Datenbank>().Q<Konto>().SingleAsync(x => x.Id == gy.Konten[konto]);
            var a = sp.GetRequiredService<Ausfuehrung>();
            (a.KontoId, a.PersonId, a.SchuleId, a.ZweiterFaktor) = (k.Id, k.PersonId, gy.SchuleId, true);
            await arbeit(sp);
        }

        var angebot = new[] { "D", "E", "F", "L", "KU", "MU", "GE", "EK", "SW", "PL", "PA", "M", "PH", "CH", "BI", "IF", "ER", "KR", "PP", "SP" }
            .Select(f => new Angebotsvorgabe(f, f is not ("MU" or "PL" or "IF" or "ER" or "KR" or "PP" or "SP"))).ToList();
        Guid q1Verfahren = Guid.Empty, efVerfahren = Guid.Empty;
        Guid schuljahrNeu = Guid.Empty;
        await using (var scope = dienste.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            scope.ServiceProvider.GetRequiredService<Ausfuehrung>().AlsAutomatik(gy.SchuleId, "Startdaten");
            schuljahrNeu = await db.Q<Schuljahr>().Where(s => s.SchuleId == gy.SchuleId && s.Name == "2027/28").Select(s => s.Id).SingleAsync();
        }

        await Als("gy-stufe-q1", async sp =>
            q1Verfahren = await sp.GetRequiredService<OberstufeDienst>().VerfahrenAnlegenAsync(gy.Klassen["Q1"], gy.SchuljahrId, "Q1", "Kurswahl Q1 2026/27",
                new DateOnly(2026, 6, 15), 4, 14, angebot));
        await Als("gy-stufe-ef", async sp =>
            efVerfahren = await sp.GetRequiredService<OberstufeDienst>().VerfahrenAnlegenAsync(gy.Klassen["EF"], schuljahrNeu, "Q1", "Kurswahl für die Q1 2027/28",
                new DateOnly(2027, 1, 22), 4, 14, angebot));

        // Wahlen eintragen (für die Q1 rückblickend durch die Stufenleitung, für die EF durch die Beratung im Auftrag – im Betrieb wählen die Schülerinnen und Schüler selbst)
        foreach (var (konto, verfahren, gruppe, fehlen, fehlerhaft) in new[] { ("gy-stufe-q1", q1Verfahren, "Q1", 0, 0), ("gy-stufe-ef", efVerfahren, "EF", 6, 3) })
        {
            await Als(konto, async sp =>
            {
                var d = sp.GetRequiredService<OberstufeDienst>();
                var mitglieder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(gy.Klassen[gruppe], sp.GetRequiredService<Ausfuehrung>().Heute);
                var faecher = (await d.AnsichtAsync(verfahren, mitglieder[0])).Faecher.ToDictionary(f => f.Kuerzel, f => f.FachId);
                for (var i = 0; i < mitglieder.Count - fehlen; i++)
                {
                    var wahl = Wahl(i, i >= mitglieder.Count - fehlen - fehlerhaft);
                    await d.WaehlenAsync(verfahren, wahl.Select(w => (faecher[w.Fach], w.Lk ? Kursart.LK : Kursart.GK, w.Schriftlich)).ToList(), mitglieder[i]);
                }
            });
        }

        await Als("gy-stufe-q1", async sp => await sp.GetRequiredService<OberstufeDienst>().UebernehmenAsync(q1Verfahren));

        // Projektwoche der Q1: Wünsche in Reihenfolge, Zuteilung später durch die Stufenleitung
        await Als("gy-stufe-q1", async sp =>
        {
            var w = sp.GetRequiredService<WahlDienst>();
            var id = await w.AnlegenAsync(gy.Klassen["Q1"], Wahlart.Projekt, "Projektwoche Februar 2027", 3, new DateOnly(2026, 12, 11),
            [
                new("Robotik mit Calliope", 6, 10), new("Theater: Kabale und Liebe", 6, 12), new("Stadtgeschichte Lindenbrück", 5, 10),
                new("Erste Hilfe und Sanitätsdienst", 6, 12), new("Chor und Band", 8, 15),
            ]);
            var bogen = await w.BogenAsync(id);
            var mitglieder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(gy.Klassen["Q1"], sp.GetRequiredService<Ausfuehrung>().Heute);
            for (var i = 0; i < mitglieder.Count - 5; i++)
            {
                var a = bogen.Angebote;
                // Robotik und Theater sind beliebt, Stadtgeschichte weniger
                var erster = i % 3 == 0 ? a[3] : i % 3 == 1 ? a[4] : a[i % 5];
                var zweiter = a[(i + 2) % 5].Id == erster.Id ? a[(i + 3) % 5] : a[(i + 2) % 5];
                var dritter = a.First(x => x.Id != erster.Id && x.Id != zweiter.Id);
                await w.WuenschenAsync(id, [erster.Id, zweiter.Id, dritter.Id], mitglieder[i]);
            }
        });
    }

    /// <summary>Gültige Wahl nach festem Muster (zwei LK, D, M, Fremdsprache, Naturwissenschaft, Gesellschaft, Religion, Kunst/Musik, Sport); fehlerhaft: ohne Mathematik.</summary>
    private static List<(string Fach, bool Lk, bool Schriftlich)> Wahl(int i, bool fehlerhaft)
    {
        var (lk1, lk2) = LkPaare[i % LkPaare.Length];
        var liste = new List<(string Fach, bool Lk, bool Schriftlich)> { (lk1, true, true), (lk2, true, true) };
        void Gk(string f, bool schriftlich = false)
        {
            if (liste.All(x => x.Fach != f))
            {
                liste.Add((f, false, schriftlich));
            }
        }

        Gk("D", true);
        if (!fehlerhaft)
        {
            Gk("M", true);
        }

        if (!liste.Any(x => x.Fach is "E" or "F" or "L"))
        {
            Gk(i % 4 == 0 ? "F" : "E", true);
        }

        if (!liste.Any(x => x.Fach is "PH" or "CH" or "BI"))
        {
            Gk(i % 3 == 0 ? "CH" : "BI");
        }

        Gk(i % 2 == 0 ? "GE" : "SW");
        Gk(i % 3 == 0 ? "KR" : i % 3 == 1 ? "ER" : "PP");
        Gk(i % 2 == 0 ? "KU" : "MU");
        Gk("SP");
        foreach (var extra in new[] { "PL", "EK", "IF", "PA" })
        {
            if (liste.Count >= 10)
            {
                break;
            }

            Gk(extra);
        }

        // mindestens vier schriftliche Fächer (z. B. bei LK Deutsch und Englisch): eine Naturwissenschaft bzw. Gesellschaft schriftlich dazu
        for (var k = 0; k < liste.Count && liste.Count(x => x.Schriftlich) < 4; k++)
        {
            if (!liste[k].Lk && !liste[k].Schriftlich && liste[k].Fach is "BI" or "CH" or "PH" or "GE" or "SW")
            {
                liste[k] = liste[k] with { Schriftlich = true };
            }
        }

        return liste;
    }
}
