using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Foerderung;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Application.Leistung;
using SchulPerfekt.Application.Lernen;
using SchulPerfekt.Application.Netz;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Foerderung;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Domain.Leistung;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Unterrichtsprofile (FA-1509, FA-1510) und Prüfungsvorschlag mit Zeitzugabe (FA-603, FA-1511).</summary>
[Collection("Unterricht")]
public sealed class UnterrichtTests(UnterrichtUmgebung umgebung)
{
    private async Task<(Guid Id, string Token)> GeraetAsync(string name, Guid kind, Eigentumsmodell modell = Eigentumsmodell.Schulgeraet)
    {
        Einrichtungsauftrag auftrag;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            auftrag = await s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtungscodeAsync(name, modell);
        }

        using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Geraeteeinrichtung e;
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            e = await s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtenAsync(new Einrichtungsanfrage(auftrag.Code,
                Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()),
                Convert.ToBase64String(k.SignData(Encoding.UTF8.GetBytes(GeraeteDienst.Herausforderung(auftrag.Code)), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)),
                null, "15", "0.1.0"));
        }

        await using (var s = umgebung.Als("systemverwaltung"))
        {
            await s.ServiceProvider.GetRequiredService<GeraeteDienst>().ZuordnenAsync(e.GeraetId, kind, Schulzeit.Heute(umgebung.Zeit));
        }

        return (e.GeraetId, e.Token);
    }

    private async Task<Geraeterichtlinie> RichtlinieAsync(string token)
    {
        await using var s = umgebung.Dienste.CreateAsyncScope();
        var gd = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
        return await gd.RichtlinieAsync(await gd.AnmeldenAsync(token));
    }

    [Fact]
    public async Task Profil_gilt_in_der_Stunde_auf_Schulgeraeten_endet_automatisch_Grundprofil_folgt_der_Klasse()
    {
        var klasse2b = umgebung.Demo.Klassen["2b"];
        var mia = umgebung.Demo.Personen["mia"];
        Guid anderesKind;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            anderesKind = (await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, Schulzeit.Heute(umgebung.Zeit))).First(m => m != mia);
        }

        var tablet = await GeraetAsync("Tablet 2b-21", mia);
        var privat = await GeraetAsync("Handy privat", anderesKind, Eigentumsmodell.Privatgeraet);
        Guid lesen, rechnen, ohnePaket;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var l = s.ServiceProvider.GetRequiredService<LernappDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => l.AufnehmenAsync("Kaputt", "x", "https://x.example/", "kein paket"))).Grundcode.ShouldBe("ANGABE_UNGUELTIG");
            lesen = await l.AufnehmenAsync("Leseapp (Beispiel)", "Anbieter A", "https://lesen.example/", "org.beispiel.lesen");
            rechnen = await l.AufnehmenAsync("Rechenapp (Beispiel)", "Anbieter B", "https://rechnen.example/", "org.beispiel.rechnen");
            ohnePaket = await l.AufnehmenAsync("Webapp (Beispiel)", "Anbieter C", "https://web.example/");
            await l.FreigebenAsync(lesen, true, false, 1);
            await l.FreigebenAsync(rechnen, true, false, 1);
            await l.FreigebenAsync(ohnePaket, true, false, 1);
        }

        Guid profil, grund;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var u = s.ServiceProvider.GetRequiredService<UnterrichtDienst>();
            (await u.AppsAsync()).Select(a => a.Wert).ShouldBe([lesen, rechnen], ignoreOrder: true);
            (await Should.ThrowAsync<FachlicherFehler>(() => u.ProfilAnlegenAsync("Web", [ohnePaket], null, false))).Grundcode.ShouldBe("APP_NICHT_FREIGEGEBEN");
            (await Should.ThrowAsync<FachlicherFehler>(() => u.ProfilAnlegenAsync("Falsch", [lesen], rechnen, false))).Grundcode.ShouldBe("FOKUS");
            profil = await u.ProfilAnlegenAsync("Lesen im Vollbild", [lesen], lesen, false);
            grund = await u.ProfilAnlegenAsync("Grundausstattung 2", [lesen, rechnen], null, false);
        }

        // 20 Minuten vor der Stunde: keine Stunde laut Plan, ohne Begründung nicht
        var stunde = await VorNaechsterStundeAsync(klasse2b);
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var u = s.ServiceProvider.GetRequiredService<UnterrichtDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => u.AktivierenAsync(klasse2b, profil))).Grundcode.ShouldBe("KEINE_STUNDE");
        }

        (await RichtlinieAsync(tablet.Token)).ErlaubteApps.ShouldBeNull("ohne Profil keine Einschränkung");

        // Grundprofil der Klasse (Systemverwaltung): gilt sofort, weil die Mitgliedschaft zur Laufzeit gelesen wird
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            await s.ServiceProvider.GetRequiredService<UnterrichtDienst>().GrundprofilSetzenAsync(klasse2b, grund, Schulzeit.Heute(umgebung.Zeit));
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<UnterrichtDienst>().GrundprofilSetzenAsync(klasse2b, null,
                Schulzeit.Heute(umgebung.Zeit)))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        var r = await RichtlinieAsync(tablet.Token);
        r.Unterrichtsprofil.ShouldBe("Grundausstattung 2");
        r.ErlaubteApps!.ShouldBe(["org.beispiel.lesen", "org.beispiel.rechnen"]);
        r.FokusApp.ShouldBeNull();
        (await RichtlinieAsync(privat.Token)).ErlaubteApps.ShouldBeNull("Privatgeräte bleiben unberührt (FA-1506)");

        // zehn Minuten in der Stunde
        umgebung.Zeit.SetUtcNow(stunde.Beginn.AddMinutes(10));
        Guid aktivierung;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var u = s.ServiceProvider.GetRequiredService<UnterrichtDienst>();
            (await u.AktivierenAsync(klasse2b, profil)).Meldung.ShouldContain("automatisch zurück");
            var laufend = (await u.LaufendeAsync()).ShouldHaveSingleItem();
            // Andere Tests der Sammlung richten je nach Reihenfolge weitere Schultablets in der 2b ein; gezählt werden alle
            // eingerichteten Geräte der Klasse außer dem Privatgerät.
            var geraete = await s.ServiceProvider.GetRequiredService<BildschirmDienst>().GeraeteAsync(klasse2b);
            geraete.ShouldContain(g => g.GeraetId == privat.Id && g.Eingerichtet);
            laufend.Geraete.ShouldBe(geraete.Count(g => g.Eingerichtet) - 1, "nur Schulgeräte, nicht das Privatgerät");
            aktivierung = laufend.Id;
        }

        r = await RichtlinieAsync(tablet.Token);
        r.Unterrichtsprofil.ShouldBe("Lesen im Vollbild");
        r.FokusApp.ShouldBe("org.beispiel.lesen");
        r.ErlaubteApps!.ShouldBe(["org.beispiel.lesen"]);

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<UnterrichtDienst>().BeendenAsync(aktivierung))).Grundcode
                .ShouldBe("KEIN_RECHT");
        }

        // nach Stundenende gilt wieder das Grundprofil – ohne dass jemand etwas tut (folgt direkt eine weitere Stunde, gilt das ebenso)
        umgebung.Zeit.SetUtcNow(stunde.Ende.AddMinutes(1));
        (await RichtlinieAsync(tablet.Token)).Unterrichtsprofil.ShouldBe("Grundausstattung 2");

        await using (var s = umgebung.Als("systemverwaltung"))
        {
            await s.ServiceProvider.GetRequiredService<UnterrichtDienst>().GrundprofilSetzenAsync(klasse2b, null, Schulzeit.Heute(umgebung.Zeit));
        }

        (await RichtlinieAsync(tablet.Token)).ErlaubteApps.ShouldBeNull();
    }

    /// <summary>
    /// Nächste eigene Stunde von Katrin Lorenz in der Klasse, die frühestens in 20 Minuten beginnt; stellt die Uhr auf 20 Minuten vor Beginn
    /// (die Uhr läuft in dieser Sammlung nur vorwärts).
    /// </summary>
    private async Task<(DateTimeOffset Beginn, DateTimeOffset Ende)> VorNaechsterStundeAsync(Guid klasse)
    {
        await using var s = umgebung.Als("lehrkraft-lor");
        var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
        var jetzt = umgebung.Zeit.GetUtcNow();
        for (var tag = Schulzeit.Heute(umgebung.Zeit); ; tag = tag.AddDays(1))
        {
            var ich = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>().Person;
            var stunde = (await plan.PersoenlichAsync(ich, tag)).Where(x => x.Lerngruppen.Contains(klasse) && x.HaltendePersonen.Contains(ich) && !x.Entfaellt)
                .Select(x => (Beginn: Schulzeit.AlsUtc(x.Datum, x.Beginn), Ende: Schulzeit.AlsUtc(x.Datum, x.Ende))).Where(t => t.Beginn.AddMinutes(-20) > jetzt)
                .OrderBy(t => t.Beginn).FirstOrDefault();
            if (stunde != default)
            {
                umgebung.Zeit.SetUtcNow(stunde.Beginn.AddMinutes(-20));
                return stunde;
            }
        }
    }

    [Fact]
    public async Task Internet_fuer_die_Stunde_Netz_fragt_mit_Schluessel_ab_Mailkonten_aus_den_Schulkonten()
    {
        var klasse2b = umgebung.Demo.Klassen["2b"];
        var tablet = await GeraetAsync("Tablet 2b-23", umgebung.Demo.Personen["mia"]);
        var optionen = umgebung.Dienste.GetRequiredService<Netzoptionen>();
        optionen.Schluessel = "netz-schluessel-nur-fuer-tests";
        optionen.Maildomaene = "lindenhof.example";
        var stunde = await VorNaechsterStundeAsync(klasse2b);
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<NetzDienst>().FreischaltenAsync(klasse2b))).Grundcode.ShouldBe("KEINE_STUNDE");
        }

        umgebung.Zeit.SetUtcNow(stunde.Beginn.AddMinutes(5));
        Guid schule;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var n = s.ServiceProvider.GetRequiredService<NetzDienst>();
            (await n.FreischaltenAsync(klasse2b)).Meldung.ShouldContain("freigeschaltet");
            (await n.LaufendeAsync()).ShouldHaveSingleItem().Ende.ShouldBe(stunde.Ende);
            schule = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>().Schule;
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var n = s.ServiceProvider.GetRequiredService<NetzDienst>();
            n.Schluesselgueltig("falsch").ShouldBeFalse();
            n.Schluesselgueltig("netz-schluessel-nur-fuer-tests").ShouldBeTrue();
            var z = await n.ZulassungenAsync(schule);
            z.ShouldContain(x => x.Art == "Gerät" && x.Kennung == $"Geraet {tablet.Id:N}", "ausgegebenes Gerät eines Kindes der 2b");
            z.ShouldAllBe(x => x.Bis == stunde.Ende);
            var mail = await n.MailkontenAsync(schule);
            mail.ShouldContain(m => m.Adresse == "katrin.lorenz@lindenhof.example" && m.Aktiv);
            mail.ShouldAllBe(m => m.Adresse.EndsWith("@lindenhof.example"));
        }

        umgebung.Zeit.SetUtcNow(stunde.Ende.AddMinutes(1));
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<NetzDienst>().ZulassungenAsync(schule)).ShouldBeEmpty("endet mit der Stunde");
        }
    }

    [Fact]
    public async Task Pruefungsvorschlag_aus_dem_Leistungsnachweis_mit_Zeitzugabe_startet_nichts_von_selbst()
    {
        var klasse2b = umgebung.Demo.Klassen["2b"];
        var mia = umgebung.Demo.Personen["mia"];
        var tablet = await GeraetAsync("Tablet 2b-22", mia);
        umgebung.Zeit.SetUtcNow((await VorNaechsterStundeAsync(klasse2b)).Beginn.AddMinutes(10));
        var heute = Schulzeit.Heute(umgebung.Zeit);
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var u = s.ServiceProvider.GetRequiredService<UnterrichtDienst>();
            (await u.PruefungsvorschlagAsync(klasse2b)).ShouldBeNull("ohne Leistungsnachweis kein Vorschlag");
            var leistung = s.ServiceProvider.GetRequiredService<LeistungDienst>();
            var fach = (await leistung.FaecherAsync(klasse2b, heute)).First();
            await leistung.AnlegenAsync(klasse2b, fach.Id, heute, Leistungsnachweisart.Lernzielkontrolle, "Lernzielkontrolle Einmaleins", 1);
            await s.ServiceProvider.GetRequiredService<FoerderDienst>().NachteilsausgleichAsync(mia, Nachteilsausgleichsart.Zeit, 25,
                "mehr Zeit bei schriftlichen Arbeiten", heute.AddDays(-7), heute.AddMonths(6));
            (await s.ServiceProvider.GetRequiredService<FoerderDienst>().NachteilsausgleicheAsync(mia)).ShouldHaveSingleItem().Beschreibung
                .ShouldBe("mehr Zeit bei schriftlichen Arbeiten");

            var v = (await u.PruefungsvorschlagAsync(klasse2b)).ShouldNotBeNull();
            v.Titel.ShouldBe("Lernzielkontrolle Einmaleins");
            v.Geraete.Single(g => g.GeraetId == tablet.Id).ZeitzugabeProzent.ShouldBe(25);
        }

        (await RichtlinieAsync(tablet.Token)).Pruefungsmodus.ShouldBeFalse("der Vorschlag startet nichts");

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            await s.ServiceProvider.GetRequiredService<BildschirmDienst>().PruefungsmodusAsync(klasse2b, [tablet.Id], true);
        }

        (await RichtlinieAsync(tablet.Token)).Pruefungsmodus.ShouldBeTrue();

        // in einer fremden Stunde kein Vorschlag
        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            (await s.ServiceProvider.GetRequiredService<UnterrichtDienst>().PruefungsvorschlagAsync(klasse2b)).ShouldBeNull();
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            await s.ServiceProvider.GetRequiredService<BildschirmDienst>().PruefungsmodusAsync(klasse2b, [tablet.Id], false);
        }
    }
}
