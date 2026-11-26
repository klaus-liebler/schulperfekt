using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Wohlbefinden;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Wohlbefinden;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Demodaten zu Modul 24 (Beratungsfälle, Feedback, Beschwerden) und Modul 7 (Kinderschutz), über die echten Dienste. Alles erfunden.
/// </summary>
public static partial class Ergaenzungen
{
    private static async Task BeratungAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        // Frau Sommer (Beratungsteam) übernimmt eine anonyme Meldung als Fall und legt einen Fall zu einem Kind an
        await AlsAsync(dienste, demo, "lehrkraft-som", async sp =>
        {
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;
            var d = sp.GetRequiredService<BeratungDienst>();
            var meldung = (await sp.GetRequiredService<WohlbefindenDienst>().KummerkastenAsync()).FirstOrDefault(m => !m.Gelesen);
            if (meldung is not null)
            {
                var f = await d.FallAnlegenAsync("Ausgrenzung in der Pause", Dringlichkeit.Mittel, kummermeldung: meldung.Id,
                    ersteNotiz: "Meldung über den Kummerkasten; Klassenrat zum Thema Pausenspiele anregen.");
                await d.EintragAsync(f, Beratungseintragsart.Massnahme, "Pausenspiele-Kiste mit der Klassenleitung eingeführt, Pausenhelfer eingeteilt.", heute.AddDays(7));
            }

            var kinder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(demo.Klassen["3b"], heute);
            if (kinder.Count > 4)
            {
                var f = await d.FallAnlegenAsync("Konzentration und Rückzug seit den Herbstferien", Dringlichkeit.Hoch, kinder[4], wiedervorlage: heute,
                    ersteNotiz: "Klassenleitung berichtet: wirkt müde, spricht kaum, Hausaufgaben fehlen häufig.");
                await d.EintragAsync(f, Beratungseintragsart.Gespraech, "Einzelgespräch in der Frühstückspause; erzählt von Streit zu Hause. Gesprächsangebot an die Mutter.");
            }
        });

        // Herr Brandt meldet Anhaltspunkte, die Schulleitung führt den Vorgang weiter
        Guid? vorgang = null;
        await AlsAsync(dienste, demo, "lehrkraft-bra", async sp =>
        {
            var kinder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(demo.Klassen["2a"], sp.GetRequiredService<Ausfuehrung>().Heute);
            if (kinder.Count > 3)
            {
                vorgang = await sp.GetRequiredService<BeratungDienst>().KinderschutzMeldenAsync(kinder[3],
                    "Beim Umziehen für den Sport am Montag blaue Flecken an beiden Oberarmen gesehen. Auf Nachfrage: „bin hingefallen“. Wirkte ängstlich.");
            }
        });
        if (vorgang is { } v)
        {
            await AlsAsync(dienste, demo, "schulleitung", sp => sp.GetRequiredService<BeratungDienst>().KinderschutzSchrittAsync(v, Kinderschutzschritt.Teamberatung,
                "Beratung mit Klassenleitung und Schulsozialarbeit: weitere Beobachtung, anonymisierte Fallberatung bei der Beratungsstelle anfragen."));
        }

        // Sonderpädagogischer Bedarf und Schulbegleitung für ein Kind der 1b (Modul 7)
        await AlsAsync(dienste, demo, "schulleitung", async sp =>
        {
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;
            var kinder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(demo.Klassen["1b"], heute);
            if (kinder.Count < 3 || !demo.Personen.TryGetValue("schulbegleitung", out var begleitung))
            {
                return;
            }

            var s = sp.GetRequiredService<Application.Foerderung.SonderpaedagogikDienst>();
            await s.BedarfAsync(kinder[2], Foerderschwerpunkt.EmotionaleSozialeEntwicklung, Verfahrensstand.Beantragt, null, null, null, heute.AddDays(-200));
            await s.BedarfAsync(kinder[2], Foerderschwerpunkt.EmotionaleSozialeEntwicklung, Verfahrensstand.Festgestellt, Foerderort.GemeinsamesLernen, heute.AddDays(-120), null,
                heute.AddDays(-110));
            await s.BegleitungAsync(kinder[2], begleitung, "Lebenshilfe Lindenbrück", 22.5m, heute.AddDays(-100), null);
        });

        // Herr Hansen holt Feedback in einer seiner Klassen ein
        await AlsAsync(dienste, demo, "lehrkraft-han", async sp =>
        {
            var f = sp.GetRequiredService<FeedbackDienst>();
            var klassen = await f.EigeneKlassenAsync();
            if (klassen.Count == 0)
            {
                return;
            }

            var runde = await f.StartenAsync(klassen[0].Id, 10);
            var kinder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(klassen[0].Id, sp.GetRequiredService<Ausfuehrung>().Heute);
            string?[] wuensche = ["Mehr englische Lieder", null, "Öfter Spiele zum Wiederholen", null, null, "Langsamer sprechen", null, null, null];
            for (var i = 0; i < Math.Min(9, kinder.Count); i++)
            {
                var n = i;
                await AlsKindAsync(dienste, demo, kinder[i], ksp => ksp.GetRequiredService<FeedbackDienst>().AntwortenAsync(runde,
                    Enum.GetValues<Feedbackaspekt>().ToDictionary(a => a, a => Math.Clamp(4 - (n + (int)a) % 3, 1, 4)), wuensche[n]));
            }
        });

        // Das Sekretariat nimmt zwei Beschwerden auf; eine ist überfällig (Eingang vor drei Wochen)
        await AlsAsync(dienste, demo, "sekretariat", async sp =>
        {
            var d = sp.GetRequiredService<BeschwerdeDienst>();
            var bra = (await d.PersonenSuchenAsync("Brandt", true)).FirstOrDefault();
            var leitung = (await d.PersonenSuchenAsync("Schulleitung", true)).FirstOrDefault() ?? bra;
            if (bra is null || leitung is null)
            {
                return;
            }

            await d.AufnehmenAsync(Beschwerdekanal.EMail, "Familie Schäfer", "Sportunterricht bei Kälte draußen",
                "Die Kinder waren am Dienstag bei 3 Grad ohne Jacken auf dem Sportplatz.", bra.Id);
            var alt = await d.AufnehmenAsync(Beschwerdekanal.Telefon, "Herr Lindner", "Elterntaxis vor der Einfahrt",
                "Morgens parken Eltern auf dem Gehweg; sein Sohn musste auf die Straße ausweichen.", leitung.Id);
            var db = sp.GetRequiredService<Datenbank>();
            var b = await db.Q<Beschwerde>().SingleAsync(x => x.Id == alt);
            b.Eingang = b.Eingang.AddDays(-21);
            b.Frist = b.Eingang.AddDays(BeschwerdeDienst.StandardfristTage);
            await db.SaveChangesAsync();
        });
    }

    private static async Task AlsKindAsync(IServiceProvider dienste, Demoschuldaten demo, Guid kind, Func<IServiceProvider, Task> arbeit)
    {
        await using var scope = dienste.CreateAsyncScope();
        var a = scope.ServiceProvider.GetRequiredService<Ausfuehrung>();
        (a.PersonId, a.SchuleId, a.Kanal) = (kind, demo.SchuleId, Domain.Gemeinsam.Kanal.Elternportal);
        await arbeit(scope.ServiceProvider);
    }
}
