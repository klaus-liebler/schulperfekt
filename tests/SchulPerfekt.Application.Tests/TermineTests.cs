using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Lernen;
using SchulPerfekt.Application.Mitwirkung;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Termine;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Mitwirkung;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Fahrplan I9: Ausflug mit Genehmigung und Absage, Elternsprechtag, Wahl der Klassenpflegschaft, Statistik, Lern-Apps.</summary>
[Collection("Termine")]
public sealed class TermineTests(TermineUmgebung umgebung)
{
    private static readonly DateOnly Montag = new(2026, 11, 23);

    private Guid Klasse2b => umgebung.Demo.Klassen["2b"];

    private async Task<Guid> PersonAsync(string konto)
    {
        await using var s = umgebung.Als(konto);
        return s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Kern.Ausfuehrung>().Person;
    }

    [Fact]
    public async Task Ausflug_geplant_genehmigt_Elternbrief_Begleitung_abwesend_Absage_beendet_Teilnahme()
    {
        var mia = umgebung.Demo.Personen["mia"];
        var ausflug = new DateOnly(2026, 12, 2);
        var lorenz = await PersonAsync("lehrkraft-lor");
        Guid id;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<VeranstaltungDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.PlanenAsync(new Veranstaltungsplan(Klasse2b, Veranstaltungsart.Ausflug, "Zoo", ausflug, ausflug, "Zoo Lindenbrück", 8m,
                [lorenz], "")))).Grundcode.ShouldBe("ELTERNBRIEF_FEHLT");
            (id, _) = await d.PlanenAsync(new Veranstaltungsplan(Klasse2b, Veranstaltungsart.Ausflug, "Zoo", ausflug, ausflug, "Zoo Lindenbrück", 8m, [lorenz],
                "Wir fahren mit dem Bus in den Zoo. Treffpunkt 8:00 Uhr am Schultor, Rückkehr 13:00 Uhr. Bitte Frühstück und Regenjacke mitgeben."));
            var a = await d.AnsichtAsync(id);
            a.Genehmigt.ShouldBeFalse();
            a.Rueckmeldungen.Count.ShouldBeGreaterThan(15);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.GenehmigenAsync(id))).Grundcode.ShouldBe("KEIN_RECHT", "genehmigen darf die Schulleitung");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            (await s.ServiceProvider.GetRequiredService<VeranstaltungDienst>().GenehmigenAsync(id)).Meldung.ShouldContain("1 Begleitpersonen");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var ver = await db.Q<SchulischeVeranstaltung>().SingleAsync(v => v.Id == id);
            (await db.Q<Nachricht>().SingleAsync(n => n.Id == ver.NachrichtId)).Versandzeitpunkt.ShouldNotBeNull("Elternbrief erst mit der Genehmigung verschickt");
            (await db.Q<Abwesenheit>().Where(x => x.PersonId == lorenz).Join(db.Gueltig<Abwesenheitszeitraum>(ausflug), x => x.Id, z => z.AbwesenheitId, (x, z) => z.Art)
                .ToListAsync()).ShouldContain(Abwesenheitsart.Fahrt, "Begleitung wirkt auf die Vertretungsplanung");
        }

        // Mutter sagt ab → Mia nimmt nicht teil und wird im Unterricht erwartet
        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var nachricht = (await db.Q<SchulischeVeranstaltung>().SingleAsync(v => v.Id == id)).NachrichtId!.Value;
            await s.ServiceProvider.GetRequiredService<KommunikationDienst>().BestaetigenAsync(nachricht, mia, "absage");
        }

        await umgebung.HintergrundAsync();
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var a = await s.ServiceProvider.GetRequiredService<VeranstaltungDienst>().AnsichtAsync(id);
            a.Absagen.ShouldBe(1);
            a.Rueckmeldungen.Single(r => r.KindId == mia).Status.ShouldBe("Absage");
            var andere = a.Rueckmeldungen.First(r => r.KindId != mia).KindId;
            var e = await s.ServiceProvider.GetRequiredService<KlassenbuchDienst>().ErklaerungenAsync([mia, andere], ausflug, 1);
            e[mia].ShouldBeEmpty("abgesagt: keine Erklärung, Mia wird im Unterricht erwartet");
            e[andere].ShouldContain(x => x.Text == "Zoo");
        }
    }

    [Fact]
    public async Task Elternsprechtag_Wuensche_nur_bei_eigenen_Lehrkraeften_Planung_ohne_Doppelbelegung_Veroeffentlichung()
    {
        var mia = umgebung.Demo.Personen["mia"];
        var lorenz = await PersonAsync("lehrkraft-lor");
        var hansen = await PersonAsync("lehrkraft-han");
        Guid tag;
        await using (var s = umgebung.Als("schulleitung"))
        {
            tag = await s.ServiceProvider.GetRequiredService<SprechtagDienst>().AnlegenAsync(new DateOnly(2026, 12, 10), new TimeOnly(15, 0), new TimeOnly(18, 0), 10,
                new DateOnly(2026, 12, 4));
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var d = s.ServiceProvider.GetRequiredService<SprechtagDienst>();
            var auswahl = await d.LehrkraefteFuerKindAsync(tag, mia);
            auswahl.ShouldContain(l => l.PersonId == lorenz);
            await d.WuenschenAsync(tag, mia, lorenz, dringend: true);
            var fremd = await PersonAsync("lehrkraft-som");
            if (auswahl.All(l => l.PersonId != fremd))
            {
                (await Should.ThrowAsync<FachlicherFehler>(() => d.WuenschenAsync(tag, mia, fremd, false))).Grundcode.ShouldBe("NICHT_LEHRKRAFT_DES_KINDES");
            }
        }

        // weitere Familien der 2b wünschen Lorenz und, falls sie die Klasse unterrichtet, die Englischlehrkraft
        var eltern = umgebung.Demo.Konten.Keys.Where(k => k.StartsWith("eltern-", StringComparison.Ordinal)).ToList();
        var anzahl = 0;
        var kinder = new HashSet<Guid>();
        foreach (var konto in eltern)
        {
            var kind = Guid.ParseExact(konto.Substring(7, 32), "N");
            if (!kinder.Add(kind))
            {
                continue; // zweites Elternteil desselben Kindes
            }

            await using var s = umgebung.Als(konto, kanal: Kanal.Elternportal);
            var d = s.ServiceProvider.GetRequiredService<SprechtagDienst>();
            var auswahl = await d.LehrkraefteFuerKindAsync(tag, kind);
            if (auswahl.All(l => l.PersonId != lorenz) || anzahl >= 12)
            {
                continue;
            }

            await d.WuenschenAsync(tag, kind, lorenz, false);
            if (auswahl.Any(l => l.PersonId == hansen))
            {
                await d.WuenschenAsync(tag, kind, hansen, false);
            }

            anzahl++;
        }

        anzahl.ShouldBeGreaterThan(5);
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<SprechtagDienst>();
            var stand = await d.PlanenAsync(tag);
            stand.Termine.ShouldAllBe(t => t.Beginn != null);
            stand.Termine.GroupBy(t => (t.Lehrkraft, t.Beginn)).ShouldAllBe(g => g.Count() == 1);
            stand.Termine.Where(t => t.Kind.StartsWith("Mia")).ShouldAllBe(t => t.Beginn == new TimeOnly(15, 0), "dringend zuerst");
            await d.VeroeffentlichenAsync(tag);
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            (await s.ServiceProvider.GetRequiredService<SprechtagDienst>().MeineTermineAsync(tag, [mia])).ShouldHaveSingleItem().Beginn.ShouldBe(new TimeOnly(15, 0));
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await s.ServiceProvider.GetRequiredService<SprechtagDienst>().MeineTermineAsync(tag, null)).Count.ShouldBe(anzahl + 1);
        }
    }

    [Fact]
    public async Task Wahl_der_Klassenpflegschaft_Mehrheit_Stichwahl_und_Vorsitz_schreibt_an_die_Klasse()
    {
        var julia = await PersonAsync("mutter-mia");
        Guid andere;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var m = s.ServiceProvider.GetRequiredService<MitwirkungDienst>();
            var berechtigte = await m.BerechtigteAsync(Klasse2b);
            berechtigte.ShouldContain(b => b.PersonId == julia);
            andere = berechtigte.First(b => b.PersonId != julia && b.PersonId != umgebung.Demo.Personen["vater-mia"]).PersonId;
            (await Should.ThrowAsync<FachlicherFehler>(() => m.WahlErfassenAsync(Klasse2b, Amt.Vorsitz, Montag, 20, 0, [new Stimmen(julia, 10, true), new Stimmen(andere, 10, true)])))
                .Grundcode.ShouldBe("STICHWAHL");
            (await Should.ThrowAsync<FachlicherFehler>(() => m.WahlErfassenAsync(Klasse2b, Amt.Vorsitz, Montag, 20, 5, [new Stimmen(julia, 12, true), new Stimmen(andere, 8, true)])))
                .Grundcode.ShouldBe("STIMMEN_UNSTIMMIG");
            (await m.WahlErfassenAsync(Klasse2b, Amt.Vorsitz, Montag, 20, 0, [new Stimmen(julia, 12, true), new Stimmen(andere, 8, true)])).Meldung.ShouldStartWith("Julia Berger ist gewählt");
            (await m.AemterAsync(Klasse2b)).ShouldHaveSingleItem().Name.ShouldBe("Julia Berger");

            // direkt zuweisen ohne Wahl im System (Akklamation, Klaus 24.11.2026)
            (await m.DirektZuweisenAsync(Klasse2b, Amt.Stellvertretung, andere, Montag, "Elternabend")).Meldung.ShouldContain("per Akklamation");
            var stv = (await m.AemterAsync(Klasse2b)).Single(a => a.Amt == Amt.Stellvertretung);
            stv.Akklamation.ShouldBeTrue();
            stv.Protokoll.ShouldNotBeNull();

            // Wahl nur erfassen, Ergebnis erst per Klick übernehmen
            (await m.WahlErfassenAsync(Klasse2b, Amt.Stellvertretung, Montag, 10, 0, [new Stimmen(julia, 7, true), new Stimmen(andere, 3, true)], default, false))
                .Meldung.ShouldStartWith("Ergebnis erfasst");
            (await m.AemterAsync(Klasse2b)).Single(a => a.Amt == Amt.Stellvertretung).Akklamation.ShouldBeTrue("noch nicht übernommen");
            var offen = (await m.OffeneWahlenAsync(Klasse2b)).ShouldHaveSingleItem();
            offen.Gewaehlt.ShouldBe("Julia Berger");
            await m.ErgebnisUebernehmenAsync(offen.Id);
            (await m.OffeneWahlenAsync(Klasse2b)).ShouldBeEmpty();
            (await Should.ThrowAsync<FachlicherFehler>(() => m.ErgebnisUebernehmenAsync(offen.Id))).Grundcode.ShouldBe("SCHON_UEBERNOMMEN");
            var neu = (await m.AemterAsync(Klasse2b)).Single(a => a.Amt == Amt.Stellvertretung);
            neu.Name.ShouldBe("Julia Berger");
            neu.Akklamation.ShouldBeFalse();
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var k = s.ServiceProvider.GetRequiredService<KommunikationDienst>();
            (await k.EntwurfAsync("Elternabend", "Liebe Eltern der 2b …", [new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = Klasse2b }], Wichtigkeit.Info,
                Bestaetigungsregel.Keine, Bestaetigungsart.Gelesen, null, null)).ShouldNotBe(Guid.Empty);
            (await Should.ThrowAsync<FachlicherFehler>(() => k.EntwurfAsync("x", "y", [new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = umgebung.Demo.Klassen["1a"] }],
                Wichtigkeit.Info, Bestaetigungsregel.Keine, Bestaetigungsart.Gelesen, null, null))).Grundcode.ShouldBe("KEIN_RECHT");
        }
    }

    [Fact]
    public async Task Statistik_Ausfall_und_Kontrollzahlen_mit_Plausibilitaet_Export_protokolliert()
    {
        await using (var s = umgebung.Als("schulleitung"))
        {
            var st = s.ServiceProvider.GetRequiredService<StatistikDienst>();
            var ausfall = await st.AusfallAsync(Montag, Montag.AddDays(4));
            ausfall[^1].Zeitraum.ShouldBe("gesamt");
            ausfall[^1].Geplant.ShouldBeGreaterThan(300);
            var amtlich = await st.AmtlichAsync(Montag);
            var schueler = await s.ServiceProvider.GetRequiredService<Datenbank>().Gueltig<Domain.Personen.Zugehoerigkeit>(Montag)
                .CountAsync(z => z.SchuleId == umgebung.Demo.SchuleId && z.Art == Domain.Personen.Zugehoerigkeitsart.Schueler);
            amtlich.Zeilen.Sum(z => z.Gesamt).ShouldBe(schueler);
            amtlich.Befunde.ShouldContain(b => b.Text.StartsWith("Masernschutz"), "Demodaten: etwa 5 % ohne Nachweis");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<StatistikDienst>().ExportAsync(Montag))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            (await s.ServiceProvider.GetRequiredService<StatistikDienst>().ExportAsync(Montag)).ShouldStartWith("Stichtag;Jahrgang");
            (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Protokolleintrag>().AnyAsync(p => p.Text.StartsWith("Export Kontrollzahlen"))).ShouldBeTrue();
        }
    }

    [Fact]
    public async Task Lernapp_nur_mit_Vertrag_und_ab_Jahrgang_Klassenliste_pseudonym_je_App()
    {
        Guid antolin, anton;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var l = s.ServiceProvider.GetRequiredService<LernappDienst>();
            antolin = await l.AufnehmenAsync("Antolin", "Westermann (Beispiel)", "https://antolin.example/");
            anton = await l.AufnehmenAsync("Anton", "solocode (Beispiel)", "https://anton.example/");
            await l.FreigebenAsync(antolin, auftragsverarbeitung: true, vornameErlaubt: false, abJahrgang: 2);
            await l.FreigebenAsync(anton, auftragsverarbeitung: false, vornameErlaubt: true, abJahrgang: 1);
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var l = s.ServiceProvider.GetRequiredService<LernappDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => l.FreischaltenAsync(anton, Klasse2b))).Grundcode.ShouldBe("KEIN_AV_VERTRAG");
            await l.FreischaltenAsync(antolin, Klasse2b);
            var csv = await l.KlassenlisteAsync(antolin, Klasse2b);
            csv.ShouldStartWith("Benutzername;Klasse");
            csv.ShouldNotContain("Mia", Case.Sensitive, "ohne Erlaubnis keine Vornamen");
            var zeilen = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
            zeilen.Count.ShouldBeGreaterThan(15);
            zeilen.Select(z => z.Split(';')[0]).Distinct().Count().ShouldBe(zeilen.Count);
            Pseudonym.Kurz(umgebung.Demo.Personen["mia"], antolin).ShouldNotBe(Pseudonym.Kurz(umgebung.Demo.Personen["mia"], anton), "je App ein anderes Pseudonym");
        }

        await using (var s = umgebung.Als("konrektor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<LernappDienst>().FreischaltenAsync(antolin, umgebung.Demo.Klassen["1a"])))
                .Grundcode.ShouldBe("ALTER");
        }
    }
}
