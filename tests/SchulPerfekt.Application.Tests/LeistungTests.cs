using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Foerderung;
using SchulPerfekt.Application.Leistung;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Fahrplan I8 (Modul 6 und 7): Leistungsnachweise mit Regeln, Notenbuch, Kompetenzraster, Zeugnisse bis zur Ausgabe, Förderpläne, Notizen.</summary>
[Collection("Leistung")]
public sealed class LeistungTests(LeistungUmgebung umgebung)
{
    private static readonly DateOnly Montag = new(2026, 11, 23);

    private async Task<string> KlassenleitungAsync(string klasse)
    {
        await using var s = umgebung.Dienste.CreateAsyncScope();
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        var person = await db.Gueltig<Klassenleitung>(Montag).Where(k => k.KlasseId == umgebung.Demo.Klassen[klasse]).Select(k => k.PersonId).FirstAsync();
        var konto = await db.Q<Konto>().Where(k => k.PersonId == person).Select(k => k.Id).SingleAsync();
        return umgebung.Demo.Konten.Single(k => k.Value == konto).Key;
    }

    private async Task<Guid> FachAsync(string kuerzel)
    {
        await using var s = umgebung.Dienste.CreateAsyncScope();
        return await s.ServiceProvider.GetRequiredService<Datenbank>().Gueltig<Fachangaben>(Montag).Where(f => f.Kuerzel == kuerzel).Select(f => f.FachId).FirstAsync();
    }

    [Fact]
    public async Task Klassenarbeiten_nach_Regel_Notenbuch_mit_Vorschlag_Korrektur_nur_mit_Grund()
    {
        var klasse = umgebung.Demo.Klassen["3a"];
        var deutsch = await FachAsync("D");
        await using var s = umgebung.Als(await KlassenleitungAsync("3a"));
        var l = s.ServiceProvider.GetRequiredService<LeistungDienst>();

        // Regeln: kein Unterricht am Samstag, höchstens eine Klassenarbeit am Tag, zwei in der Woche (Landesprofil ⚑)
        (await l.PruefenAsync(klasse, new DateOnly(2026, 11, 28), Leistungsnachweisart.Klassenarbeit)).Grundcode.ShouldBe("KEIN_UNTERRICHTSTAG");
        await l.AnlegenAsync(klasse, deutsch, new DateOnly(2026, 11, 30), Leistungsnachweisart.Klassenarbeit, "Aufsatz", 2);
        (await l.PruefenAsync(klasse, new DateOnly(2026, 11, 30), Leistungsnachweisart.Klassenarbeit)).Grundcode.ShouldBe("ZU_VIELE_AM_TAG");
        await l.AnlegenAsync(klasse, await FachAsync("M"), new DateOnly(2026, 12, 2), Leistungsnachweisart.Klassenarbeit, "Sachaufgaben", 2);
        (await Should.ThrowAsync<FachlicherFehler>(() => l.AnlegenAsync(klasse, deutsch, new DateOnly(2026, 12, 4), Leistungsnachweisart.Klassenarbeit, "Diktat", 2)))
            .Grundcode.ShouldBe("ZU_VIELE_IN_DER_WOCHE");
        (await l.PruefenAsync(klasse, new DateOnly(2026, 12, 4), Leistungsnachweisart.Test)).Erlaubt.ShouldBeTrue("Tests zählen nicht als Klassenarbeit");

        // Notenbuch aus den Demodaten: Vorschlag = gerundeter, gewichteter Schnitt
        var buch = await l.NotenbuchAsync(klasse, deutsch, Montag);
        buch.Halbjahr.ShouldBe(1);
        buch.Nachweise.Count.ShouldBeGreaterThanOrEqualTo(3);
        var z = buch.Zeilen.First(x => x.Schnitt is not null);
        z.Vorschlag.ShouldBe((int)Math.Round(z.Schnitt!.Value, MidpointRounding.AwayFromZero));
        LeistungDienst.Schnitt([(2, 0, 2), (3, 0, 2), (1, 0, 1)]).ShouldBe(2.2m);
        LeistungDienst.Schnitt([(2, -1, 1)]).ShouldBe(2.3m, "2− zählt 2,3");

        // eintragen, korrigieren nur mit Grund
        var aufsatz = (await l.NotenbuchAsync(klasse, deutsch, new DateOnly(2026, 11, 30))).Nachweise.Single(n => n.Titel == "Aufsatz");
        var kind = buch.Zeilen[0].PersonId;
        (await l.BewertenAsync(aufsatz.Id, [new Notenangabe(kind, 2, -1)])).ShouldBe(1);
        (await Should.ThrowAsync<FachlicherFehler>(() => l.BewertenAsync(aufsatz.Id, [new Notenangabe(kind, 3)]))).Grundcode.ShouldBe("GRUND_FEHLT");
        (await l.BewertenAsync(aufsatz.Id, [new Notenangabe(kind, 3)], "Rechenfehler beim Zusammenzählen der Punkte")).ShouldBe(1);
        (await Should.ThrowAsync<FachlicherFehler>(() => l.BewertenAsync(aufsatz.Id, [new Notenangabe(umgebung.Demo.Personen["mia"], 2)]))).Grundcode.ShouldBe("NICHT_IN_GRUPPE");
    }

    [Fact]
    public async Task Halbjahreszeugnis_Klasse_4_mit_Empfehlung_von_der_Vorbereitung_bis_zu_den_Eltern()
    {
        var klasse = umgebung.Demo.Klassen["4a"];
        var leitung = await KlassenleitungAsync("4a");
        Guid zeugnisId;
        Guid kind;
        await using (var s = umgebung.Als(leitung))
        {
            var z = s.ServiceProvider.GetRequiredService<ZeugnisDienst>();
            (await z.VorbereitenAsync(klasse, Montag)).Meldung.ShouldContain("Notenzeugnis");
            var uebersicht = await z.UebersichtAsync(klasse, Montag);
            uebersicht.Count.ShouldBeGreaterThan(15);
            zeugnisId = uebersicht[0].ZeugnisId;
            kind = uebersicht[0].PersonId;
            var a = await z.AnsichtAsync(zeugnisId);
            a.Zeugnis.Empfehlung.ShouldBeTrue("Klasse 4, 1. Halbjahr: begründete Empfehlung ⚑");
            a.Abschnitte.First(x => x.Titel == "Deutsch").Vorschlag.ShouldNotBeNull("Vorschlag aus dem Notenbuch");
            (await Should.ThrowAsync<FachlicherFehler>(() => z.FertigAsync(zeugnisId))).Grundcode.ShouldBe("UNVOLLSTAENDIG");

            foreach (var x in a.Abschnitte)
            {
                await z.SetzenAsync(zeugnisId, x.Abschnitt, x.FachId, x.Abschnitt == Zeugnisabschnitt.Fach ? x.Vorschlag ?? 2 : null,
                    x.Abschnitt switch
                    {
                        Zeugnisabschnitt.Fach => "",
                        Zeugnisabschnitt.Empfehlung => "Für die Realschule geeignet, für das Gymnasium mit Einschränkungen geeignet.",
                        Zeugnisabschnitt.Bemerkung => "",
                        _ => "arbeitet zuverlässig und hilfsbereit",
                    });
            }

            (await z.FertigAsync(zeugnisId)).Meldung.ShouldBe("Fertig zur Konferenz gemeldet.");
            (await Should.ThrowAsync<FachlicherFehler>(() => z.FreigebenAsync(klasse, Montag))).Grundcode.ShouldBe("KEIN_RECHT", "freigeben darf nur die Schulleitung");
        }

        // Fachlehrkraft Sport: nur das eigene Fach
        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var z = s.ServiceProvider.GetRequiredService<ZeugnisDienst>();
            var zweites = (await z.UebersichtAsync(klasse, Montag))[1].ZeugnisId;
            await z.SetzenAsync(zweites, Zeugnisabschnitt.Fach, await FachAsync("SP"), 1, "");
            var d = await FachAsync("D");
            (await Should.ThrowAsync<FachlicherFehler>(() => z.SetzenAsync(zweites, Zeugnisabschnitt.Fach, d, 1, ""))).Grundcode.ShouldBe("NUR_EIGENES_FACH");
        }

        await using (var s = umgebung.Als("schulleitung", zweiterFaktor: false))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<ZeugnisDienst>().FreigebenAsync(klasse, Montag))).Grundcode.ShouldBe("ZWEITER_FAKTOR");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var z = s.ServiceProvider.GetRequiredService<ZeugnisDienst>();
            (await z.FreigebenAsync(klasse, Montag)).Meldung.ShouldStartWith("1 Zeugnisse freigegeben");
            var a = await z.AnsichtAsync(zeugnisId);
            a.Status.ShouldBe(Zeugnisstatus.Freigegeben);
            a.Pruefcode.ShouldNotBeNull();
            var dok = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Domain.Dokumente.Dokument>().SingleAsync(d => d.Pruefcode == a.Pruefcode);
            dok.Inhalt.ShouldContain("Fehltage:");
            dok.Inhalt.ShouldContain("Empfehlung");
            (await Should.ThrowAsync<FachlicherFehler>(() => z.SetzenAsync(zeugnisId, Zeugnisabschnitt.Bemerkung, null, null, "nachträglich"))).Grundcode.ShouldBe("ZEUGNIS_FREIGEGEBEN");
            (await z.AusgebenAsync(klasse, Montag)).ShouldBe(1);
            (await Should.ThrowAsync<FachlicherFehler>(() => z.NeuausstellenAsync(zeugnisId, " ", Montag))).Grundcode.ShouldBe("ANGABE_FEHLT");
            await z.NeuausstellenAsync(zeugnisId, "Verlust", Montag);
            var neu = await z.AnsichtAsync(zeugnisId);
            neu.Pruefcode.ShouldNotBe(a.Pruefcode);
            neu.Status.ShouldBe(Zeugnisstatus.Ausgegeben);
            (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Domain.Dokumente.Dokument>().SingleAsync(d => d.Pruefcode == neu.Pruefcode)).NeuausstellungVonId.ShouldBe(dok.Id);
        }

        // Eltern sehen das ausgegebene Zeugnis ihres Kindes
        var elternKonto = umgebung.Demo.Konten.Keys.FirstOrDefault(k => k.StartsWith($"eltern-{kind:N}", StringComparison.Ordinal));
        if (elternKonto is not null)
        {
            await using var s = umgebung.Als(elternKonto, kanal: Kanal.Elternportal);
            (await s.ServiceProvider.GetRequiredService<ZeugnisDienst>().FuerKindAsync(kind)).ShouldHaveSingleItem().Titel.ShouldContain("Notenzeugnis");
        }
    }

    [Fact]
    public async Task Berichtszeugnis_Klasse_2_mit_Textbausteinen_aus_dem_Kompetenzraster()
    {
        var klasse = umgebung.Demo.Klassen["2b"];
        var mia = umgebung.Demo.Personen["mia"];
        var deutsch = await FachAsync("D");
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            // im 1. Halbjahr gibt es in Klasse 2 kein Zeugnis (Schuleingangsphase ⚑) – erklärt statt Fehler
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<ZeugnisDienst>().VorbereitenAsync(klasse, Montag))).Grundcode.ShouldBe("KEIN_ZEUGNIS");
            var raster = await s.ServiceProvider.GetRequiredService<LeistungDienst>().RasterAsync(klasse, deutsch, Montag);
            raster.Bereiche.ShouldContain("Lesen – mit Texten und Medien umgehen");
            raster.Zeilen.Single(z => z.PersonId == mia).Stufen.Count.ShouldBe(4, "Demodaten: alle vier Bereiche eingeschätzt");
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<LeistungDienst>()
                .SetzenAsync(klasse, mia, deutsch, "Rechnen", Kompetenzstufe.Sicher, null, Montag))).Grundcode.ShouldBe("BEREICH_UNBEKANNT");
        }

        var juni = new DateOnly(2027, 6, 14);
        var zuvor = umgebung.Zeit.GetUtcNow();
        umgebung.Zeit.AdjustTime(Schulzeit.AlsUtc(juni, new TimeOnly(9, 0)));
        try
        {
            await using var s = umgebung.Als("lehrkraft-lor");
            var l = s.ServiceProvider.GetRequiredService<LeistungDienst>();
            await l.SetzenAsync(klasse, mia, deutsch, "Lesen – mit Texten und Medien umgehen", Kompetenzstufe.Sicher, "Sie liest gern und erzählt vom Gelesenen", juni);
            await l.SetzenAsync(klasse, mia, null, "Sozialverhalten", Kompetenzstufe.Ueberwiegend, null, juni);
            var z = s.ServiceProvider.GetRequiredService<ZeugnisDienst>();
            (await z.VorbereitenAsync(klasse, juni)).Meldung.ShouldContain("Berichtszeugnis");
            var id = (await z.UebersichtAsync(klasse, juni)).Single(x => x.PersonId == mia).ZeugnisId;
            var a = await z.AnsichtAsync(id);
            a.Zeugnis.Art.ShouldBe(Zeugnisart.Bericht);
            a.Abschnitte.Single(x => x.Titel == "Deutsch").Textvorschlag.ShouldBe("Im Bereich „Lesen – mit Texten und Medien umgehen“ zeigt Mia sichere Fähigkeiten. Sie liest gern und erzählt vom Gelesenen.");
            a.Abschnitte.Single(x => x.Abschnitt == Zeugnisabschnitt.Sozialverhalten).Textvorschlag!.ShouldContain("überwiegend sichere");
            (await Should.ThrowAsync<FachlicherFehler>(() => z.SetzenAsync(id, Zeugnisabschnitt.Fach, deutsch, 2, "text"))).Grundcode.ShouldBe("NOTE_UNGUELTIG", "Berichtszeugnis ohne Noten");
        }
        finally
        {
            umgebung.Zeit.AdjustTime(zuvor);
        }
    }

    [Fact]
    public async Task Foerderplan_mit_Zielen_Eltern_nehmen_Kenntnis_Notizen_nach_Vertraulichkeit()
    {
        var mia = umgebung.Demo.Personen["mia"];
        Guid plan;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var f = s.ServiceProvider.GetRequiredService<FoerderDienst>();
            plan = await f.PlanAnlegenAsync(mia, "Zahlenraum bis 100", "rechnet sicher bis 20, beim Zehnerübergang unsicher", new DateOnly(2027, 2, 15));
            var lorenz = s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Kern.Ausfuehrung>().Person;
            var ziel = await f.ZielSetzenAsync(plan, null, "Mathematik", "rechnet Aufgaben mit Zehnerübergang mit Material richtig", "Rechenschiffchen, Hunderterfeld", lorenz,
                Zielstatus.InArbeit, null);
            (await Should.ThrowAsync<FachlicherFehler>(() => f.ZielSetzenAsync(plan, ziel, "Mathematik", "…", "…", lorenz, Zielstatus.Erreicht, null))).Grundcode.ShouldBe("AUSWERTUNG_FEHLT");
            await f.BeteiligenAsync(plan, Beteiligungsart.Gespraech, "Gespräch mit der Mutter am 23.11.");
            await f.NotizAsync(mia, Vertraulichkeit.Privat, "nur für mich: wirkt montags oft müde");
            await f.NotizAsync(mia, Vertraulichkeit.Klassenteam, "arbeitet mit Material deutlich konzentrierter");
            (await f.NotizenAsync(mia)).Count.ShouldBe(2);
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var notizen = await s.ServiceProvider.GetRequiredService<FoerderDienst>().NotizenAsync(mia);
            notizen.ShouldHaveSingleItem().Sichtbarkeit.ShouldBe(Vertraulichkeit.Klassenteam, "private Notizen sieht niemand außer der Autorin");
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var f = s.ServiceProvider.GetRequiredService<FoerderDienst>();
            var p = (await f.FuerKindAsync(mia)).Single(x => x.Id == plan);
            p.Ziele.ShouldHaveSingleItem().Verantwortlich.ShouldBe("Katrin Lorenz");
            await f.BeteiligenAsync(plan, Beteiligungsart.Kenntnisnahme, null);
            (await f.NotizenAsync(mia)).ShouldBeEmpty("Eltern sehen keine pädagogischen Notizen");
            (await Should.ThrowAsync<FachlicherFehler>(() => f.NotizAsync(mia, Vertraulichkeit.Klassenteam, "x"))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var f = s.ServiceProvider.GetRequiredService<FoerderDienst>();
            (await f.FuerKindAsync(mia)).Single(x => x.Id == plan).Beteiligung.Select(b => b.Art).ShouldBe([Beteiligungsart.Gespraech, Beteiligungsart.Kenntnisnahme]);
            (await f.DokumentAsync(plan)).Length.ShouldBeGreaterThan(5);
        }

        // Hausmeister und Eltern anderer Kinder sehen nichts
        await using (var s = umgebung.Als("hausmeister"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<FoerderDienst>().FuerKindAsync(mia))).Grundcode.ShouldBe("KEIN_RECHT");
        }
    }
    [Fact]
    public async Task Warnung_bei_Gefaehrdung_mit_versiegeltem_Schreiben_und_Zustellnachweis()
    {
        var klasse = umgebung.Demo.Klassen["4d"];
        var lena = umgebung.Demo.Personen["lena"];
        var englisch = await FachAsync("E");
        Guid warnung;
        await using (var s = umgebung.Als(await KlassenleitungAsync("4d")))
        {
            var l = s.ServiceProvider.GetRequiredService<LeistungDienst>();
            var n = await l.AnlegenAsync(klasse, englisch, new DateOnly(2026, 12, 8), Leistungsnachweisart.Klassenarbeit, "Vokabeltest", 1);
            await l.BewertenAsync(n.Id, [new Notenangabe(lena, 5)]);
            var w = s.ServiceProvider.GetRequiredService<WarnungDienst>();
            var k = (await w.KandidatenAsync(klasse)).Where(x => x.KindId == lena).ToList();
            k.ShouldContain(x => x.FachId == englisch && x.Note == 5);
            warnung = await w.WarnenAsync(klasse, lena, k.Select(x => (x.FachId, (int?)x.Note)).ToList());
            (await Should.ThrowAsync<FachlicherFehler>(() => w.WarnenAsync(klasse, lena, [(englisch, 5)]))).Grundcode.ShouldBe("SCHON_GEWARNT");
            var z = (await w.WarnungenAsync(klasse)).Single(x => x.Id == warnung);
            z.ZugestelltAm.ShouldBeNull();
            z.Pruefcode.ShouldNotBeNullOrEmpty();
        }

        Guid nachricht;
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            nachricht = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Leistungswarnung>().Where(x => x.Id == warnung).Select(x => x.NachrichtId).SingleAsync();
        }

        await using (var s = umgebung.Als("mutter-ben", kanal: Kanal.Elternportal))
        {
            await s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Kommunikation.KommunikationDienst>().BestaetigenAsync(nachricht, lena, "gelesen");
        }

        await using (var s = umgebung.Als(await KlassenleitungAsync("4d")))
        {
            (await s.ServiceProvider.GetRequiredService<WarnungDienst>().WarnungenAsync(klasse)).Single(x => x.Id == warnung).ZugestelltAm.ShouldNotBeNull();
        }
    }

}
