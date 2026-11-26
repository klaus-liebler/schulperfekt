using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Aufnahme;
using SchulPerfekt.Application.Aufsicht;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dateien;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Finanzen;
using SchulPerfekt.Application.Foerderung;
using SchulPerfekt.Application.Ganztag;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Leistung;
using SchulPerfekt.Application.Lernen;
using SchulPerfekt.Application.Mitwirkung;
using SchulPerfekt.Application.Notfall;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Application.Personal;
using SchulPerfekt.Application.Podium;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Schuljahreswechsel;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Termine;
using SchulPerfekt.Application.Traeger;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Application.Wuensche;
using SchulPerfekt.Domain.Aufsicht;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Personen;

namespace SchulPerfekt.Web.Startdaten;

/// <summary>
/// Vorführung „Eine turbulente Schulwoche in der Lindenhofschule“ (nur Entwicklung, für die Präsentation mit echten Bildschirmfotos): je Tag die
/// Ereignisse der Geschichte über die echten Dienste mit den Testkonten der jeweiligen Rolle. Jeder Tag läuft höchstens einmal (Vorgang als
/// Marke). Alle Personen und Inhalte sind erfunden.
/// </summary>
public static class Schulwoche
{
    private sealed class Lauf(IServiceProvider wurzel, StringBuilder log)
    {
        public async Task AlsAsync(string benutzer, Func<IServiceProvider, Task> arbeit, Kanal kanal = Kanal.Verwaltung)
        {
            await using var scope = wurzel.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<Datenbank>();
            var konto = await db.Q<Konto>().SingleAsync(k => k.Benutzername == benutzer);
            var a = sp.GetRequiredService<Ausfuehrung>();
            a.KontoId = konto.Id;
            a.PersonId = konto.PersonId;
            a.SchuleId = (await Sicherheit.AnmeldeEndpunkte.SchuleAsync(db, konto.PersonId, a.Heute)).SchuleId;
            a.Kanal = kanal;
            a.ZweiterFaktor = true;
            await arbeit(sp);
        }

        public async Task SchrittAsync(string name, Func<Task> schritt)
        {
            try
            {
                await schritt();
                log.AppendLine("✓ " + name);
            }
            catch (Exception e)
            {
                log.AppendLine($"✗ {name}: {e.GetType().Name}: {e.Message}");
            }
        }

        public async Task<Guid> PersonAsync(string benutzer)
        {
            await using var scope = wurzel.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<Datenbank>().Q<Konto>().Where(k => k.Benutzername == benutzer).Select(k => k.PersonId).SingleAsync();
        }

        public async Task<Guid> KindAsync(string elternteil, string vorname)
        {
            await using var scope = wurzel.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            var eltern = await db.Q<Konto>().Where(k => k.Benutzername == elternteil).Select(k => k.PersonId).SingleAsync();
            var kinder = await db.Q<Sorgebeziehung>().Where(s => s.PersonId == eltern).Select(s => s.KindId).ToListAsync();
            return await db.Gueltig<Personenname>(DateOnly.FromDateTime(DateTime.Today)).Where(n => kinder.Contains(n.PersonId) && n.Vorname == vorname).Select(n => n.PersonId).FirstAsync();
        }

        public async Task<Guid> KlasseAsync(string name)
        {
            await using var scope = wurzel.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            return await db.Q<Domain.Stundenplan.Lerngruppe>().Where(g => g.Art == Domain.Stundenplan.Lerngruppenart.Klasse)
                .Join(db.Q<Domain.Stundenplan.Lerngruppenangaben>().Where(a => a.ErsetztDurchId == null && a.Name == name), g => g.Id, a => a.LerngruppeId, (g, a) => g.Id).FirstAsync();
        }
    }

    private const string Vogel = "carina.vogel";

    private const string Sekretariat = "birgit.hartmann", Schulleitung = "annette.brenner", Konrektor = "tobias.kranz", Lorenz = "katrin.lorenz",
        Hansen = "peter.hansen", Brandt = "jonas.brandt", Hausmeister = "ralf.kuhn", Ogs = "tanja.roth", It = "leon.martens", Julia = "julia.berger",
        Sandra = "sandra.schaefer", Katharina = "katharina.vogt", Traeger = "doris.lehmann", Aufsicht = "markus.feld";

    public static async Task<string> TagAsync(IServiceProvider dienste, string tag)
    {
        var log = new StringBuilder();
        await using (var scope = dienste.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            if (await db.Q<Vorgang>().AnyAsync(v => v.Art == "Schulwoche: " + tag))
            {
                return $"{tag}: schon gelaufen";
            }
        }

        var l = new Lauf(dienste, log);
        // An den Schultagen der Geschichte läuft im Hintergrund der gewöhnliche Alltag der Schule (ohne die Personen der Geschichte)
        if (tag is "montag" or "dienstag" or "mittwoch" or "donnerstag" or "freitag")
        {
            foreach (var zeile in (await Alltag.HeuteAsync(dienste, default, true)).Split('\n').Where(z => z.StartsWith('✗')))
            {
                log.AppendLine("Alltag " + zeile.TrimEnd());
            }
        }

        switch (tag)
        {
            case "prolog": await PrologAsync(l); break;
            case "montag": await MontagAsync(l); break;
            case "dienstag": await DienstagAsync(l); break;
            case "dienstag-ende": await UebungEndeAsync(l); break;
            case "montag-stunde": await MontagStundeAsync(l); break;
            case "mittwoch": await MittwochAsync(l); break;
            case "donnerstag": await DonnerstagAsync(l); break;
            case "freitag": await FreitagAsync(l); break;
            case "podium-start": await PodiumStartAsync(l, dienste); break;
            case "podium-frage": await PodiumFrageAsync(dienste); break;
            case "podium-ende": await PodiumEndeAsync(l, dienste); break;
            case "podium-schluss": await PodiumSchlussAsync(dienste); break;
            case "werkzeug": await WerkzeugAsync(l, dienste); break;
            case "zeugnis-entwurf": await ZeugnisEntwurfAsync(l); break;
            case "geraete": await GeraeteAsync(l); break;
            case "zeugnis-fertig": await ZeugnisFertigAsync(l); break;
            case "zeugnis-frei": await ZeugnisFreiAsync(l); break;
            default: return "unbekannter Tag";
        }

        await l.AlsAsync(Schulleitung, async sp =>
        {
            sp.GetRequiredService<Vorgaenge>().Neu("Schulwoche: " + tag);
            await sp.GetRequiredService<Datenbank>().SaveChangesAsync();
        });
        return log.ToString();
    }

    private static readonly string[] Vornamen = ["Lina", "Paul", "Emilia", "Finn", "Hanna", "Elias", "Mila", "Leon", "Ella", "Jonas", "Lea", "Luis", "Marie", "Henry",
        "Sophie", "Anton", "Frieda", "Theo", "Ida", "Karl", "Greta", "Oskar", "Nele", "Jakob", "Romy", "Mats", "Lotta", "Ben", "Clara", "Emil"];

    private static readonly string[] Nachnamen = ["Winter", "Sommer", "Brückner", "Falk", "Lindner", "Roth", "Beck", "Hahn", "Krüger", "Seidel", "Frank", "Arnold",
        "Kuhn", "Albrecht", "Pohl", "Engel", "Busch", "Kraft", "Haas", "Franke"];

    /// <summary>Vor der Woche: Anmeldung der Erstklässler für 2027/28, Schuljahreswechsel im Trockenlauf, Stundenplaner.</summary>
    private static async Task PrologAsync(Lauf l)
    {
        await l.SchrittAsync("Schulanmeldung 2027/28", () => l.AlsAsync(Sekretariat, async sp =>
        {
            var d = sp.GetRequiredService<AufnahmeDienst>();
            await d.VerfahrenAsync();
            for (var i = 0; i < 28; i++)
            {
                var nach = Nachnamen[(i * 7) % Nachnamen.Length];
                await d.AnmeldenAsync(new Anmeldedaten(Vornamen[i], nach, new DateOnly(2021, 1, 10).AddDays(i * 11), i % 2 == 0 ? Geschlecht.Weiblich : Geschlecht.Maennlich,
                    $"Am Lindenhof {i + 2}", "Lindenbrück", [($"{(i % 2 == 0 ? "Sabine" : "Markus")}", nach, Sorgeart.GemeinsamesSorgerecht)],
                    i % 4 == 0 ? [$"{Vornamen[(i + 1) % Vornamen.Length]} {Nachnamen[((i + 1) * 7) % Nachnamen.Length]}"] : [], i % 3 == 0 ? "KR" : "ER", i % 2 == 1));
            }

            // Geschwisterkind: Katharina Vogt meldet ihr drittes Kind an
            await d.AnmeldenAsync(new Anmeldedaten("Clara", "Vogt", new DateOnly(2021, 5, 5), Geschlecht.Weiblich, "Bergweg 9", "Lindenbrück",
                [("Katharina", "Vogt", Sorgeart.GemeinsamesSorgerecht)], [], "KR", false, Domain.Aufnahme.Anmeldekanal.Online));
        }));

        await l.SchrittAsync("Schuljahreswechsel: Vorschläge und Trockenlauf", () => l.AlsAsync(Schulleitung, async sp =>
        {
            var w = sp.GetRequiredService<WechselDienst>();
            await w.VorhabenAsync();
            await w.VorschlaegeAnlegenAsync();
            try { await w.KlassenbildungAsync(); } catch (FachlicherFehler) { }
            await w.TrockenlaufAsync();
        }));

        await l.SchrittAsync("Wünsche und Schulregeln für den Stundenplan", async () =>
        {
            Guid wunsch = Guid.Empty, regel = Guid.Empty;
            var hansen = await l.PersonAsync(Hansen);
            await l.AlsAsync(Hansen, async sp => wunsch = await sp.GetRequiredService<WunschDienst>().FormularAsync("FreierTag",
                new Dictionary<string, string> { ["person"] = hansen.ToString(), ["tage"] = "Fr" }, Domain.Planung.Haerte.Weich, Domain.Planung.Gewichtsstufe.Mittel));
            await l.AlsAsync(Lorenz, async sp => await sp.GetRequiredService<WunschDienst>().UebersetzenAsync(
                "Dienstags kann ich ab der 5. Stunde nicht, da habe ich die Fortbildungsgruppe. Und bitte nicht mehr als eine Springstunde am Tag."));
            await l.AlsAsync(Schulleitung, async sp => regel = await sp.GetRequiredService<WunschDienst>().FormularAsync("Doppelstunde",
                new Dictionary<string, string> { ["fach"] = "SP", ["anzahl"] = "1" }, Domain.Planung.Haerte.Weich, Domain.Planung.Gewichtsstufe.Hoch));
            await l.AlsAsync(Konrektor, async sp => await sp.GetRequiredService<WunschDienst>().EntscheidenAsync(wunsch, Domain.Planung.Regelstatus.Angenommen, null, null));
        });

        await l.SchrittAsync("Stundenplaner: Variante für den 30.11.", () => l.AlsAsync(Schulleitung, async sp =>
            await sp.GetRequiredService<StundenplanerDienst>().PlanenAsync(new DateOnly(2026, 11, 30), 1, 20)));
    }

    /// <summary>Montag: zwei Krankmeldungen, Vertretung, Klassenbuch, Elternbrief zum Elternabend, Lern-Apps und Unterrichtsprofil.</summary>
    private static async Task MontagAsync(Lauf l)
    {
        var heute = new DateOnly(2026, 11, 23);
        var klasse2b = await l.KlasseAsync("2b");
        var noah = await l.KindAsync(Sandra, "Noah");
        await l.SchrittAsync("Herr Hansen meldet sich krank", () => l.AlsAsync(Hansen, async sp =>
            await sp.GetRequiredService<VertretungDienst>().MeldenAsync(sp.GetRequiredService<Ausfuehrung>().Person, Domain.Vertretung.Abwesenheitsart.Krank, heute, heute.AddDays(1),
                null, null), Kanal.LehrkraefteApp));
        await l.SchrittAsync("Noah krank gemeldet", () => l.AlsAsync(Sandra, async sp =>
            await sp.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([noah], heute, heute.AddDays(1), null, "Fieber und Halsschmerzen"), Kanal.Elternportal));
        await l.SchrittAsync("Vertretungsvorschlag und Freigabe", () => l.AlsAsync(Konrektor, async sp =>
        {
            var v = sp.GetRequiredService<VertretungDienst>();
            var lauf = await v.VorschlagErzeugenAsync(heute);
            await v.FreigebenAsync(lauf.Wert);
        }));
        await l.SchrittAsync("Schul-Tablets für die 2b ausgegeben", () => l.AlsAsync(It, async sp =>
        {
            var g = sp.GetRequiredService<GeraeteDienst>();
            var kinder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, heute);
            var namen = await sp.GetRequiredService<Personenverzeichnis>().KurzAsync(kinder, heute);
            var i = 1;
            foreach (var kind in kinder.OrderBy(k => namen[k].Nachname).Take(6))
            {
                var auftrag = await g.EinrichtungscodeAsync($"Tablet 2b-{i++:00}", Domain.Geraete.Eigentumsmodell.Schulgeraet);
                using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var e = await g.EinrichtenAsync(new Einrichtungsanfrage(auftrag.Code, Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()),
                    Convert.ToBase64String(k.SignData(Encoding.UTF8.GetBytes(GeraeteDienst.Herausforderung(auftrag.Code)), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)),
                    $"SC-{4711 + i}", "15", "0.1.0"));
                await g.ZuordnenAsync(e.GeraetId, kind, heute);
            }
        }));
        await l.SchrittAsync("Lern-Apps mit Android-Paket", () => l.AlsAsync(It, async sp =>
        {
            var d = sp.GetRequiredService<LernappDienst>();
            var lesen = await d.AufnehmenAsync("Leseprofi (Beispiel)", "Lernverlag Nord (erfunden)", "https://leseprofi.example/", "org.beispiel.leseprofi");
            var rechnen = await d.AufnehmenAsync("Rechenfuchs (Beispiel)", "Lernverlag Nord (erfunden)", "https://rechenfuchs.example/", "org.beispiel.rechenfuchs");
            await d.FreigebenAsync(lesen, true, false, 1);
            await d.FreigebenAsync(rechnen, true, true, 2);
        }));
        await l.SchrittAsync("Lern-App für die 2b freigeschaltet, Unterrichtsprofil angelegt", () => l.AlsAsync(Lorenz, async sp =>
        {
            var apps = await sp.GetRequiredService<Application.Geraete.UnterrichtDienst>().AppsAsync();
            foreach (var a in apps)
            {
                await sp.GetRequiredService<LernappDienst>().FreischaltenAsync(a.Wert, klasse2b);
            }

            await sp.GetRequiredService<Application.Geraete.UnterrichtDienst>().ProfilAnlegenAsync("Lesen mit dem Leseprofi", [apps[0].Wert], apps[0].Wert, false);
            await sp.GetRequiredService<Application.Geraete.UnterrichtDienst>().ProfilAnlegenAsync("Freiarbeit Deutsch und Mathe", apps.Select(a => a.Wert).ToList(), null, false);
        }));
        await l.SchrittAsync("Elternbrief Elternabend", () => l.AlsAsync(Lorenz, async sp =>
        {
            var k = sp.GetRequiredService<KommunikationDienst>();
            var n = await k.EntwurfAsync("Einladung zum Elternabend am 3. Dezember",
                "Liebe Eltern der 2b,\n\nwir laden Sie herzlich zum Elternabend am Donnerstag, 3. Dezember, um 19:30 Uhr in den Klassenraum R106 ein. Themen: Lesen im zweiten Schuljahr, unser Ausflug in den Zoo, Wahl der Klassenpflegschaft.\n\nBitte geben Sie bis Montag kurz Bescheid, ob Sie kommen.\n\nViele Grüße\nKatrin Lorenz",
                [new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = klasse2b }], Wichtigkeit.Wichtig, Bestaetigungsregel.MindestensEinSorgeberechtigter, Bestaetigungsart.Gelesen,
                heute.AddDays(7), 2);
            await k.VersendenAsync(n);
        }));
    }

    /// <summary>Dienstag: Unfall auf dem Schulhof, Räumungsübung, Mangel an der Fluchttür, Abholung im Ganztag, Raumbuchung.</summary>
    private static async Task DienstagAsync(Lauf l)
    {
        var heute = new DateOnly(2026, 11, 24);
        var mia = await l.KindAsync(Julia, "Mia");
        var ben = await l.KindAsync(Katharina, "Ben");
        var klasse2b = await l.KlasseAsync("2b");
        await l.SchrittAsync("Unfall in der Pause (Ben)", () => l.AlsAsync(Brandt, async sp =>
            await sp.GetRequiredService<UnfallDienst>().ErsteHilfeAsync(new ErsteHilfe(ben, sp.GetRequiredService<Ausfuehrung>().Jetzt.AddMinutes(-20), "Schulhof, Klettergerüst",
                "Beim Klettern abgerutscht und auf den Arm gefallen", "Schwellung am linken Handgelenk", "gekühlt, Arm ruhiggestellt, Mutter angerufen", false, false, true))));
        await l.SchrittAsync("Ganztag: Oma holt Mia heute ab", () => l.AlsAsync(Julia, async sp =>
            await sp.GetRequiredService<GanztagDienst>().AusnahmeAsync(mia, heute, Domain.Ganztag.Ganztagsausnahmeart.AndererAbholer, new TimeOnly(15, 0), "Oma Ingrid"),
            Kanal.Elternportal));
        await l.SchrittAsync("Räumungsübung ausgelöst", () => l.AlsAsync(Schulleitung, async sp =>
            await sp.GetRequiredService<NotfallDienst>().AusloesenAsync(Lageart.Raeumung, uebung: true, "Übung (angekündigt im Kollegium)")));
        await l.SchrittAsync("Rückmeldungen vom Sammelplatz", async () =>
        {
            await l.AlsAsync(Lorenz, async sp =>
            {
                var d = sp.GetRequiredService<NotfallDienst>();
                var lage = await d.AktiveAsync() ?? throw new InvalidOperationException("keine Lage");
                await d.MeldenAsync(lage.Id, klasse2b, null, Lagestatus.Vollzaehlig, 22, 0, [], null);
            }, Kanal.LehrkraefteApp);
            await l.AlsAsync(Hausmeister, async sp =>
            {
                var d = sp.GetRequiredService<NotfallDienst>();
                var lage = await d.AktiveAsync() ?? throw new InvalidOperationException("keine Lage");
                await d.MeldenAsync(lage.Id, null, Domain.Notfall.Lagesondergruppe.Beschaeftigte, Lagestatus.Sicher, 3, 0, [], "Hausmeister, Sekretariat, OGS-Büro");
            });
        });
        await l.SchrittAsync("Mangel: Fluchttür klemmt", () => l.AlsAsync(Hausmeister, async sp =>
        {
            var raum = (await sp.GetRequiredService<RaumDienst>().BelegungAsync(heute)).First().RaumId;
            await sp.GetRequiredService<GebaeudeDienst>().MeldenAsync(raum, null, "Fluchttür Treppenhaus Nord klemmt", "Bei der Räumungsübung ließ sich die Tür nur mit Kraft öffnen.",
                Dringlichkeit.Sofort, null);
        }));
        await l.SchrittAsync("Schulbücher ausgeliehen", () => l.AlsAsync(Sekretariat, async sp =>
        {
            var a = sp.GetRequiredService<AusleiheDienst>();
            var titel = await a.TitelAsync("Lesebuch „Bunte Welt 2“ (erfunden)", Medienart.Schulbuch, null, 250, 6);
            var kinder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, heute);
            var codes = await a.CodesAsync(titel);
            for (var i = 0; i < 5; i++)
            {
                await a.AusleihenAsync(codes[i], kinder[i]);
            }

            var spiel = await a.TitelAsync("Tablet-Koffer Medienraum", Medienart.Medium, null, 1, 1);
            await a.AusleihenAsync((await a.CodesAsync(spiel))[0], await l.PersonAsync(Lorenz));
        }));
        await l.SchrittAsync("Eltern lesen den Elternbrief", async () =>
        {
            await l.AlsAsync(Julia, async sp =>
            {
                var k = sp.GetRequiredService<KommunikationDienst>();
                var n = (await k.PosteingangAsync()).First(x => x.Nachricht.Titel.StartsWith("Einladung zum Elternabend", StringComparison.Ordinal));
                await k.BestaetigenAsync(n.Nachricht.Id, mia, "gelesen");
            }, Kanal.Elternportal);
        });
        await l.SchrittAsync("Raum gebucht", () => l.AlsAsync(Lorenz, async sp =>
        {
            var frei = await sp.GetRequiredService<RaumDienst>().FreiAsync(heute.AddDays(2), 3, 4);
            await sp.GetRequiredService<RaumDienst>().BuchenAsync(frei.First().RaumId, null, heute.AddDays(2), 3, 4, "Lesekreis 2b");
        }));
    }

    /// <summary>Dienstag, 10:14 Uhr: alle zurück, Übung beendet (Bericht).</summary>
    private static async Task UebungEndeAsync(Lauf l) =>
        await l.SchrittAsync("Räumungsübung beendet (Bericht)", () => l.AlsAsync(Schulleitung, async sp =>
        {
            var d = sp.GetRequiredService<NotfallDienst>();
            if (await d.AktiveAsync() is { } lage)
            {
                await d.BeendenAsync(lage.Id);
            }
        }));

    /// <summary>Montag, 1. Stunde: Frau Lorenz erfasst die Anwesenheit und aktiviert das Unterrichtsprofil „Lesen“.</summary>
    private static async Task MontagStundeAsync(Lauf l)
    {
        var klasse2b = await l.KlasseAsync("2b");
        await l.SchrittAsync("Anwesenheit 1. Stunde", () => l.AlsAsync(Lorenz, async sp =>
        {
            var kb = sp.GetRequiredService<KlassenbuchDienst>();
            var s = await kb.JetztAsync() ?? throw new InvalidOperationException("keine Stunde");
            var heute = sp.GetRequiredService<Ausfuehrung>().Heute;

            await kb.ErfassenAsync(s.StundeninstanzId, heute, [], null);
            await kb.EintragAsync(s.StundeninstanzId, heute, "Lesen: Kapitel 3 „Der kleine Drache“", "Lesebuch S. 34–36", "Seite 37 lesen", heute.AddDays(1), null);
        }, Kanal.LehrkraefteApp));
        await l.SchrittAsync("Unterrichtsprofil aktiviert", () => l.AlsAsync(Lorenz, async sp =>
        {
            var u = sp.GetRequiredService<Application.Geraete.UnterrichtDienst>();
            var profil = (await u.ProfileAsync()).First(p => p.Bezeichnung.StartsWith("Lesen", StringComparison.Ordinal));
            await u.AktivierenAsync(klasse2b, profil.Id);
        }));
    }

    /// <summary>Mittwoch: Übung beendet, Lernzielkontrolle mit Nachteilsausgleich, Dateien, Ausflug in den Zoo mit Einsammlung.</summary>
    private static async Task MittwochAsync(Lauf l)
    {
        var heute = new DateOnly(2026, 11, 25);
        var klasse2b = await l.KlasseAsync("2b");
        var lorenz = await l.PersonAsync(Lorenz);
        await l.SchrittAsync("Lernzielkontrolle heute, Nachteilsausgleich", () => l.AlsAsync(Lorenz, async sp =>
        {
            var leistung = sp.GetRequiredService<LeistungDienst>();
            var faecher = await leistung.FaecherAsync(klasse2b, heute);
            var mathe = faecher.FirstOrDefault(f => f.Kuerzel == "M");
            await leistung.AnlegenAsync(klasse2b, mathe.Id == Guid.Empty ? faecher[0].Id : mathe.Id, heute, Domain.Leistung.Leistungsnachweisart.Lernzielkontrolle,
                "Lernzielkontrolle Einmaleins", 1);
            var kinder = await sp.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, heute);
            var namen = await sp.GetRequiredService<Personenverzeichnis>().KurzAsync(kinder, heute);
            var kind = kinder.OrderBy(k => namen[k].Nachname).Skip(3).First();
            await sp.GetRequiredService<FoerderDienst>().NachteilsausgleichAsync(kind, Domain.Foerderung.Nachteilsausgleichsart.Zeit, 25,
                "Mehr Zeit bei schriftlichen Arbeiten (Beschluss der Klassenkonferenz)", heute.AddDays(-30), new DateOnly(2027, 7, 31));
        }));
        await l.SchrittAsync("Dateien: Material für die 2b", () => l.AlsAsync(Lorenz, async sp =>
        {
            var d = sp.GetRequiredService<DateiDienst>();
            var wurzeln = await d.WurzelnAsync();
            var ordner = wurzeln.First(w => w.Art == Domain.Dateien.Ordnerart.Lerngruppe && w.Name == "2b").Id;
            var material = await d.UnterordnerAsync(ordner, "Material Einmaleins");
            await d.HochladenAsync(material, "Einmaleins-Übersicht.txt", Encoding.UTF8.GetBytes("1 × 1 bis 10 × 10 – Übersicht zum Üben (erfunden)"), "text/plain");
            await d.HochladenAsync(material, "Wochenplan KW 48.txt", Encoding.UTF8.GetBytes("Wochenplan Klasse 2b, KW 48 (erfunden)"), "text/plain");
            await d.HochladenAsync(material, "Wochenplan KW 48.txt", Encoding.UTF8.GetBytes("Wochenplan Klasse 2b, KW 48, korrigiert (erfunden)"), "text/plain");
            var privat = wurzeln.First(w => w.Art == Domain.Dateien.Ordnerart.Persoenlich).Id;
            await d.HochladenAsync(privat, "Elternabend Notizen.txt", Encoding.UTF8.GetBytes("Themen für den Elternabend (erfunden)"), "text/plain");
        }));
        await l.SchrittAsync("Ausflug in den Zoo geplant", () => l.AlsAsync(Lorenz, async sp =>
            await sp.GetRequiredService<VeranstaltungDienst>().PlanenAsync(new Veranstaltungsplan(klasse2b, Domain.Klassenbuch.Veranstaltungsart.Ausflug, "Zoo Lindenbrück",
                new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 2), "Zoo Lindenbrück", 8m, [lorenz],
                "Wir fahren mit dem Bus in den Zoo. Treffpunkt 8:00 Uhr am Schultor, Rückkehr 13:00 Uhr. Bitte Frühstück und Regenjacke mitgeben. Kosten: 8 € (Eintritt und Bus).", Oeffentlich: true))));
        await l.SchrittAsync("Ausflug genehmigt", () => l.AlsAsync(Schulleitung, async sp =>
        {
            var d = sp.GetRequiredService<VeranstaltungDienst>();
            var zoo = (await d.ListeAsync()).First(v => v.Bezeichnung == "Zoo Lindenbrück");
            await d.GenehmigenAsync(zoo.Id);
        }));
        await l.SchrittAsync("Einsammlung 8 € gestartet", () => l.AlsAsync(Lorenz, async sp =>
        {
            var f = sp.GetRequiredService<FinanzDienst>();
            var vorschau = await f.VorschauAsync(klasse2b, 8m, 50, []);
            var befreit = vorschau.Skip(5).Take(1).Select(p => p.KindId).ToList();
            var id = await f.AnlegenAsync(klasse2b, "Zoo Lindenbrück", 8m, 50, heute.AddDays(5), befreit);
            await f.StartenAsync(id);
            foreach (var p in vorschau.Where(p => !befreit.Contains(p.KindId)).Take(9))
            {
                await f.ZahlungAsync(id, p.KindId, p.Betrag, Domain.Finanzen.Zahlungsart.Bar, $"Q-{p.Kind[..1]}{p.KindId.ToString()[..4]}");
            }
        }));
    }

    /// <summary>Donnerstag: Elternsprechtag, Pflegschaftswahl, Beurlaubung, Fortbildung, Kassenbuch und Auslage.</summary>
    private static async Task DonnerstagAsync(Lauf l)
    {
        var heute = new DateOnly(2026, 11, 26);
        var klasse2b = await l.KlasseAsync("2b");
        var mia = await l.KindAsync(Julia, "Mia");
        var lorenz = await l.PersonAsync(Lorenz);
        var julia = await l.PersonAsync(Julia);
        Guid sprechtag = Guid.Empty;
        await l.SchrittAsync("Elternsprechtag angelegt", () => l.AlsAsync(Schulleitung, async sp =>
            sprechtag = await sp.GetRequiredService<SprechtagDienst>().AnlegenAsync(new DateOnly(2026, 12, 10), new TimeOnly(15, 0), new TimeOnly(18, 0), 10, new DateOnly(2026, 12, 4))));
        await l.SchrittAsync("Wünsche der Eltern", () => l.AlsAsync(Julia, async sp =>
        {
            var d = sp.GetRequiredService<SprechtagDienst>();
            var auswahl = await d.LehrkraefteFuerKindAsync(sprechtag, mia);
            await d.WuenschenAsync(sprechtag, mia, lorenz, dringend: false);
            foreach (var x in auswahl.Where(a => a.PersonId != lorenz).Take(1))
            {
                await d.WuenschenAsync(sprechtag, mia, x.PersonId, false);
            }
        }, Kanal.Elternportal));
        await l.SchrittAsync("Klassenpflegschaft gewählt", () => l.AlsAsync(Lorenz, async sp =>
        {
            var m = sp.GetRequiredService<MitwirkungDienst>();
            var berechtigte = await m.BerechtigteAsync(klasse2b);
            var andere = berechtigte.First(b => b.PersonId != julia && b.PersonId != (berechtigte.FirstOrDefault(x => x.Name.Contains("Krause"))?.PersonId ?? Guid.Empty)).PersonId;
            await m.WahlErfassenAsync(klasse2b, Domain.Mitwirkung.Amt.Vorsitz, heute, 21, 1, [new(julia, 13, true), new(andere, 7, true)]);
        }));
        await l.SchrittAsync("Beurlaubung beantragt", () => l.AlsAsync(Julia, async sp =>
            await sp.GetRequiredService<KommunikationDienst>().BeurlaubungBeantragenAsync(mia, new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 18), "Familienfeier",
                "Hochzeit der Tante in Hamburg, Abfahrt am frühen Morgen."), Kanal.Elternportal));
        await l.SchrittAsync("Fortbildung beantragt", () => l.AlsAsync(Lorenz, async sp =>
            await sp.GetRequiredService<PersonalDienst>().FortbildungBeantragenAsync("Lesen lernen mit digitalen Medien", "Kompetenzteam Lindenbrück (erfunden)",
                new DateOnly(2027, 1, 20), new DateOnly(2027, 1, 20), 0m)));
        await l.SchrittAsync("Klassenkasse und Auslage", () => l.AlsAsync(Lorenz, async sp =>
        {
            var f = sp.GetRequiredService<FinanzDienst>();
            var kasse = await f.KassenbuchAsync("Klassenkasse 2b", klasse2b);
            await f.BuchenAsync(kasse, heute.AddDays(-20), 115m, "Einzahlungen Elternabend September", null);
            await f.BuchenAsync(kasse, heute.AddDays(-6), -18.40m, "Bastelmaterial Laternen", "B-2026-031");
            await f.BuchenAsync(kasse, heute, -62m, "Adventskalender für die Klasse", "B-2026-034");
            await f.AuslageEinreichenAsync(heute.AddDays(-2), 23.90m, "Papierladen am Markt (erfunden)", "Plakate und Stifte für das Lesefest", "Fachschaft Deutsch",
                Encoding.UTF8.GetBytes("%PDF-1.4 Beleg (erfunden)"), "application/pdf");
        }));
        await l.SchrittAsync("Sprechtag geplant und veröffentlicht", () => l.AlsAsync(Schulleitung, async sp =>
        {
            var d = sp.GetRequiredService<SprechtagDienst>();
            await d.PlanenAsync(sprechtag);
            await d.VeroeffentlichenAsync(sprechtag);
        }));
    }

    /// <summary>Donnerstag, 3. Stunde: Frau Lorenz startet Podium für die 2b mit Konto; 21 Kinder sind dabei, drei fehlen (krank, ohne Gerät).</summary>
    private static async Task PodiumStartAsync(Lauf l, IServiceProvider dienste)
    {
        var klasse2b = await l.KlasseAsync("2b");
        await l.SchrittAsync("Podium-Runde für die 2b gestartet", () => l.AlsAsync(Lorenz, async sp =>
        {
            var d = sp.GetRequiredService<QuizDienst>();
            var quiz = (await d.QuizzeAsync()).First(q => q.Titel == Ergaenzungen.Einmaleins.Titel).Id;
            var start = await d.StartenAsync(quiz, klasse2b, Domain.Podium.Quizteilnahmeart.MitKonto);
            var basis = dienste.GetRequiredService<IConfiguration>()["OeffentlicheAdresse"] ?? "http://localhost:5300/";
            var spiel = PodiumRunde.Starten(dienste.GetRequiredService<Podium.GameManager>(), start, basis, 3);
            await d.TabletsOeffnenAsync(start.RundeId, spiel.JoinUrl);
        }));
    }

    /// <summary>Erste Frage läuft, fast alle haben geantwortet (Leinwand zeigt den Stand).</summary>
    private static async Task PodiumFrageAsync(IServiceProvider dienste)
    {
        var spiele = dienste.GetRequiredService<Podium.GameManager>();
        if (PodiumRunde.Letzte is not { } g)
        {
            return;
        }

        await spiele.NextAsync(g);
        await Task.Delay(Podium.GameManager.IntroMs + 600);
        await PodiumRunde.AntwortenAsync(spiele, g, 4);
    }

    /// <summary>Runde bis zur Siegerehrung spielen.</summary>
    private static async Task PodiumEndeAsync(Lauf l, IServiceProvider dienste)
    {
        var spiele = dienste.GetRequiredService<Podium.GameManager>();
        if (PodiumRunde.Letzte is not { } g)
        {
            return;
        }

        await l.SchrittAsync("Podium-Runde durchgespielt", async () =>
        {
            await PodiumRunde.DurchspielenAsync(spiele, g, Podium.Phase.Podium);
        });
    }

    /// <summary>Nach der Siegerehrung: Ende, Ergebnis gespeichert; die Auswertung sieht Frau Lorenz unter „Podium (Quiz)“.</summary>
    private static async Task PodiumSchlussAsync(IServiceProvider dienste)
    {
        if (PodiumRunde.Letzte is { } g)
        {
            await PodiumRunde.DurchspielenAsync(dienste.GetRequiredService<Podium.GameManager>(), g, Podium.Phase.Final);
            await Task.Delay(1500);
        }
    }

    /// <summary>Werkzeuge: Die Schule nimmt GeoGebra, H5P und die Zeichenfläche in den Katalog auf; Frau Lorenz setzt die Zeichenfläche in der 2b ein.</summary>
    private static async Task WerkzeugAsync(Lauf l, IServiceProvider dienste)
    {
        var klasse2b = await l.KlasseAsync("2b");
        Guid zeichnen = Guid.Empty;
        await l.SchrittAsync("Werkzeuge im Katalog", () => l.AlsAsync(It, async sp =>
        {
            var d = sp.GetRequiredService<LernappDienst>();
            foreach (var (name, art) in new[] { ("GeoGebra", Domain.Lernen.Einbindung.GeoGebra), ("H5P-Übungen", Domain.Lernen.Einbindung.H5P),
                         ("Zeichenfläche", Domain.Lernen.Einbindung.Excalidraw) })
            {
                var id = await d.AufnehmenAsync(name, "gehostet in SchulPerfekt", "https://lindenhof.example/werkzeuge/");
                await d.EinbindenAsync(id, art);
                await d.FreigebenAsync(id, false, false, 1);
                if (art == Domain.Lernen.Einbindung.Excalidraw)
                {
                    zeichnen = id;
                }
            }
        }));
        Guid einsatz = Guid.Empty;
        await l.SchrittAsync("Zeichenfläche in der 2b eingesetzt", () => l.AlsAsync(Lorenz, async sp =>
            einsatz = await sp.GetRequiredService<WerkzeugDienst>().EinsetzenAsync(zeichnen, klasse2b, "Mein Weg zur Schule",
                "Zeichne deinen Schulweg: Wo wohnst du, wo ist die Schule, was siehst du unterwegs?", ("schulweg.excalidraw", Ergaenzungen.Schulwegvorlage))));
        LetzterWerkzeugeinsatz = einsatz;
        await l.SchrittAsync("Zwei Kinder speichern ihre Zeichnung", async () =>
        {
            await using var scope = dienste.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<Datenbank>();
            var kinder = await scope.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, DateOnly.FromDateTime(Schulzeit.Lokal(scope.ServiceProvider.GetRequiredService<TimeProvider>().GetUtcNow())));
            foreach (var kind in kinder.Take(2))
            {
                await using var s = dienste.CreateAsyncScope();
                var a = s.ServiceProvider.GetRequiredService<Ausfuehrung>();
                (a.PersonId, a.SchuleId) = (kind, (await Sicherheit.AnmeldeEndpunkte.SchuleAsync(db, kind, a.Heute)).SchuleId);
                await s.ServiceProvider.GetRequiredService<WerkzeugDienst>().SpeichernAsync(einsatz, Ergaenzungen.Schulwegvorlage, "application/json");
            }
        });
    }

    /// <summary>
    /// Vor der Woche (Sommerferien): Herr Martens setzt die 120 Koffer-Tablets in einem Auftrag zurück (die Schulleitung gibt frei, Vier-Augen-Prinzip)
    /// und nimmt eine Lieferung von 48 neuen Tablets auf, die sich mit einem QR-Code selbst einrichten (FA-1530, FA-1532). Schlüssel erfunden.
    /// </summary>
    private static async Task GeraeteAsync(Lauf l)
    {
        Guid auftrag = Guid.Empty, lieferung = Guid.Empty;
        await l.SchrittAsync("120 Koffer-Tablets zurücksetzen (Massenaktion)", () => l.AlsAsync(It, async sp =>
        {
            var d = sp.GetRequiredService<GeraeteMassenDienst>();
            var filter = new Geraetefilter(Modell: "Schultablet 10 Zoll (erfunden)");
            var v = await d.VorschauAsync(Domain.Geraete.Massenaktion.Zuruecksetzen, filter);
            auftrag = await d.AnlegenAsync(Domain.Geraete.Massenaktion.Zuruecksetzen, filter, v.Moeglich);
        }));
        await l.SchrittAsync("Schulleitung gibt die Massenaktion frei", () => l.AlsAsync(Schulleitung, async sp =>
            await sp.GetRequiredService<GeraeteMassenDienst>().FreigebenAsync(auftrag, true)));
        await l.SchrittAsync("Lieferung von 48 Tablets aufgenommen", () => l.AlsAsync(It, async sp =>
        {
            var d = sp.GetRequiredService<GeraeteMassenDienst>();
            var koffer = await d.KofferAnlegenAsync("Koffer 6 – Neu 2026/27");
            var zeilen = string.Join('\n', Enumerable.Range(1, 48).Select(i => $"R9NEU{4710 + i}"));
            (lieferung, _) = await d.LieferungAsync("LS-2026-0815", "Schultablet 11 Zoll (erfunden)", Domain.Geraete.Plattform.Android, Domain.Geraete.Eigentumsmodell.Schulgeraet,
                koffer, null, zeilen);
        }));
        await l.SchrittAsync("Die neuen Tablets richten sich mit einem QR-Code selbst ein", async () =>
        {
            Einrichtungsauftrag code = null!;
            await l.AlsAsync(It, async sp => code = await sp.GetRequiredService<GeraeteDienst>().LieferungscodeAsync(lieferung));
            for (var i = 1; i <= 40; i++)
            {
                await l.AlsAsync(It, async sp =>
                {
                    using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                    await sp.GetRequiredService<GeraeteDienst>().EinrichtenAsync(new Einrichtungsanfrage(code.Code, Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()),
                        Convert.ToBase64String(k.SignData(Encoding.UTF8.GetBytes(GeraeteDienst.Herausforderung(code.Code)), HashAlgorithmName.SHA256,
                            DSASignatureFormat.Rfc3279DerSequence)), $"R9NEU{4710 + i}", "15", "0.1.0"));
                });
            }
        });
    }

    /// <summary>Freitag, 13:00: Frau Vogel bereitet die Halbjahreszeugnisse der 4d vor (Noten mit begründeter Empfehlung); Herr Hansen trägt Englisch ein.</summary>
    private static async Task ZeugnisEntwurfAsync(Lauf l)
    {
        var heute = new DateOnly(2026, 11, 27);
        var klasse = await l.KlasseAsync("4d");
        await l.SchrittAsync("Zeugnisse der 4d vorbereitet", () => l.AlsAsync(Vogel, async sp => await sp.GetRequiredService<ZeugnisDienst>().VorbereitenAsync(klasse, heute)));
        await l.SchrittAsync("Herr Hansen trägt Englisch ein", () => l.AlsAsync(Hansen, async sp =>
        {
            var z = sp.GetRequiredService<ZeugnisDienst>();
            var i = 0;
            foreach (var zeile in await z.UebersichtAsync(klasse, heute))
            {
                var a = await z.AnsichtAsync(zeile.ZeugnisId);
                var e = a.Abschnitte.Single(x => x.Abschnitt == Domain.Leistung.Zeugnisabschnitt.Fach && x.Titel == "Englisch");
                await z.SetzenAsync(zeile.ZeugnisId, e.Abschnitt, e.FachId, e.Vorschlag ?? Note(i++), "");
            }
        }));
    }

    /// <summary>Freitag, 14:00: Frau Vogel übernimmt Vorschläge aus Notenbuch und Kompetenzraster, schreibt die Empfehlung und meldet „fertig zur Konferenz“.</summary>
    private static async Task ZeugnisFertigAsync(Lauf l)
    {
        var heute = new DateOnly(2026, 11, 27);
        var klasse = await l.KlasseAsync("4d");
        await l.SchrittAsync("Zeugnisse der 4d fertig zur Konferenz", () => l.AlsAsync(Vogel, async sp =>
        {
            var z = sp.GetRequiredService<ZeugnisDienst>();
            var i = 0;
            foreach (var zeile in await z.UebersichtAsync(klasse, heute))
            {
                var a = await z.AnsichtAsync(zeile.ZeugnisId);
                var vorname = a.Name.Split(' ')[0];
                var noten = new List<int>();
                foreach (var x in a.Abschnitte)
                {
                    switch (x.Abschnitt)
                    {
                        case Domain.Leistung.Zeugnisabschnitt.Fach when x.Note is null:
                            var note = x.Vorschlag ?? Note(i++);
                            noten.Add(note);
                            await z.SetzenAsync(zeile.ZeugnisId, x.Abschnitt, x.FachId, note, x.Text);
                            break;
                        case Domain.Leistung.Zeugnisabschnitt.Fach:
                            noten.Add(x.Note!.Value);
                            break;
                        case Domain.Leistung.Zeugnisabschnitt.Arbeitsverhalten or Domain.Leistung.Zeugnisabschnitt.Sozialverhalten when string.IsNullOrWhiteSpace(x.Text):
                            await z.SetzenAsync(zeile.ZeugnisId, x.Abschnitt, null, null, x.Textvorschlag ?? (x.Abschnitt == Domain.Leistung.Zeugnisabschnitt.Arbeitsverhalten
                                ? $"{vorname} arbeitet zuverlässig und meist selbstständig."
                                : $"{vorname} geht freundlich und hilfsbereit mit anderen um."));
                            break;
                        case Domain.Leistung.Zeugnisabschnitt.Empfehlung when string.IsNullOrWhiteSpace(x.Text):
                            var schnitt = noten.Count == 0 ? 3 : noten.Average();
                            await z.SetzenAsync(zeile.ZeugnisId, x.Abschnitt, null, null, schnitt <= 2.0
                                ? $"{vorname} lernt schnell, arbeitet ausdauernd und denkt selbstständig weiter. Wir empfehlen das Gymnasium oder die Gesamtschule."
                                : schnitt <= 2.8
                                    ? $"{vorname} arbeitet sorgfältig und braucht bei neuen Aufgaben gelegentlich Unterstützung. Wir empfehlen die Realschule oder die Gesamtschule."
                                    : $"{vorname} lernt in kleinen Schritten gut und profitiert von klarer Anleitung. Wir empfehlen die Gesamtschule oder die Sekundarschule.");
                            break;
                    }
                }

                await z.FertigAsync(zeile.ZeugnisId);
            }
        }));
    }

    /// <summary>Freitag, 15:00: Die Schulleitung gibt die fertigen Zeugnisse frei; sie werden als ausgegeben vermerkt und erscheinen in der Eltern-App.</summary>
    private static async Task ZeugnisFreiAsync(Lauf l)
    {
        var heute = new DateOnly(2026, 11, 27);
        var klasse = await l.KlasseAsync("4d");
        await l.SchrittAsync("Zeugnisse der 4d freigegeben und ausgegeben", () => l.AlsAsync(Schulleitung, async sp =>
        {
            var z = sp.GetRequiredService<ZeugnisDienst>();
            await z.FreigebenAsync(klasse, heute);
            await z.AusgebenAsync(klasse, heute);
        }));
    }

    /// <summary>Gleichmäßig verteilte Noten (erfunden), wenn das Notenbuch keinen Vorschlag hat.</summary>
    private static int Note(int i) => new[] { 2, 1, 3, 2, 2, 3, 1, 2, 4, 3, 2, 2 }[i % 12];

    /// <summary>Zuletzt eingesetztes Werkzeug der Vorführung (für die Entwicklungs-Umleitung).</summary>
    public static Guid LetzterWerkzeugeinsatz { get; private set; }

    /// <summary>Freitag: Träger vergibt den Auftrag für die Fluchttür, Meldung an die Schulaufsicht, Fortbildung genehmigt, Klassenbuch abgezeichnet.</summary>
    private static async Task FreitagAsync(Lauf l)
    {
        await l.SchrittAsync("Mangel an den Träger weitergegeben", () => l.AlsAsync(Hausmeister, async sp =>
        {
            var g = sp.GetRequiredService<GebaeudeDienst>();
            var m = (await g.MaengelAsync()).First(x => x.Titel.StartsWith("Fluchttür", StringComparison.Ordinal));
            await g.StatusAsync(m.Id, Mangelstatus.Weitergegeben, "Schulverwaltungsamt, Ticket 2026-4711 (erfunden)");
        }));
        await l.SchrittAsync("Träger vergibt den Auftrag", () => l.AlsAsync(Traeger, async sp =>
        {
            var t = sp.GetRequiredService<TraegerDienst>();
            var m = (await t.MaengelAsync()).First(x => x.Titel.StartsWith("Fluchttür", StringComparison.Ordinal));
            await t.MangelStatusAsync(m.SchuleId, m.MangelId, Mangelstatus.InArbeit, "Schlosserei beauftragt, Termin Montag 7 Uhr (erfunden)");
        }));
        await l.SchrittAsync("Meldung an die Schulaufsicht", () => l.AlsAsync(Schulleitung, async sp =>
            await sp.GetRequiredService<AufsichtDienst>().MeldenAsync(Meldungsart.BesonderesVorkommnis, "Räumungsübung am 24.11.: Fluchttür klemmte",
                "Bei der angekündigten Räumungsübung am Dienstag waren nach 6 Minuten alle Klassen vollzählig am Sammelplatz. Die Fluchttür im Treppenhaus Nord ließ sich nur schwer öffnen; der Schulträger hat den Auftrag vergeben. Verletzt wurde niemand.")));
        await l.SchrittAsync("Fortbildung genehmigt", () => l.AlsAsync(Schulleitung, async sp =>
        {
            var p = sp.GetRequiredService<PersonalDienst>();
            var antrag = (await p.FortbildungenAsync(false)).First();
            await p.FortbildungEntscheidenAsync(antrag.Id, true, null);
        }));
    }
}
