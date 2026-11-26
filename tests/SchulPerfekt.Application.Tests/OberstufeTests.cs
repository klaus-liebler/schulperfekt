using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Oberstufe;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Oberstufe;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Oberstufe (FA-308, FA-309, FA-602): Stufenleitung, Kurswahl mit Belegprüfung, Kursbildung und Übernahme, Klausurplan, Projektwahl.</summary>
[Collection("Oberstufe")]
public sealed class OberstufeTests(OberstufeUmgebung umgebung)
{
    private static readonly Angebotsvorgabe[] Angebot = new[] { "D", "E", "F", "KU", "MU", "GE", "SW", "M", "PH", "CH", "BI", "ER", "KR", "PP", "SP" }
        .Select(f => new Angebotsvorgabe(f, f is not ("MU" or "ER" or "KR" or "PP" or "SP"))).ToArray();

    private static readonly (string Lk1, string Lk2)[] Paare = [("M", "PH"), ("D", "E"), ("BI", "CH"), ("E", "GE")];

    private static List<(Guid, Kursart, bool)> Wahl(int i, IReadOnlyDictionary<string, Guid> f, bool ohneMathe = false)
    {
        var (a, b) = Paare[i % Paare.Length];
        var l = new List<(string F, bool Lk, bool S)> { (a, true, true), (b, true, true) };
        foreach (var (g, s) in new[] { ("D", true), ("M", true), ("E", true), ("BI", true), ("SW", false), ("ER", false), ("KU", false), ("SP", false), ("CH", false), ("GE", false) })
        {
            if (l.Count < 10 && l.All(x => x.F != g) && !(ohneMathe && g == "M"))
            {
                l.Add((g, false, s));
            }
        }

        return l.Select(x => (f[x.F], x.Lk ? Kursart.LK : Kursart.GK, x.S)).ToList();
    }

    [Fact]
    public async Task Stufenleitung_Kurswahl_Kursbildung_Klausurplan()
    {
        var gy = await umgebung.GymnasiumAsync();
        Guid verfahren;
        IReadOnlyList<Guid> q1;
        await using (var s = await umgebung.AlsGymnasiumAsync("gy-stufe-q1"))
        {
            var rollen = await s.ServiceProvider.GetRequiredService<Rechtepruefer>().EigeneRollenAsync();
            rollen.ShouldContain(r => r.Rolle == Rolle.Klassenleitung && r.Herkunft.StartsWith("Stufenleitung Q1"));
            var d = s.ServiceProvider.GetRequiredService<OberstufeDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.VerfahrenAnlegenAsync(gy.Klassen["Q1"], gy.SchuljahrId, "Q7", "x", new DateOnly(2026, 12, 1), 4, 10, Angebot)))
                .Grundcode.ShouldBe("STUFE_UNBEKANNT");
            verfahren = await d.VerfahrenAnlegenAsync(gy.Klassen["Q1"], gy.SchuljahrId, "Q1", "Kurswahl Q1", new DateOnly(2026, 12, 1), 4, 12, Angebot);
            q1 = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(gy.Klassen["Q1"], Schulzeit.Heute(umgebung.Zeit));
        }

        // die Beratungslehrkraft sieht das Verfahren, darf aber keine Kurse bilden lassen ohne Stufenleitung? – sie darf beraten und Wahlen pflegen
        await using (var s = await umgebung.AlsGymnasiumAsync("gy-beratung"))
        {
            (await s.ServiceProvider.GetRequiredService<Rechtepruefer>().EigeneRollenAsync()).ShouldContain(r => r.Rolle == Rolle.Beratung);
            (await s.ServiceProvider.GetRequiredService<OberstufeDienst>().VerfahrenAsync()).ShouldContain(v => v.Id == verfahren && v.Leitung);
        }

        // Schülerin wählt selbst: zuerst ohne Mathematik → offene Regel, dann vollständig
        await using (var s = await umgebung.AlsGymnasiumAsync("gy-schueler-q1"))
        {
            var d = s.ServiceProvider.GetRequiredService<OberstufeDienst>();
            var ansicht = await d.AnsichtAsync(verfahren);
            var f = ansicht.Faecher.ToDictionary(x => x.Kuerzel, x => x.FachId);
            (await d.WaehlenAsync(verfahren, Wahl(1, f, ohneMathe: true))).ShouldContain(b => !b.Erfuellt && b.Text.Contains("Mathematik"));
            var befunde = await d.WaehlenAsync(verfahren, Wahl(1, f));
            befunde.ShouldAllBe(b => b.Erfuellt);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.WaehlenAsync(verfahren, [(f["SP"], Kursart.LK, true)]))).Grundcode.ShouldBe("NICHT_ANGEBOTEN");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.StandAsync(verfahren))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        // Stufenleitung trägt die übrigen Wahlen ein (im Betrieb wählen alle selbst), sieht den Stand, bildet die Kurse
        await using (var s = await umgebung.AlsGymnasiumAsync("gy-stufe-q1"))
        {
            var d = s.ServiceProvider.GetRequiredService<OberstufeDienst>();
            var f = (await d.AnsichtAsync(verfahren, q1[1])).Faecher.ToDictionary(x => x.Kuerzel, x => x.FachId);
            for (var i = 0; i < q1.Count; i++)
            {
                if (q1[i] != gy.Personen["gy-schueler-q1"])
                {
                    await d.WaehlenAsync(verfahren, Wahl(i, f), q1[i]);
                }
            }

            var stand = await d.StandAsync(verfahren);
            stand.Count.ShouldBe(q1.Count);
            stand.ShouldAllBe(x => x.OffeneRegeln == 0 && x.Lk == 2);
            var vorschau = await d.KursbildungAsync(verfahren);
            vorschau.Kollisionen.ShouldBeEmpty();
            vorschau.Kurse.ShouldContain(k => k.Name == "Q1 M-LK1");
            var kurse = await d.UebernehmenAsync(verfahren);
            kurse.ShouldBe(vorschau.Kurse.Count);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.UebernehmenAsync(verfahren))).Grundcode.ShouldBe("SCHON_GEBILDET");

            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var heute = Schulzeit.Heute(umgebung.Zeit);
            var mlk = await db.Gueltig<Lerngruppenangaben>(heute).Where(a => a.Name == "Q1 M-LK1").Select(a => a.LerngruppeId).SingleAsync();
            (await db.Q<Lerngruppe>().SingleAsync(l => l.Id == mlk)).Art.ShouldBe(Lerngruppenart.Kurs);
            (await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(mlk, heute)).Count.ShouldBeGreaterThan(0);
            var unterricht = await (from ul in db.Gueltig<UnterrichtLerngruppe>(heute).Where(x => x.LerngruppeId == mlk)
                                    join u in db.Q<Unterricht>() on ul.UnterrichtId equals u.Id
                                    select u).SingleAsync();
            unterricht.Kopplung!.ShouldStartWith("Q1 LK-Schiene");
            (await db.Gueltig<Unterrichtsumfang>(heute).SingleAsync(x => x.UnterrichtId == unterricht.Id)).Wochenstunden.ShouldBe(5);

            // Klausurplan: zwei Wochen im Januar, je Schüler höchstens eine am Tag und drei je Woche
            var (termine, befunde) = await d.KlausurplanAsync(verfahren, new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 29));
            befunde.ShouldBeEmpty();
            termine.Count.ShouldBeGreaterThan(5);
            var uebernommen = await d.KlausurplanUebernehmenAsync(verfahren, new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 29), "1. Klausur Q1.2");
            uebernommen.ShouldBe(termine.Count);
            var klausuren = await db.Q<Leistungsnachweis>().Where(l => l.SchuleId == gy.SchuleId && l.Art == Leistungsnachweisart.Klausur).ToListAsync();
            klausuren.Count.ShouldBe(termine.Count);
            klausuren.ShouldAllBe(k => k.Datum.DayOfWeek != DayOfWeek.Saturday && k.Datum.DayOfWeek != DayOfWeek.Sunday);
        }
    }

    [Fact]
    public async Task Projektwahl_teilt_fair_zu_und_legt_Lerngruppen_an()
    {
        var gy = await umgebung.GymnasiumAsync();
        Guid id;
        IReadOnlyList<Guid> ef;
        IReadOnlyList<(Guid Id, string Name)> angebote;
        await using (var s = await umgebung.AlsGymnasiumAsync("gy-stufe-ef"))
        {
            var w = s.ServiceProvider.GetRequiredService<WahlDienst>();
            id = await w.AnlegenAsync(gy.Klassen["EF"], Wahlart.AG, "AGs zweites Halbjahr", 3, new DateOnly(2026, 12, 4),
                [new("Schach", 5, 20), new("Schülerzeitung", 5, 12), new("Imkerei", 8, 10), new("Ruderriege", 50, 60)]);
            angebote = (await w.BogenAsync(id)).Angebote;
            ef = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(gy.Klassen["EF"], Schulzeit.Heute(umgebung.Zeit));
            for (var i = 0; i < ef.Count; i++)
            {
                if (ef[i] != gy.Personen["gy-schueler-ef"])
                {
                    await w.WuenschenAsync(id, [angebote[i % 3].Id, angebote[(i + 1) % 3].Id, angebote[3].Id], ef[i]);
                }
            }
        }

        await using (var s = await umgebung.AlsGymnasiumAsync("gy-schueler-ef"))
        {
            var w = s.ServiceProvider.GetRequiredService<WahlDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => w.WuenschenAsync(id, [angebote[0].Id, angebote[0].Id]))).Grundcode.ShouldBe("ANGABE_UNGUELTIG");
            await w.WuenschenAsync(id, [angebote[2].Id, angebote[0].Id]);
            (await w.BogenAsync(id)).MeineWuensche.ShouldBe([angebote[2].Id, angebote[0].Id]);
        }

        await using (var s = await umgebung.AlsGymnasiumAsync("gy-stufe-ef"))
        {
            var w = s.ServiceProvider.GetRequiredService<WahlDienst>();
            var v = await w.ZuteilenAsync(id);
            v.Abgegeben.ShouldBe(ef.Count);
            v.Angebote.Single(a => a.Angebot == "Ruderriege").Faellt.ShouldBeTrue("zu wenige für die Mindestzahl");
            v.Angebote.Where(a => !a.Faellt).ShouldAllBe(a => a.Teilnehmende <= a.Hoechstens && a.Teilnehmende >= a.Mindestens);
            (await w.UebernehmenAsync(id)).ShouldBe(3);
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Zuteilungsangebot>().Where(a => a.ZuteilungsverfahrenId == id && a.LerngruppeId != null).CountAsync()).ShouldBe(3);
        }
    }
}
