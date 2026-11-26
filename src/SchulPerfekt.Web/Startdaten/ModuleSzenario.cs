using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Gemeinschaft;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Lernen;
using SchulPerfekt.Application.Sport;
using SchulPerfekt.Application.Personal;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Personal;
using SchulPerfekt.Domain.Sport;
using SchulPerfekt.Domain.Lernen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Infrastructure.Startdaten;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Demodaten der Module 23 und 26 bis 31 (erste Versionen), angelegt über die echten Dienste mit den Testkonten der Rolle. Alles erfunden.
/// </summary>
public static partial class Ergaenzungen
{
    private static async Task AlsAsync(IServiceProvider dienste, Demoschuldaten demo, string konto, Func<IServiceProvider, Task> arbeit)
    {
        await using var scope = dienste.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<Datenbank>();
        var k = await db.Q<Konto>().SingleAsync(x => x.Id == demo.Konten[konto]);
        var a = sp.GetRequiredService<Ausfuehrung>();
        a.KontoId = k.Id;
        a.PersonId = k.PersonId;
        a.SchuleId = demo.SchuleId;
        a.ZweiterFaktor = true;
        await arbeit(sp);
    }

    /// <summary>Vergebene Rolle für ein Testkonto (wie die Ersthelfer).</summary>
    private static async Task RolleAsync(IServiceProvider dienste, Demoschuldaten demo, string konto, Rolle rolle)
    {
        await using var scope = dienste.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<Datenbank>();
        var a = sp.GetRequiredService<Ausfuehrung>().AlsAutomatik(demo.SchuleId, "Startdaten");
        var v = sp.GetRequiredService<Vorgaenge>().Neu($"Rolle vergeben: {rolle}");
        var person = await db.Q<Konto>().Where(k => k.Id == demo.Konten[konto]).Select(k => k.PersonId).SingleAsync();
        db.Add(Zeitachse.Erfassen(new Rollenvergabe
        {
            PersonId = person, SchuleId = demo.SchuleId, Rolle = rolle, Bereichsart = Bereichsart.Schule, BereichId = demo.SchuleId,
        }, a.Heute.AddDays(-60), null, v));
        await db.SaveChangesAsync();
    }

    private static async Task PortfolioAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        Guid lena = Guid.Empty;
        await AlsAsync(dienste, demo, "schueler-lena", async sp =>
        {
            var p = sp.GetRequiredService<PortfolioDienst>();
            lena = sp.GetRequiredService<Ausfuehrung>().Person;
            var vortrag = await p.EintragAsync(lena, Portfolioart.Arbeit, "Mein Vortrag über Igel im Winter", "Plakat und Vortrag in der 4d, mit Fotos aus unserem Garten.");
            await p.EintragAsync(lena, Portfolioart.Reflexion, "Was ich beim Vortrag gelernt habe", "Ich war aufgeregt, aber die Fragen der anderen haben mir Spaß gemacht.");
            await p.FreigebenAsync(vortrag, true);
        });
        await AlsAsync(dienste, demo, "lehrkraft-vog", async sp =>
        {
            var p = sp.GetRequiredService<PortfolioDienst>();
            await p.EintragAsync(lena, Portfolioart.Zertifikat, "Lesepass Stufe 4", "alle zehn Bücher gelesen und vorgestellt");
            var w = await p.WettbewerbAsync("Känguru der Mathematik", sp.GetRequiredService<Ausfuehrung>().Heute.AddDays(-30), [lena]);
            await p.ErgebnisAsync(w, lena, "Urkunde, 81 Punkte, weitester Känguru-Sprung der 4d");
        });
    }

    /// <summary>Herr Brandt (Sport) trägt Schwimmnachweise der 3b ein und die ersten Werte des Sportfests.</summary>
    private static async Task SportAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await AlsAsync(dienste, demo, "lehrkraft-bra", async sp =>
        {
            var s = sp.GetRequiredService<SportDienst>();
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;
            var klasse = demo.Klassen["3b"];
            var kinder = await s.KlasseAsync(klasse);
            var zufall = new Random(27);
            foreach (var (k, i) in kinder.Select((k, i) => (k, i)))
            {
                if (i % 6 != 5)
                {
                    await s.NachweisAsync(k.KindId, i % 3 == 0 ? Sportnachweisart.SchwimmBronze : Sportnachweisart.Seepferdchen, heute.AddMonths(-6 - i % 10));
                }
            }

            var fest = await s.SportfestAsync($"Bundesjugendspiele {heute.Year}", heute.AddDays(-50));
            foreach (var k in kinder.Take(12))
            {
                await s.WertAsync(fest, k.KindId, Sportdisziplin.Sprint50, Math.Round(8.4m + (decimal)zufall.NextDouble() * 2.2m, 1));
                await s.WertAsync(fest, k.KindId, Sportdisziplin.Weitsprung, Math.Round(2.3m + (decimal)zufall.NextDouble() * 1.3m, 2));
                await s.WertAsync(fest, k.KindId, Sportdisziplin.Wurf80, Math.Round(12m + (decimal)zufall.NextDouble() * 16m, 1));
            }
        });
    }

    /// <summary>Schulleitung: Gefährdungsbeurteilungen, Unterweisung Brandschutz, Frau Neumann im Vorbereitungsdienst bei Frau Lorenz (alles erfunden).</summary>
    private static async Task ArbeitsschutzAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await AlsAsync(dienste, demo, "schulleitung", async sp =>
        {
            var d = sp.GetRequiredService<ArbeitsschutzDienst>();
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;
            await d.BeurteilungAsync("Turnhalle und Geräteraum", "Mattenwagen klemmt, sonst ohne Befund", 12, [("Rollen am Mattenwagen tauschen", heute.AddDays(10))]);
            await d.BeurteilungAsync("Werkraum (Holz)", "Absaugung schwach, Gehörschutz fehlt", 24,
                [("Absaugung warten lassen", heute.AddDays(21)), ("Gehörschutz für 15 Kinder beschaffen", heute.AddDays(30))]);
            await d.BeurteilungAsync("Lehrküche", "ohne Befund", 36, []);
            var alle = new List<Guid>();
            foreach (var name in new[] { "Lorenz", "Brandt", "Hansen", "Vogel", "Kranz", "Hartmann", "Kuhn", "Roth" })
            {
                alle.AddRange((await d.BeschaeftigteSuchenAsync(name)).Select(p => p.Id));
            }

            await d.UnterweisungAsync("Brandschutz und Räumung", heute.AddMonths(-2), 12, alle);
            await d.UnterweisungAsync("Erste Hilfe (Auffrischung)", heute.AddMonths(-11), 24, alle.Take(4).ToList());
            var neumann = (await d.BeschaeftigteSuchenAsync("Clara Neumann")).First().Id;
            var lorenz = (await d.BeschaeftigteSuchenAsync("Katrin Lorenz")).First().Id;
            var a = await d.AusbildungAsync(neumann, Ausbildungsart.Vorbereitungsdienst, lorenz, "ZfsL Lindenbrück (erfunden)", heute.AddMonths(-3), heute.AddMonths(15));
            await d.BesuchAsync(a, heute.AddDays(9), 3, "Mathematik 2b", "Fachleiterin Mathematik");
        });
    }

    /// <summary>Schulleitung: Schulprogramm (beschlossen) und Medienkonzept (Entwurf), Fortbildungsbedarf (alles erfunden).</summary>
    private static async Task SchulprogrammAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await AlsAsync(dienste, demo, "schulleitung", async sp =>
        {
            var d = sp.GetRequiredService<SchulprogrammDienst>();
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;
            var sp1 = await d.KonzeptAsync(Konzeptart.Schulprogramm, "Schulprogramm der Grundschule am Lindenhof",
                "# Leitbild\n\nWir lernen miteinander und voneinander – jedes Kind zählt.\n\n## Schwerpunkte\n\n- Lesen in allen Fächern\n- Bewegte Schule\n- Ganztag als Lernort", 24);
            await d.BeschliessenAsync(sp1, "Schulkonferenz", heute.AddMonths(-14), 24);
            await d.KonzeptAsync(Konzeptart.Medienkonzept, "Medienkonzept 2026–2028",
                "## Ausstattung\n\nJe Jahrgang ein Tablet-Koffer, eigene Geräteverwaltung.\n\n## Kompetenzen\n\nOrientierung am Medienkompetenzrahmen NRW (⚑ prüfen).", 12);
            await d.BedarfAsync("Lesen fördern", 1, 600);
            await d.BedarfAsync("Tablets im Unterricht", 2, 400);
            await d.BedarfAsync("Erste Hilfe", 2, 250);
        });
    }

    /// <summary>Sekretariat: Neuigkeiten für die Website und ein Infoabend zur Einschulung (erfunden).</summary>
    private static async Task OeffentlichkeitAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await AlsAsync(dienste, demo, "sekretariat", async sp =>
        {
            var d = sp.GetRequiredService<OeffentlichkeitDienst>();
            var jetzt = sp.GetRequiredService<Ausfuehrung>().Jetzt;
            await d.NeuigkeitAsync("Adventsbasar am 4. Dezember", "Ab 15 Uhr verkaufen die Klassen Gebasteltes und Gebackenes; der Erlös geht an den Förderverein.");
            await d.NeuigkeitAsync("Lesewoche: Danke an die Lesepaten", "Zwölf Lesepatinnen und -paten haben in dieser Woche mit unseren Erstklässlern gelesen.");
            await d.InfoveranstaltungAsync("Infoabend zur Einschulung 2027/28", jetzt.AddDays(16).Date.AddHours(18), "Aula der Grundschule am Lindenhof", 80);
            var t = sp.GetRequiredService<TelefonieDienst>();
            await t.NotizAsync("0231 998877", "Busunternehmen (erfunden): Abfahrt zum Zoo am Mittwoch 8:15 statt 8:00 – bitte Klassenleitung 2b informieren.", true);
            await t.NotizAsync("0170 1234567", "Opa von Paul (1c) fragt nach dem Termin des Adventsbasars – Infos per Brief.", false);
        });
    }

    private static async Task GemeinschaftAsync(IServiceProvider dienste, Demoschuldaten demo)
    {
        await AlsAsync(dienste, demo, "hausmeister", async sp =>
        {
            var g = sp.GetRequiredService<GemeinschaftDienst>();
            await g.FundAsync("Blaue Regenjacke, Größe 128, mit Dino-Aufnäher", "Schulhof am Klettergerüst", null);
            await g.FundAsync("Brotdose grün mit Gummiband", "Mensa", null);
            await g.FundAsync("Turnbeutel rot (Sportschuhe Gr. 31)", "Turnhalle", null);
        });

        // Frau Sommer ist Kassenwartin des Fördervereins (erfunden)
        await RolleAsync(dienste, demo, "lehrkraft-som", Rolle.Foerderverein);
        await AlsAsync(dienste, demo, "lehrkraft-som", async sp =>
        {
            var g = sp.GetRequiredService<GemeinschaftDienst>();
            var namen = new[] { ("Helga Berger", 24m), ("Familie Schäfer", 36m), ("Dr. Paul Winter", 60m), ("Bäckerei Lindner (Spende)", 120m), ("Katharina Vogt", 24m) };
            var i = 0;
            foreach (var (name, beitrag) in namen)
            {
                var m = await g.MitgliedAsync(name, null, beitrag);
                if (i++ % 2 == 0)
                {
                    await g.BeitragAsync(m, beitrag);
                }
            }

            await g.ZuschussAsync("Zuschuss Zooausflug (Eintritt für alle Kinder der 2b)", 150m, demo.Klassen.GetValueOrDefault("2b") is { } k && k != Guid.Empty ? k : null);
            await g.ZuschussAsync("Spielgeräte für die Pause", 380m, null);
        });
    }
}
