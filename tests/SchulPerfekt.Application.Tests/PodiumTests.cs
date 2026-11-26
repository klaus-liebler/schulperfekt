using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Leistung;
using SchulPerfekt.Application.Podium;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Podium;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Podium in SchulPerfekt (FA-1407, FA-1421 ff.): Import aus Podium, Runde mit Konto, Speichern, Auswertung, Übernahme ins Notenbuch, Spitznamen anonym.</summary>
[Collection("Organisation")]
public sealed class PodiumTests(OrganisationUmgebung umgebung)
{
    private const string PodiumExport = """
        {
          "id": 0,
          "title": "Einmaleins mit 7",
          "description": "aus Podium exportiert",
          "questions": [
            { "text": "7 · 8 = ?", "timeLimitSeconds": 22, "pointsMultiplier": 1, "options": [ { "text": "54", "isCorrect": false }, { "text": "56", "isCorrect": true } ] },
            { "text": "Welche sind Vielfache von 7?", "timeLimitSeconds": 30, "pointsMultiplier": 2,
              "options": [ { "text": "14", "isCorrect": true }, { "text": "21", "isCorrect": true }, { "text": "24", "isCorrect": false } ] }
          ]
        }
        """;

    [Fact]
    public void Podium_Export_wird_gelesen_und_bereinigt()
    {
        var e = QuizDienst.Bereinigen(QuizDienst.AusPodium(PodiumExport));
        e.Titel.ShouldBe("Einmaleins mit 7");
        e.Fragen.Count.ShouldBe(2);
        e.Fragen[0].Sekunden.ShouldBe(20, "auf erlaubte Zeitstufen gerundet");
        e.Fragen[1].Punktefaktor.ShouldBe(2);
        Should.Throw<FachlicherFehler>(() => QuizDienst.AusPodium("kein json")).Grundcode.ShouldBe("IMPORT_UNLESBAR");
        Should.Throw<FachlicherFehler>(() => QuizDienst.Bereinigen(e with { Fragen = [new Fragenentwurf("Nur eine Antwort", 20, 1, [new("a", true)])] }))
            .Grundcode.ShouldBe("ANGABE_FEHLT");
        Should.Throw<FachlicherFehler>(() => QuizDienst.Bereinigen(e with { Fragen = [new Fragenentwurf("Keine richtig", 20, 1, [new("a", false), new("b", false)])] }))
            .Grundcode.ShouldBe("ANGABE_FEHLT");
    }

    [Fact]
    public async Task Runde_mit_Konto_wird_gespeichert_ausgewertet_und_ins_Notenbuch_uebernommen()
    {
        var klasse2b = umgebung.Demo.Klassen["2b"];
        Guid quizId;
        Rundenstart start;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<QuizDienst>();
            quizId = await d.ImportierenAsync(PodiumExport);
            (await d.ExportierenAsync(quizId)).Json.ShouldContain("\"isCorrect\": true");
            (await d.LerngruppenAsync()).ShouldContain(g => g.Id == klasse2b);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.StartenAsync(quizId, null, Quizteilnahmeart.MitKonto))).Grundcode.ShouldBe("ANGABE_FEHLT");
            start = await d.StartenAsync(quizId, klasse2b, Quizteilnahmeart.MitKonto);
            start.Fragen.Count.ShouldBe(2);
            start.Erwartet.Count.ShouldBeGreaterThan(10);
            start.Erwartet.ShouldAllBe(e => e.Anzeige.EndsWith("."), "Vorname und Initial");
            var entwurf = await d.EntwurfAsync(quizId);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.SpeichernAsync(entwurf with { Titel = "geändert" }))).Grundcode.ShouldBe("QUIZ_GESPIELT");
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var d = s.ServiceProvider.GetRequiredService<QuizDienst>();
            (await d.QuizzeAsync()).ShouldNotContain(q => q.Id == quizId, "nicht geteilt");
            var eigene = (await d.LerngruppenAsync()).Select(g => g.Id).ToHashSet();
            var fremd = umgebung.Demo.Klassen.Values.First(k => !eigene.Contains(k));
            (await Should.ThrowAsync<FachlicherFehler>(() => d.StartenAsync(null, fremd, Quizteilnahmeart.MitKonto))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        // Spielablauf speichert im Namen der Runde: zwei Kinder, eines alles richtig und schnell, eines eine Frage falsch
        var anna = start.Erwartet[0].PersonId;
        var ben = start.Erwartet[1].PersonId;
        var f1 = start.Fragen[0];
        var f2 = start.Fragen[1];
        Guid Richtig(Spielfrage f) => f.Optionen.First(o => o.Richtig).Id;
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>().AlsAutomatik(umgebung.Demo.SchuleId, "Podium: Ergebnis speichern");
            var d = s.ServiceProvider.GetRequiredService<QuizDienst>();
            Rundenantwort[] antworten =
            [
                new(anna, f1.Id, [Richtig(f1)], 2000), new(anna, f2.Id, f2.Optionen.Where(o => o.Richtig).Select(o => o.Id).ToList(), 5000),
                new(ben, f1.Id, [Richtig(f1)], 9000), new(ben, f2.Id, [Richtig(f2)], 12000),
            ];
            await d.AbschliessenAsync(start.RundeId, antworten, [new Blitzergebnis("Wie hat's gefallen?", Blitzfrageart.Auswahl, false, null, null, "", umgebung.Zeit.GetUtcNow(),
                ["gut", "geht so"], [([0], null, null), ([0], null, null), ([1], null, null)])]);
            await d.AbschliessenAsync(start.RundeId, antworten, []); // zweiter Aufruf ändert nichts
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Quizantwort>().CountAsync(a => a.QuizrundeId == start.RundeId)).ShouldBe(4);
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<QuizDienst>();
            var a = await d.AuswertungAsync(start.RundeId);
            a.Fragen[0].Richtig.ShouldBe(2);
            a.Fragen[1].Richtig.ShouldBe(1, "nur die exakt richtige Auswahl zählt");
            var k = a.Kinder.Single(x => x.PersonId == anna);
            k.Teilgenommen.ShouldBeTrue();
            k.Richtig.ShouldBe(2);
            k.Note.ShouldBe(1);
            k.Punkte.ShouldBeGreaterThan(a.Kinder.Single(x => x.PersonId == ben).Punkte);
            a.Kinder.Count(x => !x.Teilgenommen).ShouldBe(start.Erwartet.Count - 2);
            a.Blitzfragen.Single().Antworten.Count.ShouldBe(3);

            var fach = (await s.ServiceProvider.GetRequiredService<LeistungDienst>().FaecherAsync(klasse2b, Schulzeit.Heute(umgebung.Zeit))).First(f => f.Kuerzel == "M").Id;
            var fehlt = a.Kinder.First(x => !x.Teilgenommen).PersonId;
            (await Should.ThrowAsync<FachlicherFehler>(() => d.UebernehmenAsync(start.RundeId, fach, "Quiz 7er", [new(fehlt, 3)]))).Grundcode.ShouldBe("NICHT_TEILGENOMMEN");
            var nachweis = await d.UebernehmenAsync(start.RundeId, fach, "Quiz 7er", [new(anna, 1), new(ben, 3, -1)]);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.UebernehmenAsync(start.RundeId, fach, "nochmal", []))).Grundcode.ShouldBe("SCHON_UEBERNOMMEN");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Leistungsnachweis>().SingleAsync(l => l.Id == nachweis)).Art.ShouldBe(Leistungsnachweisart.Lernzielkontrolle);
            (await db.Q<Bewertung>().CountAsync(b => b.LeistungsnachweisId == nachweis && b.ErsetztDurchId == null)).ShouldBe(2, "keine Note für Fehlende");
            (await d.RundenAsync()).Single(r => r.Id == start.RundeId).Uebernommen.ShouldBeTrue();
        }
    }

    private const string PodiumExportNeu = """
        {
          "id": 0, "title": "Neue Fragetypen", "description": "",
          "questions": [
            { "text": "Wie viele Knochen hat ein Erwachsener?", "timeLimitSeconds": 30, "pointsMultiplier": 1, "kind": "estimate",
              "options": [], "correctValue": 206, "tolerance": 10, "unit": "Stück", "explanation": "Babys haben rund 300.", "notes": "Überleitung Skelett" },
            { "text": "Ordne nach Entfernung zur Sonne", "timeLimitSeconds": 20, "pointsMultiplier": 1, "kind": "order",
              "options": [ { "text": "Merkur", "isCorrect": true }, { "text": "Venus", "isCorrect": true }, { "text": "Erde", "isCorrect": true } ] },
            { "text": "Wird nicht gespielt\n\n- Liste bleibt", "timeLimitSeconds": 20, "pointsMultiplier": 1,
              "options": [ { "text": "a", "isCorrect": true }, { "text": "b", "isCorrect": false } ] }
          ]
        }
        """;

    [Fact]
    public async Task Schaetzfrage_und_Reihenfolge_werden_importiert_exportiert_gespielt_und_ausgewertet()
    {
        Rundenstart start;
        Guid quizId;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<QuizDienst>();
            quizId = await d.ImportierenAsync(PodiumExportNeu);
            var e = await d.EntwurfAsync(quizId);
            e.Fragen[0].Art.ShouldBe(Quizfragenart.Schaetzfrage);
            e.Fragen[0].Wert.ShouldBe(206);
            e.Fragen[0].Erklaerung.ShouldBe("Babys haben rund 300.");
            e.Fragen[1].Art.ShouldBe(Quizfragenart.Reihenfolge);
            e.Fragen[2].Text.ShouldContain("\n- Liste bleibt", Case.Sensitive, "Markdown behält Zeilenumbrüche");
            var json = (await d.ExportierenAsync(quizId)).Json;
            json.ShouldContain("\"kind\": \"estimate\"");
            json.ShouldContain("\"correctValue\": 206");
            Should.Throw<FachlicherFehler>(() => QuizDienst.Bereinigen(e with { Fragen = [e.Fragen[0] with { Wert = null }] })).Grundcode.ShouldBe("ANGABE_FEHLT");

            start = await d.StartenAsync(quizId, umgebung.Demo.Klassen["2b"], Quizteilnahmeart.MitKonto, [0, 1]);
            start.Fragen.Count.ShouldBe(2, "nur die ausgewählten Fragen");
            start.PersonId.ShouldNotBe(Guid.Empty);

            // Bild ablegen (PNG 1×1) und über den Schlüssel abrufen; SVG wird abgelehnt
            var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
            var verweis = await d.BildAblegenAsync(png, "punkt.png");
            verweis.ShouldStartWith("![punkt](api/media/");
            var schluessel = verweis[(verweis.IndexOf("media/", StringComparison.Ordinal) + 6)..^1];
            (await d.BildAsync(schluessel))!.Value.Typ.ShouldBe("image/png");
            (await d.BildAsync("../geheim")).ShouldBeNull();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.BildAblegenAsync("<svg onload=alert(1)>"u8.ToArray()))).Grundcode.ShouldBe("FORMAT");
        }

        var schaetzung = start.Fragen[0];
        var ordnung = start.Fragen[1];
        var richtigeFolge = ordnung.Optionen.Select(o => o.Id).ToList();
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>().AlsAutomatik(umgebung.Demo.SchuleId, "Podium: Ergebnis speichern");
            var anna = start.Erwartet[0].PersonId;
            var ben = start.Erwartet[1].PersonId;
            await s.ServiceProvider.GetRequiredService<QuizDienst>().AbschliessenAsync(start.RundeId,
            [
                new(anna, schaetzung.Id, [], 3000, 200), new(ben, schaetzung.Id, [], 4000, 350),
                new(anna, ordnung.Id, richtigeFolge, 5000), new(ben, ordnung.Id, [.. richtigeFolge.AsEnumerable().Reverse()], 6000),
            ], []);
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var a = await s.ServiceProvider.GetRequiredService<QuizDienst>().AuswertungAsync(start.RundeId);
            a.Fragen[0].Art.ShouldBe(Quizfragenart.Schaetzfrage);
            a.Fragen[0].Richtig.ShouldBe(1, "200 liegt in 206 ± 10, 350 nicht");
            a.Fragen[0].Median.ShouldBe(275);
            a.Fragen[1].Richtig.ShouldBe(1, "nur die vollständig richtige Reihenfolge zählt");
            a.Fragen[1].Verteilung[0].Anzahl.ShouldBe(1, "Merkur nur einmal an erster Stelle");
            a.Fragen[1].Verteilung[1].Anzahl.ShouldBe(2, "Venus liegt bei drei Elementen auch umgedreht in der Mitte");
            a.Kinder.Single(k => k.PersonId == start.Erwartet[0].PersonId).Richtig.ShouldBe(2);
        }
    }

    [Fact]
    public async Task Spitznamen_Runde_speichert_keine_Personen_und_laesst_sich_nicht_benoten()
    {
        Rundenstart start;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<QuizDienst>();
            var id = await d.ImportierenAsync(PodiumExport);
            start = await d.StartenAsync(id, umgebung.Demo.Klassen["2b"], Quizteilnahmeart.Pseudonym);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>().AlsAutomatik(umgebung.Demo.SchuleId, "Podium: Ergebnis speichern");
            var f = start.Fragen[0];
            await s.ServiceProvider.GetRequiredService<QuizDienst>().AbschliessenAsync(start.RundeId,
                [new(start.Erwartet[0].PersonId, f.Id, [f.Optionen[1].Id], 3000), new(null, f.Id, [f.Optionen[0].Id], 4000)], []);
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Quizantwort>().Where(a => a.QuizrundeId == start.RundeId).AllAsync(a => a.PersonId == null)).ShouldBeTrue();
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<QuizDienst>();
            var a = await d.AuswertungAsync(start.RundeId);
            a.Kinder.ShouldBeEmpty();
            a.Fragen[0].Antworten.ShouldBe(2);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.UebernehmenAsync(start.RundeId, Guid.NewGuid(), "x", []))).Grundcode.ShouldBe("NUR_MIT_KONTO");
        }
    }
}
