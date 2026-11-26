using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Foerderung;
using SchulPerfekt.Application.Ganztag;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Application.Wohlbefinden;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Mandanten;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Domain.Wohlbefinden;
using SchulPerfekt.Infrastructure.Hintergrund;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Alltag der Demoschule relativ zum heutigen Tag (nur Demo, Schalter „Startdaten:Alltag“): An jedem Unterrichtstag entstehen über die echten Dienste
/// Krankmeldungen (Eltern-App und Telefon), Abwesenheiten im Kollegium mit Vertretungsvorschlag, ein Elternbrief mit Rücklauf, Raumbuchungen,
/// Abholänderungen im Ganztag, Förderpläne zur Überprüfung, Stimmungsabfragen mit anonymen Antworten und Kummerkasten-Meldungen; danach laufen die
/// Automatiken des Morgens. So ist die Startseite an jedem Tag lebendig – ohne erfundene Kennzahlen, alles steht im Protokoll. Jeder Tag läuft einmal
/// (Vorgang „Alltag: JJJJ-MM-TT“ als Marke). Alle Personen und Inhalte sind erfunden.
/// </summary>
public static class Alltag
{
    private const string Sekretariat = "birgit.hartmann", Schulleitung = "annette.brenner", Konrektor = "tobias.kranz", Hansen = "peter.hansen",
        Brandt = "jonas.brandt", Neumann = "clara.neumann", Sandra = "sandra.schaefer", Julia = "julia.berger";

    public static string Marke(DateOnly tag) => $"Alltag: {tag:yyyy-MM-dd}";

    /// <summary>
    /// Legt den Alltag für heute an, falls heute Unterricht ist und er noch nicht angelegt wurde. Liefert ein kurzes Protokoll. In der Vorführung
    /// „Schulwoche“ (<paramref name="vorfuehrung"/>) erzählt die Geschichte Kollegium, Elternbriefe und Anträge selbst; dann entsteht nur der
    /// Hintergrund (weitere Krankmeldungen, Fehltage, Buchungen, Ganztag, Förderung, Wohlbefinden, Automatik) und die Kinder der Geschichte bleiben unberührt.
    /// </summary>
    public static async Task<string> HeuteAsync(IServiceProvider dienste, CancellationToken abbruch = default, bool vorfuehrung = false)
    {
        Guid schule;
        DateOnly heute;
        await using (var scope = dienste.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            var a = scope.ServiceProvider.GetRequiredService<Ausfuehrung>();
            heute = a.Heute;
            var konto = await db.Q<Konto>().SingleOrDefaultAsync(k => k.Benutzername == Schulleitung, abbruch);
            if (konto is null)
            {
                return "keine Demoschule";
            }

            schule = (await Sicherheit.AnmeldeEndpunkte.SchuleAsync(db, konto.PersonId, heute)).SchuleId ?? Guid.Empty;
            if (await db.Q<Vorgang>().AnyAsync(v => v.SchuleId == schule && v.Art == Marke(heute), abbruch))
            {
                return "schon angelegt";
            }

            if (!(await scope.ServiceProvider.GetRequiredService<StundenplanDienst>().KalendertagAsync(schule, heute, null, abbruch)).Unterricht)
            {
                return "heute kein Unterricht";
            }
        }

        var log = new System.Text.StringBuilder();
        var zufall = new Random(heute.DayNumber);

        async Task Als(string benutzer, Func<IServiceProvider, Task> arbeit, Kanal kanal = Kanal.Verwaltung)
        {
            await using var scope = dienste.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<Datenbank>();
            var konto = await db.Q<Konto>().SingleAsync(k => k.Benutzername == benutzer, abbruch);
            var a = sp.GetRequiredService<Ausfuehrung>();
            (a.KontoId, a.PersonId, a.SchuleId, a.Kanal, a.ZweiterFaktor) = (konto.Id, konto.PersonId, schule, kanal, true);
            await arbeit(sp);
        }

        async Task AlsKind(Guid kind, Func<IServiceProvider, Task> arbeit)
        {
            await using var scope = dienste.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var a = sp.GetRequiredService<Ausfuehrung>();
            (a.PersonId, a.SchuleId, a.Kanal) = (kind, schule, Kanal.Elternportal);
            await arbeit(sp);
        }

        async Task Schritt(string name, Func<Task> s)
        {
            try
            {
                await s();
                log.AppendLine("✓ " + name);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.AppendLine($"✗ {name}: {e.Message}");
            }
        }

        // Klassen und Kinder
        Dictionary<string, Guid> klassen;
        Dictionary<Guid, IReadOnlyList<Guid>> mitglieder = [];
        await using (var scope = dienste.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            klassen = await (from g in db.Q<Lerngruppe>().Where(g => g.SchuleId == schule && g.Art == Lerngruppenart.Klasse)
                             join n in db.Gueltig<Lerngruppenangaben>(heute) on g.Id equals n.LerngruppeId
                             join s in db.Q<Schuljahr>() on g.SchuljahrId equals s.Id
                             where s.Beginn <= heute && heute <= s.Ende
                             select new { g.Id, n.Name }).ToDictionaryAsync(x => x.Name, x => x.Id, abbruch);
            var plan = scope.ServiceProvider.GetRequiredService<StundenplanDienst>();
            foreach (var k in klassen.Values)
            {
                mitglieder[k] = await plan.MitgliederAsync(k, heute, abbruch);
            }
        }

        if (klassen.Count == 0)
        {
            return "keine Klassen im laufenden Schuljahr";
        }

        // Kinder mit Eltern-Testkonten gehören der Geschichte (Vorführung) und werden nicht zufällig ausgewählt
        HashSet<Guid> geschichte;
        await using (var scope = dienste.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            // Eltern der Geschichte (Testkonten auf der Anmeldeseite), nicht alle Eltern mit Konto
            string[] namen = [Sandra, Julia, "stefan.krause", "katharina.vogt", "selin.yilmaz"];
            var eltern = db.Q<Konto>().Where(k => namen.Contains(k.Benutzername)).Select(k => (Guid?)k.PersonId);
            geschichte = (await db.Q<Sorgebeziehung>().Where(s => eltern.Contains(s.PersonId)).Select(s => s.KindId).ToListAsync(abbruch)).ToHashSet();
        }

        foreach (var k in mitglieder.Keys.ToList())
        {
            mitglieder[k] = mitglieder[k].Where(x => !geschichte.Contains(x)).ToList();
        }

        // nur Klassen mit Kindern (neu gebildete Klassen ohne Mitglieder, z. B. aus dem Trockenlauf des Schuljahreswechsels, bleiben außen vor)
        klassen = klassen.Where(k => mitglieder[k.Value].Count > 0).ToDictionary(k => k.Key, k => k.Value);
        if (klassen.Count == 0)
        {
            return "keine Klassen mit Kindern";
        }

        Guid Kind(string klasse, int i) => mitglieder[klassen[klasse]][i % mitglieder[klassen[klasse]].Count];

        async Task<Guid> ErstesKind(string elternteil)
        {
            await using var scope = dienste.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            var person = await db.Q<Konto>().Where(k => k.Benutzername == elternteil).Select(k => k.PersonId).SingleAsync(abbruch);
            return await db.Q<Sorgebeziehung>().Where(s => s.PersonId == person).Select(s => s.KindId).OrderBy(k => k).FirstAsync(abbruch);
        }

        // 1. Krankmeldungen: zwei über die Eltern-App, weitere telefonisch im Sekretariat (ohne Kinder, die schon gemeldet sind)
        var gemeldet = new HashSet<Guid>();
        foreach (var (eltern, text) in new[] { (Sandra, "Fieber"), (Julia, "Magen-Darm") }.Take(vorfuehrung ? 0 : 1 + zufall.Next(2)))
        {
            var kind = await ErstesKind(eltern);
            await Schritt("Krankmeldung über die Eltern-App", () => Als(eltern, sp =>
                sp.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([kind], heute, heute, null, text), Kanal.Elternportal));
            gemeldet.Add(kind);
        }

        var telefonisch = klassen.Keys.OrderBy(_ => zufall.Next()).Take(8 + zufall.Next(5)).Select(k => Kind(k, zufall.Next(30))).Where(k => !gemeldet.Contains(k)).Distinct().ToList();
        await Schritt($"{telefonisch.Count} Krankmeldungen am Telefon", () => Als(Sekretariat, sp =>
            sp.GetRequiredService<KommunikationDienst>().KrankmeldenAsync(telefonisch, heute, heute, null, "telefonisch")));

        // 2. Zwei Kinder mit vielen Fehltagen in den letzten sechs Wochen (ab fünf Tagen erscheint der Hinweis „Gespräch anbieten“)
        foreach (var kind in new[] { Kind(klassen.Keys.Order().ElementAt(9 % klassen.Count), 3), Kind(klassen.Keys.Order().ElementAt(4 % klassen.Count), 7) })
        {
            await Schritt("Fehltage der letzten Wochen nachgetragen", async () =>
            {
                await using var scope = dienste.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
                var von = heute.AddDays(-35);
                var schon = await (from m in db.Q<Domain.Kommunikation.Schuelerabwesenheit>().Where(m => m.KindId == kind)
                                   join z in db.Ueberschneidend<Domain.Kommunikation.Schuelerabwesenheitszeitraum>(von, heute) on m.Id equals z.SchuelerabwesenheitId
                                   select z.Id).CountAsync(abbruch);
                if (schon >= 2)
                {
                    return;
                }

                var block1 = Schultag(heute.AddDays(-24));
                var block2 = Schultag(heute.AddDays(-10));
                await Als(Sekretariat, async sp =>
                {
                    var k = sp.GetRequiredService<KommunikationDienst>();
                    await k.KrankmeldenAsync([kind], block1, Schultag(block1.AddDays(2)), null, "telefonisch");
                    await k.KrankmeldenAsync([kind], block2, Schultag(block2.AddDays(2)), null, "telefonisch");
                });
            });
        }

        // 3. Kollegium: eine Krankmeldung, eine Fortbildung; Vertretungsvorschlag liegt zur Freigabe bereit (in der Vorführung erzählt das die Geschichte)
        if (!vorfuehrung)
        {
        await Schritt("Herr Hansen meldet sich krank", () => Als(Hansen, async sp =>
            await sp.GetRequiredService<VertretungDienst>().MeldenAsync(sp.GetRequiredService<Ausfuehrung>().Person, Domain.Vertretung.Abwesenheitsart.Krank, heute, heute, null, null),
            Kanal.LehrkraefteApp));
        await Schritt("Herr Brandt auf Fortbildung", () => Als(Brandt, async sp =>
            await sp.GetRequiredService<VertretungDienst>().MeldenAsync(sp.GetRequiredService<Ausfuehrung>().Person, Domain.Vertretung.Abwesenheitsart.Fortbildung, heute, heute, null,
                "Fortbildung Sport (erfunden)"), Kanal.LehrkraefteApp));
        await Schritt("Vertretungsvorschlag erstellt", () => Als(Konrektor, async sp => await sp.GetRequiredService<VertretungDienst>().VorschlagErzeugenAsync(heute)));
        }

        // 4. Elternbrief mit Rückmeldung (höchstens einer je Woche) und Rücklauf über die Eltern-App
        await Schritt("Elternbrief mit Rücklauf", async () =>
        {
            if (vorfuehrung)
            {
                return;
            }

            await using (var scope = dienste.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
                var seit = scope.ServiceProvider.GetRequiredService<Ausfuehrung>().Jetzt.AddDays(-7);
                if (await db.Q<Nachricht>().AnyAsync(n => n.SchuleId == schule && n.Versandzeitpunkt >= seit && n.Bestaetigungsregel != Bestaetigungsregel.Keine && !n.IstNachfrage, abbruch))
                {
                    return;
                }
            }

            Guid brief = default;
            var dritte = klassen.Where(k => k.Key.StartsWith('3')).Select(k => k.Value).ToList();
            await Als(Schulleitung, async sp =>
            {
                var k = sp.GetRequiredService<KommunikationDienst>();
                brief = await k.EntwurfAsync("Schwimmunterricht im zweiten Halbjahr",
                    "Liebe Eltern der dritten Klassen,\n\nab Februar gehen die Klassen 3a bis 3d donnerstags ins Hallenbad Lindenbrück. Bitte bestätigen Sie, dass Sie den Brief gelesen haben, und geben Sie Ihrem Kind Badesachen mit.\n\nViele Grüße\nAnnette Brenner",
                    dritte.Select(d => new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = d }).ToList(), Wichtigkeit.Wichtig,
                    Bestaetigungsregel.MindestensEinSorgeberechtigter, Bestaetigungsart.Gelesen, heute.AddDays(7), 2);
                await k.VersendenAsync(brief);
            });
            await Als(Schulleitung, async sp =>
            {
                var k = sp.GetRequiredService<KommunikationDienst>();
                var db = sp.GetRequiredService<Datenbank>();
                var zuordnungen = await db.Q<Empfaengerzuordnung>().Where(e => e.NachrichtId == brief && e.Pflichtig && e.PersonId != null)
                    .Select(e => new { e.KindId, PersonId = e.PersonId!.Value }).ToListAsync(abbruch);
                foreach (var z in zuordnungen.DistinctBy(z => z.KindId).Where((_, i) => i % 10 < 8))
                {
                    await k.BestaetigenAsync(brief, z.KindId, "gelesen", z.PersonId, Rueckkanal.Portal);
                }
            });
        });

        // 4b. Anträge an die Schulleitung (je Wochentag ein anderer): Fortbildung bzw. Auslage aus dem Kollegium
        await Schritt("Antrag an die Schulleitung", async () =>
        {
            if (vorfuehrung)
            {
                return;
            }

            if (heute.DayOfWeek is DayOfWeek.Monday or DayOfWeek.Wednesday or DayOfWeek.Friday)
            {
                await Als(Neumann, async sp => await sp.GetRequiredService<Application.Personal.PersonalDienst>().FortbildungBeantragenAsync("Singen mit Kindern im Ganztag",
                    "Kompetenzteam Lindenbrück (erfunden)", heute.AddDays(30), heute.AddDays(30), 45m));
            }
            else
            {
                await Als(Neumann, async sp => await sp.GetRequiredService<Application.Finanzen.FinanzDienst>().AuslageEinreichenAsync(heute.AddDays(-1), 18.40m,
                    "Musikhaus am Markt (erfunden)", "Ersatzsaiten und Rasseln für den Musikraum", "Fachschaft Musik",
                    System.Text.Encoding.UTF8.GetBytes("%PDF-1.4 Beleg (erfunden)"), "application/pdf"));
            }
        });

        // 5. Raumbuchungen (Musikraum für den Chor, OGS-Raum für die Lesepaten), freie Stunden laut Belegung
        await Schritt("Raumbuchungen", () => Als(Neumann, async sp =>
        {
            var r = sp.GetRequiredService<RaumDienst>();
            var belegung = await r.BelegungAsync(heute);
            foreach (var (raum, zweck, stunden) in new[] { ("Musikraum", "Chorprobe für das Schulfest", 2), ("OGS-Raum", "Lesepaten in den ersten Klassen", 1) })
            {
                var z = belegung.FirstOrDefault(x => x.Name == raum && !x.Gesperrt);
                var frei = z is null ? 0 : Enumerable.Range(1, 6 - stunden + 1).FirstOrDefault(s => !z.Belegung.Any(b => b.Stunde >= s && b.Stunde < s + stunden));
                if (z is not null && frei > 0)
                {
                    await r.BuchenAsync(z.RaumId, null, heute, frei, frei + stunden - 1, zweck);
                }
            }
        }));

        // 6. Ganztag: drei Abholänderungen von Eltern
        await Schritt("Abholänderungen im Ganztag", () => Als(Sekretariat, async sp =>
        {
            var g = sp.GetRequiredService<GanztagDienst>();
            var liste = await g.TageslisteAsync(heute);
            foreach (var z in liste.Where(z => !geschichte.Contains(z.PersonId)).OrderBy(_ => zufall.Next()).Take(3))
            {
                await g.AusnahmeAsync(z.PersonId, heute, Domain.Ganztag.Ganztagsausnahmeart.AndereAbholzeit, new TimeOnly(14, 30), null);
            }
        }));

        // 7. Förderung: ein Förderplan zur Überprüfung in den nächsten Tagen, ein erreichtes Förderziel
        await Schritt("Förderplan zur Überprüfung, Förderziel erreicht", () => Als(Schulleitung, async sp =>
        {
            var f = sp.GetRequiredService<FoerderDienst>();
            var lehrkraft = sp.GetRequiredService<Ausfuehrung>().Person;
            var kind1 = Kind(klassen.Keys.Order().ElementAt(1 % klassen.Count), zufall.Next(20));
            if ((await f.FuerKindAsync(kind1)).Count == 0)
            {
                await f.PlanAnlegenAsync(kind1, "Lesen und Rechtschreiben", "Liest gern vor, braucht beim Schreiben noch Unterstützung (erfunden).", Schultag(heute.AddDays(3)));
            }

            var kind2 = Kind(klassen.Keys.Order().ElementAt(2 % klassen.Count), zufall.Next(20));
            if ((await f.FuerKindAsync(kind2)).Count == 0)
            {
                var plan = await f.PlanAnlegenAsync(kind2, "Sprachförderung Deutsch", "Spricht zuhause Türkisch, erzählt gern (erfunden).", heute.AddDays(60));
                await f.ZielSetzenAsync(plan, null, "Sprachförderung", "Erzählt eine Bildergeschichte in ganzen Sätzen.", "Wöchentliche Sprachgruppe", lehrkraft,
                    Domain.Foerderung.Zielstatus.Erreicht, "Ziel erreicht, nächstes Ziel im Gespräch vereinbaren.");
            }
        }));

        // 8. Wohlbefinden: Stimmungsabfrage in den Klassen 3 und 4 (alle zwei Wochen), anonyme Antworten; Kummerkasten
        await Schritt("Stimmungsabfragen mit anonymen Antworten", async () =>
        {
            foreach (var (name, id) in klassen.Where(k => k.Key[0] is '3' or '4').OrderBy(k => k.Key))
            {
                Guid abfrage = default;
                await using (var scope = dienste.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
                    var seit = heute.AddDays(-14);
                    if (await db.Q<Stimmungsabfrage>().AnyAsync(a => a.LerngruppeId == id && a.Beginn > seit, abbruch))
                    {
                        continue;
                    }
                }

                await Als(Schulleitung, async sp => abfrage = await sp.GetRequiredService<WohlbefindenDienst>().AbfrageStartenAsync(id, "Wie geht es dir diese Woche in der Schule?"));
                foreach (var kind in mitglieder[id].Where((_, i) => i % 4 != 3))
                {
                    var wahl = zufall.Next(100);
                    await AlsKind(kind, sp => sp.GetRequiredService<WohlbefindenDienst>().AntwortenAsync(abfrage, wahl < 76 ? Stimmung.Gut : wahl < 93 ? Stimmung.Mittel : Stimmung.Schlecht));
                }
            }
        });
        await Schritt("Kummerkasten", async () =>
        {
            await using (var scope = dienste.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
                var seit = heute.AddDays(-4);
                if (await db.Q<Kummermeldung>().AnyAsync(m => m.SchuleId == schule && m.Tag > seit, abbruch))
                {
                    return;
                }
            }

            await AlsKind(Kind(klassen.Keys.Order().ElementAt(10 % klassen.Count), 5), sp => sp.GetRequiredService<WohlbefindenDienst>().MeldenAsync(Kummerart.StreitMobbing,
                "In der Pause lassen mich zwei Kinder nie mitspielen und lachen über mich. (erfunden)"));
            await AlsKind(Kind(klassen.Keys.Order().ElementAt(13 % klassen.Count), 9), sp => sp.GetRequiredService<WohlbefindenDienst>().MeldenAsync(Kummerart.SorgeUmAndere,
                "Mein Freund ist seit Tagen sehr traurig und will nicht sagen, warum. (erfunden)"));
        });

        // 9. Automatiken des Morgens (wie der Zeitplaner sie auslöst) und Ereignisverteilung
        var bereiche = dienste.GetRequiredService<IServiceScopeFactory>();
        await Verteilen(bereiche, abbruch);
        foreach (var art in new[] { Planlauf.Nachfrage, Planlauf.Erinnerungen, Planlauf.Foerderplaene, Planlauf.Gesundheit, Planlauf.Eskalation })
        {
            await Schritt("Automatik: " + art, async () => await Planlauf.AusfuehrenAsync(bereiche, art, abbruch));
        }

        await Verteilen(bereiche, abbruch);
        await Als(Schulleitung, async sp =>
        {
            sp.GetRequiredService<Vorgaenge>().Neu(Marke(heute));
            await sp.GetRequiredService<Datenbank>().SaveChangesAsync(abbruch);
        });
        return log.ToString();
    }

    /// <summary>Ereignisse verteilen; läuft der Hintergrunddienst gerade parallel, übernimmt er (Idempotenz über Ereignis × Empfänger).</summary>
    private static async Task Verteilen(IServiceScopeFactory bereiche, CancellationToken abbruch)
    {
        try
        {
            await Ereignisverteiler.EinmalAsync(bereiche, abbruch);
        }
        catch (DbUpdateException)
        {
            Ereignisverteiler.Anstoss.Release();
        }
    }

    /// <summary>Nächster Wochentag ab dem Datum (Wochenenden überspringen).</summary>
    private static DateOnly Schultag(DateOnly tag) =>
        tag.DayOfWeek switch { DayOfWeek.Saturday => tag.AddDays(2), DayOfWeek.Sunday => tag.AddDays(1), _ => tag };
}

/// <summary>Prüft beim Start und danach halbstündlich, ob der Alltag der Demoschule für heute schon angelegt ist (nur mit „Startdaten:Alltag“).</summary>
public sealed class AlltagTakt(IServiceProvider dienste, ILogger<AlltagTakt> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken abbruch)
    {
        while (!abbruch.IsCancellationRequested)
        {
            try
            {
                var ergebnis = await Alltag.HeuteAsync(dienste, abbruch);
                if (ergebnis.Contains('✓') || ergebnis.Contains('✗'))
                {
                    log.LogInformation("Alltag der Demoschule angelegt:\n{Protokoll}", ergebnis);
                }
            }
            catch (Exception fehler) when (fehler is not OperationCanceledException)
            {
                log.LogWarning(fehler, "Alltag der Demoschule nicht angelegt");
            }

            await Task.Delay(TimeSpan.FromMinutes(30), abbruch);
        }
    }
}
