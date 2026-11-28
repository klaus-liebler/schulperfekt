using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Ganztag;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Notfall;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Ganztag;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Notfall;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Fahrplan I7 (Modul 12, FA-510): Notfallinformationen, Lagebild mit Übung, Verbandbuch mit Unfallanzeige, Offener Ganztag.</summary>
[Collection("Notfall")]
public sealed class NotfallTests(NotfallUmgebung umgebung)
{
    private static readonly DateOnly Montag = new(2026, 11, 23);

    // Zurückstellen der Uhr (andere Tests der Klasse liefen später): auch die streng steigende Erfassungszeit der Vorgänge zurücksetzen,
    // sonst gilt ein jetzt angelegter Eintrag als „später“ erfasst und Zeitfenster stimmen nicht.
    private void Uhr(int stunde, int minute)
    {
        umgebung.Zeit.AdjustTime(Schulzeit.AlsUtc(Montag, new TimeOnly(stunde, minute)));
        SchulPerfekt.Application.Kern.Vorgaenge.UhrZuruecksetzen(umgebung.Zeit);
    }

    private static Notfalleingabe Erdnuss => new(Gesundheitsart.Allergie, Schweregrad.Lebensbedrohlich, "Erdnussallergie", "EpiPen, 112, Eltern",
        "EpiPen 0,15 mg", "Ranzen", new DateOnly(2026, 12, 10), false);

    [Fact]
    public async Task Notfallinformation_ist_verschluesselt_nur_fuer_Zustaendige_sichtbar_und_wird_protokolliert()
    {
        Uhr(7, 30);
        var mia = umgebung.Demo.Personen["mia"];
        var noah = umgebung.Demo.Personen["noah"];
        await using (var s = umgebung.Als("sekretariat"))
        {
            var g = s.ServiceProvider.GetRequiredService<GesundheitDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => g.ErfassenAsync(mia, Erdnuss with { Aufbewahrungsort = null }))).Grundcode.ShouldBe("ORT_FEHLT");
            await g.ErfassenAsync(mia, Erdnuss);
            await g.ErfassenAsync(noah, new Notfalleingabe(Gesundheitsart.Erkrankung, Schweregrad.Mittel, "Asthma", "Spray, aufrecht sitzen", null, null, null, true));
        }

        // in der Datenbank steht kein Klartext
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var roh = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Notfallinformationsstand>().ToListAsync();
            roh.ShouldNotBeEmpty();
            roh.ShouldAllBe(r => !Encoding.UTF8.GetString(r.Bezeichnung).Contains("Erdnuss") && !Encoding.UTF8.GetString(r.Handlungsplan).Contains("EpiPen"));
        }

        // Klassenleitung bzw. Lehrkraft der 2b: in ihrer Stunde sichtbar, mit Kontakten (FA-1218); Hausmeister nie
        Uhr(8, 10);
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
            var stunde = (await plan.TagesplanAsync(umgebung.Demo.SchuleId, Montag)).First(x => x.Lerngruppen.Contains(umgebung.Demo.Klassen["2b"]) && x.Stunde == 1);
            var hinweise = await s.ServiceProvider.GetRequiredService<GesundheitDienst>().FuerStundeAsync(stunde.StundeninstanzId, Montag);
            var h = hinweise.ShouldHaveSingleItem("nur Mia aus der 2b hat Hinweise; Noah ist in der 1a");
            h.PersonId.ShouldBe(mia);
            h.Hinweise[0].Handlungsplan.ShouldBe("EpiPen, 112, Eltern");
            h.Kontakte.Count.ShouldBeGreaterThanOrEqualTo(3, "alle Sorgeberechtigten und die Oma als Notfallkontakt (NFA-21)");
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GesundheitDienst>().FuerKindAsync(noah))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("hausmeister"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GesundheitDienst>().FuerKindAsync(mia))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("ogs"))
        {
            (await s.ServiceProvider.GetRequiredService<GesundheitDienst>().FuerKindAsync(mia)).ShouldHaveSingleItem().Bezeichnung.ShouldBe("Erdnussallergie");
        }

        // Lesezugriffe stehen im Protokoll (besondere Kategorie)
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Protokolleintrag>()
                .CountAsync(p => p.Art == Protokollart.Lesezugriff && p.Gegenstandsart == "Gesundheit")).ShouldBeGreaterThanOrEqualTo(2);
        }

        // Erinnerungen: Medikament läuft ab, ärztlicher Plan fehlt, jährliche Bestätigung fehlt
        await using (var s = umgebung.Als("sekretariat"))
        {
            var n = await s.ServiceProvider.GetRequiredService<GesundheitDienst>().ErinnernAsync(umgebung.Demo.SchuleId);
            await s.ServiceProvider.GetRequiredService<Datenbank>().SaveChangesAsync();
            n.ShouldBeGreaterThanOrEqualTo(3);
            var regeln = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Aufgabe>().Where(a => a.BezugId == mia).Select(a => a.Regel).ToListAsync();
            regeln.ShouldContain("NotfallmedikamentVerfall");
            regeln.ShouldContain("AerztlicherPlanFehlt");
            regeln.ShouldContain("GesundheitBestaetigen");
            (await s.ServiceProvider.GetRequiredService<GesundheitDienst>().ErinnernAsync(umgebung.Demo.SchuleId)).ShouldBe(0, "keine Doppelanlage");
        }
    }

    [Fact]
    public async Task Raeumungsuebung_Lagebild_verliert_niemanden_Rueckmeldungen_und_Bericht_ohne_Namen()
    {
        Uhr(8, 0);
        var klasse2b = umgebung.Demo.Klassen["2b"];
        var mia = umgebung.Demo.Personen["mia"];
        Guid krank;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var mitglieder = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, Montag);
            krank = mitglieder.First(m => m != mia);
        }

        // ein Kind der 2b ist krank gemeldet – im Lagebild steht es trotzdem (als „vielleicht da“)
        await using (var s = umgebung.Als("sekretariat"))
        {
            await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([krank], Montag, Montag, null, "Testfall Lagebild");
        }

        Uhr(8, 20);
        Guid lageId;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<NotfallDienst>();
            var lage = await d.AusloesenAsync(Lageart.Raeumung, uebung: true);
            (await d.AusloesenAsync(Lageart.Raeumung, uebung: true)).Id.ShouldBe(lage.Id, "zweites Auslösen übernimmt die laufende Lage");
            lageId = lage.Id;
            var bild = await d.LagebildAsync(lageId);
            bild.Anweisung.ShouldContain("Sammelplatz");
            var g2b = bild.Gruppen.Single(g => g.LerngruppeId == klasse2b);
            g2b.Erwartet.ShouldContain(p => p.Id == mia);
            g2b.VielleichtDa.ShouldContain(p => p.Id == krank && p.Hinweis == "krank gemeldet");
            var alleKinder = bild.Gruppen.Where(g => g.Sondergruppe != Lagesondergruppe.Beschaeftigte).SelectMany(g => g.Erwartet.Concat(g.VielleichtDa)).Select(p => p.Id).ToList();
            alleKinder.Count.ShouldBe(alleKinder.Distinct().Count(), "jedes Kind steht genau einmal im Lagebild");
            var schueler = await s.ServiceProvider.GetRequiredService<Datenbank>().Gueltig<Domain.Personen.Zugehoerigkeit>(Montag)
                .CountAsync(z => z.SchuleId == umgebung.Demo.SchuleId && z.Art == Domain.Personen.Zugehoerigkeitsart.Schueler);
            alleKinder.Count.ShouldBe(schueler, "niemand geht verloren (NFA-21)");
            bild.Gruppen.Single(g => g.Sondergruppe == Lagesondergruppe.Beschaeftigte).Erwartet.Count.ShouldBeGreaterThan(10);
            bild.Vollzaehlig.ShouldBeFalse();
        }

        // Lehrkraft meldet am Sammelplatz: eins fehlt (namentlich), danach vollzählig
        Uhr(8, 23);
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<NotfallDienst>();
            var r = await d.MeldenAsync(lageId, klasse2b, null, Lagestatus.Vollzaehlig, 20, 0, [mia], null);
            r.Status.ShouldBe(Lagestatus.Fehlend, "wer jemanden als fehlend nennt, meldet nicht vollzählig");
            var bild = await d.LagebildAsync(lageId);
            bild.Vermisste.ShouldContain(p => p.Id == mia);
            Uhr(8, 25);
            await d.MeldenAsync(lageId, klasse2b, null, Lagestatus.Vollzaehlig, 21, 0, [], "Mia war auf der Toilette, jetzt da");
            (await d.LagebildAsync(lageId)).Vermisste.ShouldNotContain(p => p.Id == mia);
        }

        // Entwarnung mit Bericht; danach keine Rückmeldungen mehr
        Uhr(8, 31);
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<NotfallDienst>();
            var folge = await d.BeendenAsync(lageId);
            folge.Hauptschritt!.Adresse.ShouldStartWith("pruefen/");
            var lage = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Notfalllage>().SingleAsync(l => l.Id == lageId);
            var bericht = await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Domain.Dokumente.Dokument>().SingleAsync(x => x.Id == lage.BerichtId);
            bericht.Inhalt.ShouldContain("Übung");
            bericht.Inhalt.ShouldContain("Dauer 11 min");
            bericht.Inhalt.ShouldNotContain("Mia", Case.Sensitive, "der Bericht an den Träger nennt keine Namen");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.MeldenAsync(lageId, klasse2b, null, Lagestatus.Vollzaehlig, 21, 0, [], null))).Grundcode.ShouldBe("LAGE_BEENDET");
            (await d.AktiveAsync()).ShouldBeNull();
        }

        // auch der Hausmeister kann auslösen und melden, aber nicht beenden
        await using (var s = umgebung.Als("hausmeister"))
        {
            var d = s.ServiceProvider.GetRequiredService<NotfallDienst>();
            var lage = await d.AusloesenAsync(Lageart.Einschliessen, uebung: true, "Übung Einschließen");
            await d.MeldenAsync(lage.Id, null, Lagesondergruppe.Beschaeftigte, Lagestatus.Sicher, 2, 0, [], "Hausmeisterraum");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.BeendenAsync(lage.Id))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<NotfallDienst>();
            await d.BeendenAsync((await d.AktiveAsync())!.Id);
        }
    }

    [Fact]
    public async Task Erste_Hilfe_mit_Arzt_erzeugt_Unfallanzeige_mit_Frist_und_informiert_Eltern()
    {
        Uhr(10, 5);
        var mia = umgebung.Demo.Personen["mia"];
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var u = s.ServiceProvider.GetRequiredService<UnfallDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => u.ErsteHilfeAsync(new ErsteHilfe(mia, umgebung.Zeit.GetUtcNow(), "Schulhof", "", "", "", false, false, false))))
                .Grundcode.ShouldBe("ANGABE_FEHLT");
            var folge = await u.ErsteHilfeAsync(new ErsteHilfe(mia, umgebung.Zeit.GetUtcNow().AddMinutes(-3), "Schulhof, Klettergerüst",
                "Beim Klettern abgerutscht und auf den Arm gefallen", "Schwellung am linken Handgelenk", "gekühlt, Arm ruhiggestellt, Eltern angerufen", false, false, true));
            folge.Meldung.ShouldContain("Unfallanzeige");
            (await Should.ThrowAsync<FachlicherFehler>(() => u.UebermittelnAsync(Guid.NewGuid(), "Portal"))).Grundcode.ShouldBe("KEIN_RECHT", "übermitteln darf das Sekretariat");
        }

        await umgebung.HintergrundAsync();
        await using (var s = umgebung.Als("sekretariat"))
        {
            var u = s.ServiceProvider.GetRequiredService<UnfallDienst>();
            var zeile = (await u.VerbandbuchAsync()).First(z => z.Name.Contains("Mia"));
            zeile.Hergang.ShouldContain("Klettern", Case.Sensitive, "für Berechtigte entschlüsselt");
            zeile.Anzeige.ShouldNotBeNull();
            zeile.Anzeige.Frist.ShouldBe(Montag.AddDays(3));
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var dok = await db.Q<Domain.Dokumente.Dokument>().SingleAsync(d => d.Id == zeile.Anzeige.DokumentId);
            dok.Inhalt.ShouldContain("12.04.2019", Case.Sensitive, "vorausgefüllt mit Geburtsdatum");
            dok.Inhalt.ShouldContain("Bergweg 4");
            (await db.Q<Aufgabe>().AnyAsync(a => a.Regel == "Unfallanzeige" && a.BezugId == zeile.Anzeige.Id)).ShouldBeTrue();
            var roh = await db.Q<Verbandbucheintrag>().SingleAsync(e => e.Id == zeile.Id);
            Encoding.UTF8.GetString(roh.Hergang).ShouldNotContain("Klettern");

            // Eltern wurden informiert
            (await db.Q<Domain.Kommunikation.Nachricht>().CountAsync(n => n.Titel.Contains("Mia hatte heute einen Unfall"))).ShouldBe(1);

            (await u.UebermittelnAsync(zeile.Anzeige.Id, "Online-Portal der Unfallkasse NRW")).Meldung.ShouldBe("Übermittlung vermerkt.");
            (await u.UebermittelnAsync(zeile.Anzeige.Id, "noch mal")).Meldung.ShouldStartWith("Bereits am");
        }
    }

    [Fact]
    public async Task Verbandbuch_berichtigen_im_Fenster_ohne_Grund_danach_nur_mit_Grund()
    {
        Uhr(9, 0);
        var noah = umgebung.Demo.Personen["noah"];
        var ben = umgebung.Demo.Personen["ben"];
        Guid alt;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var u = s.ServiceProvider.GetRequiredService<UnfallDienst>();
            (await u.PersonenSuchenAsync("Noa")).ShouldContain(p => p.Id == noah, "fehlertolerant, nur Kinder");
            (await u.PersonenSuchenAsync("Katrin Lorenz")).ShouldNotContain(p => p.Anzeigename == "Katrin Lorenz", "Beschäftigte nur auf Wunsch");
            (await u.PersonenSuchenAsync("Katrin Lorenz", true)).ShouldContain(p => p.Anzeigename == "Katrin Lorenz");
            await u.ErsteHilfeAsync(new ErsteHilfe(noah, umgebung.Zeit.GetUtcNow(), "Flur", "Gestolpert", "Knie aufgeschürft", "Pflaster", false, false, true));
            alt = (await u.VerbandbuchAsync()).First(z => z.PersonId == noah && !z.Storniert).Id;

            // innerhalb von 30 Minuten: falsches Kind ohne Begründung korrigieren; die Unfallanzeige des alten Eintrags wird aufgehoben
            var folge = await u.BerichtigenAsync(alt, new ErsteHilfe(ben, umgebung.Zeit.GetUtcNow(), "Flur", "Gestolpert", "Knie aufgeschürft", "Pflaster", false, false, true), null);
            folge.Meldung.ShouldContain("Unfallanzeige");
            var liste = await u.VerbandbuchAsync();
            liste.Single(z => z.Id == alt).Storniert.ShouldBeTrue();
            var neu = liste.Single(z => z.PersonId == ben && !z.Storniert && z.Hergang == "Gestolpert");
            neu.Berichtigung.ShouldBeTrue("ersetzt einen Eintrag");
            neu.Anzeige.ShouldNotBeNull();
            (await Should.ThrowAsync<FachlicherFehler>(() => u.ZurueckziehenAsync(alt, "x"))).Grundcode.ShouldBe("STORNIERT");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Unfallanzeige>().SingleAsync(a => a.VerbandbucheintragId == alt)).AufgehobenUm.ShouldNotBeNull();

            // nach 30 Minuten nur mit Begründung
            Uhr(9, 45);
            (await Should.ThrowAsync<FachlicherFehler>(() => u.ZurueckziehenAsync(neu.Id, null))).Grundcode.ShouldBe("GRUND_FEHLT");
            (await u.ZurueckziehenAsync(neu.Id, "Doppelt eingetragen")).Meldung.ShouldStartWith("Zurückgezogen");
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var u = s.ServiceProvider.GetRequiredService<UnfallDienst>();
            var fremd = (await u.VerbandbuchAsync()).First(z => z.Ersthelfer.Contains("Lorenz", StringComparison.Ordinal));
            fremd.Aenderbar.ShouldBeFalse("fremde Einträge berichtigen nur Sekretariat und Schulleitung");
        }
    }

    [Fact]
    public async Task Ganztag_Abholung_nur_durch_Berechtigte_Abholverbot_sperrt_immer_Abweichung_mit_Grund()
    {
        Uhr(11, 50);
        var mia = umgebung.Demo.Personen["mia"];
        var noah = umgebung.Demo.Personen["noah"];
        var oma = umgebung.Demo.Personen["oma-mia"];
        var vaterNoah = umgebung.Demo.Personen["vater-noah"];

        // Mutter meldet in der App: Mia wird heute um 15 Uhr abgeholt
        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var g = s.ServiceProvider.GetRequiredService<GanztagDienst>();
            await g.AusnahmeAsync(mia, Montag, Ganztagsausnahmeart.AndereAbholzeit, new TimeOnly(15, 0), null);
            (await Should.ThrowAsync<FachlicherFehler>(() => g.AusnahmeAsync(noah, Montag, Ganztagsausnahmeart.GehtAllein, null, null))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        Uhr(13, 10);
        await using (var s = umgebung.Als("ogs"))
        {
            var g = s.ServiceProvider.GetRequiredService<GanztagDienst>();
            var liste = await g.TageslisteAsync(Montag);
            liste.Count.ShouldBeGreaterThan(50, "rund 45 % der Kinder sind im Ganztag");
            var zeileMia = liste.Single(z => z.PersonId == mia);
            zeileMia.Heimwegtext.ShouldBe("wird heute um 15:00 abgeholt");
            zeileMia.Abholberechtigte.ShouldContain(a => a.PersonId == oma);
            liste.Single(z => z.PersonId == noah).Abholberechtigte.ShouldNotContain(a => a.PersonId == vaterNoah, "Abholverbot");
            await g.AnkunftAsync(mia);
            await g.AnkunftAsync(noah);

            // Mia darf nicht allein gehen, die Oma darf abholen
            var (allein, mitGrund) = await g.AbgangPruefenAsync(mia, null);
            allein.Grundcode.ShouldBe("NICHT_ALLEIN");
            mitGrund.ShouldBeTrue();
            (await g.AbgangPruefenAsync(mia, oma)).Freigabe.Erlaubt.ShouldBeTrue();

            // Abholverbot sperrt immer, auch mit Begründung
            (await g.AbgangPruefenAsync(noah, vaterNoah)).MitBegruendungMoeglich.ShouldBeFalse();
            (await Should.ThrowAsync<FachlicherFehler>(() => g.AbgangAsync(noah, vaterNoah, "Vater sagt, es sei abgesprochen"))).Grundcode.ShouldBe("ABHOLVERBOT");
        }

        // Lagebild am Nachmittag: Kinder im Ganztag bilden eine eigene Gruppe
        Uhr(14, 0);
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<NotfallDienst>();
            var lage = await d.AusloesenAsync(Lageart.Raeumung, uebung: true);
            var bild = await d.LagebildAsync(lage.Id);
            bild.Gruppen.Single(x => x.Sondergruppe == Lagesondergruppe.Ganztag).Erwartet.Select(p => p.Id).ShouldBe([mia, noah], ignoreOrder: true);
            await d.BeendenAsync(lage.Id);
        }

        // Noah geht allein, obwohl er abgeholt wird: nur mit Grund, Eltern werden informiert
        Uhr(15, 0);
        await using (var s = umgebung.Als("ogs"))
        {
            var g = s.ServiceProvider.GetRequiredService<GanztagDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => g.AbgangAsync(noah, null, null))).Grundcode.ShouldBe("NICHT_ALLEIN");
            (await g.AbgangAsync(noah, null, "Mutter telefonisch erreicht: Noah darf heute zum Nachbarn gehen")).Meldung.ShouldContain("Eltern");
            (await g.AbgangAsync(mia, oma, null)).Meldung.ShouldBe("Abgang vermerkt.");
            var liste = await g.TageslisteAsync(Montag);
            liste.Single(z => z.PersonId == mia).Status.ShouldBe(Ganztagsstatus.Abgeholt);
            liste.Single(z => z.PersonId == mia).AbgeholtVon.ShouldBe("Gisela Berger");
            liste.Single(z => z.PersonId == noah).Status.ShouldBe(Ganztagsstatus.AlleinGegangen);
        }

        await umgebung.HintergrundAsync();
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Domain.Kommunikation.Nachricht>().CountAsync(n => n.Titel == "Noah hat den Ganztag verlassen")).ShouldBe(1);
        }
    }
}
