using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Podium;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Infrastructure.Startdaten;
using SchulPerfekt.Web.Podium;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Demo-Quizze für Podium (FA-1407): Frau Lorenz hat „Einmaleins mit 7“ (Mathematik) und ein im Kollegium geteiltes „Herbst im Sachunterricht“.
/// Für die Vorführung „Schulwoche“ spielt <see cref="PodiumRunde"/> eine Runde der 2b mit Konto durch (die Kinder treten ohne echte Geräte bei).
/// </summary>
public static partial class Ergaenzungen
{
    public static readonly Quizentwurf Einmaleins = new(null, "Einmaleins mit 7", "Wiederholung vor der Lernzielkontrolle", null, false,
    [
        new("7 · 8 = ?", 60, 1, [new("54", false), new("56", true), new("58", false), new("63", false)]),
        new("Welche Zahlen sind Vielfache von 7?", 30, 1, [new("14", true), new("24", false), new("35", true), new("45", false)]),
        new("7 · 7 = ?", 20, 1, [new("47", false), new("49", true), new("56", false)]),
        new("Wie viele Tage haben 3 Wochen?", 20, 2, [new("21", true), new("24", false), new("27", false)]),
        new("70 : 7 = ?", 20, 1, [new("7", false), new("10", true), new("17", false)]),
    ]);

    private static readonly Quizentwurf Herbst = new(null, "Herbst im Sachunterricht", "Bäume, Früchte, Tiere im Herbst", null, true,
    [
        new("Welcher Baum trägt Eicheln?", 20, 1, [new("Buche", false), new("Eiche", true), new("Linde", false)]),
        new("Welche Tiere halten Winterschlaf?", 30, 1, [new("Igel", true), new("Fledermaus", true), new("Fuchs", false), new("Amsel", false)]),
        new("Warum verlieren Laubbäume im Herbst ihre Blätter?", 30, 1,
            [new("um im Winter Wasser zu sparen", true), new("weil sie krank sind", false), new("weil der Wind sie abreißt", false)]),
    ]);

    /// <summary>Vorlage für die Zeichenfläche: Rahmen „Mein Weg zur Schule“ mit Haus und Schule als Startpunkt.</summary>
    public static readonly byte[] Schulwegvorlage = System.Text.Encoding.UTF8.GetBytes("""
        {"type":"excalidraw","version":2,"source":"schulperfekt","elements":[
         {"id":"haus","type":"rectangle","x":80,"y":260,"width":140,"height":110,"angle":0,"strokeColor":"#1e1e1e","backgroundColor":"#ffec99","fillStyle":"solid","strokeWidth":2,"strokeStyle":"solid","roughness":1,"opacity":100,"groupIds":[],"frameId":null,"roundness":null,"seed":11,"version":1,"versionNonce":1,"isDeleted":false,"boundElements":null,"updated":1,"link":null,"locked":false},
         {"id":"schule","type":"rectangle","x":620,"y":200,"width":200,"height":170,"angle":0,"strokeColor":"#1e1e1e","backgroundColor":"#a5d8ff","fillStyle":"solid","strokeWidth":2,"strokeStyle":"solid","roughness":1,"opacity":100,"groupIds":[],"frameId":null,"roundness":null,"seed":12,"version":1,"versionNonce":2,"isDeleted":false,"boundElements":null,"updated":1,"link":null,"locked":false},
         {"id":"t1","type":"text","x":100,"y":300,"width":100,"height":25,"angle":0,"strokeColor":"#1e1e1e","backgroundColor":"transparent","fillStyle":"solid","strokeWidth":1,"strokeStyle":"solid","roughness":1,"opacity":100,"groupIds":[],"frameId":null,"roundness":null,"seed":13,"version":1,"versionNonce":3,"isDeleted":false,"boundElements":null,"updated":1,"link":null,"locked":false,"text":"Zuhause","fontSize":20,"fontFamily":5,"textAlign":"left","verticalAlign":"top","containerId":null,"originalText":"Zuhause","autoResize":true,"lineHeight":1.25},
         {"id":"t2","type":"text","x":640,"y":270,"width":160,"height":25,"angle":0,"strokeColor":"#1e1e1e","backgroundColor":"transparent","fillStyle":"solid","strokeWidth":1,"strokeStyle":"solid","roughness":1,"opacity":100,"groupIds":[],"frameId":null,"roundness":null,"seed":14,"version":1,"versionNonce":4,"isDeleted":false,"boundElements":null,"updated":1,"link":null,"locked":false,"text":"Lindenhofschule","fontSize":20,"fontFamily":5,"textAlign":"left","verticalAlign":"top","containerId":null,"originalText":"Lindenhofschule","autoResize":true,"lineHeight":1.25},
         {"id":"t3","type":"text","x":260,"y":80,"width":360,"height":45,"angle":0,"strokeColor":"#1971c2","backgroundColor":"transparent","fillStyle":"solid","strokeWidth":1,"strokeStyle":"solid","roughness":1,"opacity":100,"groupIds":[],"frameId":null,"roundness":null,"seed":15,"version":1,"versionNonce":5,"isDeleted":false,"boundElements":null,"updated":1,"link":null,"locked":false,"text":"Mein Weg zur Schule","fontSize":36,"fontFamily":5,"textAlign":"left","verticalAlign":"top","containerId":null,"originalText":"Mein Weg zur Schule","autoResize":true,"lineHeight":1.25}
        ],"appState":{"viewBackgroundColor":"#ffffff","gridSize":null},"files":{}}
        """);

    private static async Task PodiumAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await using var scope = dienste.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<Datenbank>();
        var konto = await db.Q<Konto>().SingleAsync(k => k.Id == demo.Konten["lehrkraft-lor"]);
        var a = sp.GetRequiredService<Ausfuehrung>();
        (a.KontoId, a.PersonId, a.SchuleId) = (konto.Id, konto.PersonId, demo.SchuleId);
        var mathe = await db.Gueltig<Fachangaben>(a.Heute).Where(f => f.Kuerzel == "M").Select(f => (Guid?)f.FachId).FirstOrDefaultAsync();
        var su = await db.Gueltig<Fachangaben>(a.Heute).Where(f => f.Kuerzel == "SU").Select(f => (Guid?)f.FachId).FirstOrDefaultAsync();
        var d = sp.GetRequiredService<QuizDienst>();
        await d.SpeichernAsync(Einmaleins with { FachId = mathe });
        await d.SpeichernAsync(Herbst with { FachId = su }, "Podium-Export");
    }
}

/// <summary>Spielt eine Podium-Runde ohne echte Geräte durch (nur Vorführung): Kinder treten mit ihrem Konto bei und antworten nach festem Muster.</summary>
public static class PodiumRunde
{
    /// <summary>Zuletzt gestartete Vorführrunde (für die Entwicklungs-Umleitungen auf Leinwand und Auswertung).</summary>
    public static Game? Letzte { get; private set; }

    public static Game Starten(GameManager spiele, Rundenstart start, string basis, int fehlen)
    {
        var g = Letzte = spiele.Create(start, basis);
        var i = 0;
        foreach (var kind in start.Erwartet.SkipLast(fehlen))
        {
            spiele.JoinKonto(g, kind.PersonId, new Avatar(i % 6, (i * 3) % 12, i % 5, (i * 2) % 6, i % 4, i % 24, i % 7 == 3 ? 1 : 0), $"vorfuehrung-{i}");
            i++;
        }

        return g;
    }

    /// <summary>Alle (bis auf <paramref name="auslassen"/>) antworten; etwa jede sechste Antwort ist falsch, je Kind verschieden verteilt.</summary>
    public static async Task AntwortenAsync(GameManager spiele, Game g, int auslassen)
    {
        List<Player> spieler;
        int frage;
        lock (g.Lock)
        {
            spieler = g.Players.Values.OrderBy(p => p.JoinOrder).SkipLast(auslassen).ToList();
            frage = g.QuestionIndex;
        }

        var q = g.Questions[frage];
        var richtig = q.Options.Select((o, i) => (o, i)).Where(x => x.o.Correct).Select(x => x.i).ToArray();
        var falsch = q.Options.Select((o, i) => (o, i)).Where(x => !x.o.Correct).Select(x => x.i).Take(1).ToArray();
        foreach (var p in spieler)
        {
            await spiele.AnswerAsync(g, p.ConnectionId!, frage, (p.JoinOrder * 5 + frage * 3) % 7 == 0 || (p.JoinOrder + frage) % 11 == 0 ? falsch : richtig);
            await Task.Delay(40);
        }
    }

    /// <summary>Bis zur Siegerehrung bzw. zum Ende durchspielen.</summary>
    public static async Task DurchspielenAsync(GameManager spiele, Game g, Phase bis)
    {
        for (var schritte = 0; schritte < 100 && g.Phase != bis && g.Phase != Phase.Final; schritte++)
        {
            if (g.Phase == Phase.Answering)
            {
                await AntwortenAsync(spiele, g, 0);
                await Task.Delay(200);
                if (g.Phase != Phase.Answering)
                {
                    continue;
                }
            }

            await spiele.NextAsync(g);
            await Task.Delay(150);
        }
    }
}
