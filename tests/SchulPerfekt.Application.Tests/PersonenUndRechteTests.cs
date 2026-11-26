using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Identitaet;
using SchulPerfekt.Application.Personen;
using SchulPerfekt.Application.Rechte;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Identitaet;
using SchulPerfekt.Domain.Personen;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>FK-01 und FK-02: Grenzfälle aus den Fachkonzepten gegen die Demoschule.</summary>
[Collection("Demoschule")]
public sealed class PersonenUndRechteTests(Testumgebung umgebung)
{
    private static readonly DateOnly Heute = new(2026, 11, 23);

    [Fact]
    public async Task Wechselmodell_beide_Eltern_bekommen_Post_in_zwei_Haushalten()
    {
        await using var s = umgebung.Als("sekretariat");
        var familie = s.ServiceProvider.GetRequiredService<Familienmodell>();
        var zustellung = await familie.BefugteAsync(umgebung.Demo.Personen["mia"], Befugnis.Zustellung, Heute);
        zustellung.Select(z => z.PersonId).ShouldBe([umgebung.Demo.Personen["mutter-mia"], umgebung.Demo.Personen["vater-mia"]], ignoreOrder: true);
    }

    [Fact]
    public async Task Abholverbot_wirkt_und_nennt_keine_Details()
    {
        await using var s = umgebung.Als("sekretariat");
        var familie = s.ServiceProvider.GetRequiredService<Familienmodell>();
        var noah = umgebung.Demo.Personen["noah"];
        var abholer = await familie.BefugteAsync(noah, Befugnis.Abholung, Heute);
        abholer.ShouldNotContain(a => a.PersonId == umgebung.Demo.Personen["vater-noah"]);
        var (darf, grund) = await familie.DarfAsync(umgebung.Demo.Personen["vater-noah"], noah, Befugnis.Abholung, Heute);
        darf.ShouldBeFalse();
        grund.ShouldBe("Besonderheit beim Sorgerecht – bitte Sekretariat fragen");
    }

    [Fact]
    public async Task Amtsvormundschaft_Post_geht_an_die_Organisation()
    {
        await using var s = umgebung.Als("sekretariat");
        var befugte = await s.ServiceProvider.GetRequiredService<Familienmodell>().BefugteAsync(umgebung.Demo.Personen["luca"], Befugnis.Zustellung, Heute);
        befugte.Single().OrganisationId.ShouldNotBeNull();
    }

    [Fact]
    public async Task Externe_Geschwister_zaehlen_nur_mit_gueltigem_Nachweis()
    {
        await using var s = umgebung.Als("sekretariat");
        var familie = s.ServiceProvider.GetRequiredService<Familienmodell>();
        (await familie.GeschwisterAsync(umgebung.Demo.Personen["lena"], Heute)).Count.ShouldBe(2);
        (await familie.GeschwisterAsync(umgebung.Demo.Personen["lena"], new DateOnly(2027, 8, 1))).Count.ShouldBe(1);
    }

    [Fact]
    public async Task Mutter_sieht_ihr_Kind_nur_ueber_das_Familienmodell()
    {
        await using var s = umgebung.Als("mutter-mia");
        var rechte = s.ServiceProvider.GetRequiredService<Rechtepruefer>();
        var mia = umgebung.Demo.Personen["mia"];
        (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten, new Gegenstandsbereich(umgebung.Demo.SchuleId, PersonId: mia))).Erlaubt.ShouldBeTrue();
        var fremd = (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Stammdaten, new Gegenstandsbereich(umgebung.Demo.SchuleId, PersonId: umgebung.Demo.Personen["noah"])));
        fremd.Erlaubt.ShouldBeFalse();
    }

    [Fact]
    public async Task Teamklassenleitung_beide_Lehrkraefte_leiten_die_Klasse()
    {
        var klasse1a = umgebung.Demo.Klassen["1a"];
        await using var s = umgebung.Als("lehrkraft-neu");
        var rechte = s.ServiceProvider.GetRequiredService<Rechtepruefer>();
        (await rechte.PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Fehlzeitgruende, new Gegenstandsbereich(umgebung.Demo.SchuleId, [klasse1a]))).Erlaubt.ShouldBeTrue();
        (await rechte.EigeneRollenAsync()).ShouldContain(r => r.Rolle == Rolle.Klassenleitung && r.Bereich.Contains(klasse1a));

        await using var sl = umgebung.Als("schulleitung");
        var zeile = (await sl.ServiceProvider.GetRequiredService<Personenakte>().KlassenAsync()).Single(k => k.Name == "1a");
        zeile.Klassenleitung.ShouldNotBeNull().ShouldContain(" / ");
        zeile.Klassenleitung.ShouldContain("NEU");
    }

    [Fact]
    public async Task Klassenleitung_sieht_Fehlzeitgruende_der_eigenen_Klasse_Fachlehrkraft_nicht()
    {
        var klasse2b = umgebung.Demo.Klassen["2b"];
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var r = await s.ServiceProvider.GetRequiredService<Rechtepruefer>()
                .PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Fehlzeitgruende, new Gegenstandsbereich(umgebung.Demo.SchuleId, [klasse2b]));
            r.Erlaubt.ShouldBeTrue();
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var r = await s.ServiceProvider.GetRequiredService<Rechtepruefer>()
                .PruefenAsync(Taetigkeit.Lesen, Datenkategorie.Fehlzeitgruende, new Gegenstandsbereich(umgebung.Demo.SchuleId, [klasse2b]));
            r.Erlaubt.ShouldBeFalse();
            r.Grundcode.ShouldBe("KEIN_RECHT");
            r.WerDarf.ShouldNotBeNull().ShouldContain("Klassenleitung");
        }
    }

    [Fact]
    public async Task Freigaben_brauchen_zweiten_Faktor()
    {
        await using var s = umgebung.Als("schulleitung", zweiterFaktor: false);
        var r = await s.ServiceProvider.GetRequiredService<Rechtepruefer>()
            .PruefenAsync(Taetigkeit.Freigeben, Datenkategorie.Vertretung, Gegenstandsbereich.Schule(umgebung.Demo.SchuleId));
        r.Grundcode.ShouldBe("ZWEITER_FAKTOR");
    }

    [Fact]
    public async Task Neuaufnahme_mit_Dublettenpruefung_und_automatischem_Konto()
    {
        Guid neu;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<PersonenDienst>();
            // Kölner Phonetik: „Maier“ findet „Meyer“ mit gleichem Geburtsdatum
            var erste = await dienst.AufnehmenAsync(new Neuaufnahme("Paul", "Meyer", new DateOnly(2020, 3, 3), Geschlecht.Maennlich, Heute));
            var fehler = await Should.ThrowAsync<FachlicherFehler>(() => dienst.AufnehmenAsync(new Neuaufnahme("Paul", "Maier", new DateOnly(2020, 3, 3), Geschlecht.Maennlich, Heute)));
            fehler.Grundcode.ShouldBe("DUBLETTE_UNGEKLAERT");
            var zweite = await dienst.AufnehmenAsync(new Neuaufnahme("Paul", "Maier", new DateOnly(2020, 3, 3), Geschlecht.Maennlich, Heute,
                AndereAusgeschlossen: [erste.Wert], AusschlussGrund: "andere Eltern, anderer Kindergarten"));
            zweite.Folgeschritte.Hauptschritt!.Text.ShouldBe("Klasse zuordnen");
            neu = zweite.Wert;
        }

        await umgebung.HintergrundAsync();
        await using var s2 = umgebung.Als("sekretariat");
        var db = s2.ServiceProvider.GetRequiredService<Datenbank>();
        (await db.Q<Konto>().SingleAsync(k => k.PersonId == neu)).Benutzername.ShouldStartWith("paul.maier");
        (await db.Q<Domain.Aufgaben.Aufgabe>().AnyAsync(a => a.BezugId == neu && a.Regel == "Pflichtmerkmal")).ShouldBeTrue();
    }

    [Fact]
    public async Task Sorgerechtsaenderung_zeigt_Wirkung_vorab_und_nimmt_Befugnisse()
    {
        await using var s = umgebung.Als("sekretariat");
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        var mia = umgebung.Demo.Personen["mia"];
        var vater = umgebung.Demo.Personen["vater-mia"];
        var sb = await db.Q<Sorgebeziehung>().SingleAsync(x => x.KindId == mia && x.PersonId == vater);
        var dienst = s.ServiceProvider.GetRequiredService<PersonenDienst>();
        var wirkung = await dienst.SorgerechtWirkungAsync(sb.Id, Sorgeart.ElternteilOhneSorgerecht, new DateOnly(2027, 3, 15));
        wirkung.Punkte.ShouldContain(p => p.Contains("keine Elternbriefe"));
        await dienst.SorgerechtAendernAsync(sb.Id, Sorgeart.ElternteilOhneSorgerecht, new DateOnly(2027, 3, 15), "Beschluss AG Lindenbrück vom 01.03.2027 (erfunden)");

        var familie = s.ServiceProvider.GetRequiredService<Familienmodell>();
        (await familie.BefugteAsync(mia, Befugnis.Zustellung, new DateOnly(2027, 3, 14))).Count.ShouldBe(2);
        (await familie.BefugteAsync(mia, Befugnis.Zustellung, new DateOnly(2027, 3, 15))).Single().PersonId.ShouldBe(umgebung.Demo.Personen["mutter-mia"]);
    }

    [Fact]
    public async Task Elterneinladung_einloesen_und_mit_Passwort_anmelden()
    {
        string code;
        Guid oma;
        await using (var s = umgebung.Als("sekretariat"))
        {
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var personen = s.ServiceProvider.GetRequiredService<PersonenDienst>();
            oma = umgebung.Demo.Personen["oma-mia"];
            var sb = await personen.SorgebeziehungAnlegenAsync(umgebung.Demo.Personen["mia"], oma, null, Sorgeart.Erziehungsbeauftragt, Heute, "Vollmacht");
            code = await s.ServiceProvider.GetRequiredService<KontoDienst>().ElterneinladungAsync(sb);
            _ = db;
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var a = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
            a.SchuleId = umgebung.Demo.SchuleId;
            var konto = await s.ServiceProvider.GetRequiredService<KontoDienst>().EinloesenAsync(code, "sehr-geheimes-passwort");
            konto.PersonId.ShouldBe(oma);
            (await s.ServiceProvider.GetRequiredService<KontoDienst>().AnmeldenAsync(konto.Benutzername, "sehr-geheimes-passwort")).ShouldNotBeNull();
            (await s.ServiceProvider.GetRequiredService<KontoDienst>().AnmeldenAsync(konto.Benutzername, "falsch")).ShouldBeNull();
            await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<KontoDienst>().EinloesenAsync(code, "nochmal-geheimes-passwort"));
        }
    }

    [Fact]
    public void Koelner_Phonetik()
    {
        KoelnerPhonetik.Code("Müller-Lüdenscheidt").ShouldBe("65752682");
        KoelnerPhonetik.Code("Meyer").ShouldBe(KoelnerPhonetik.Code("Maier"));
    }

    [Fact]
    public void Totp_nach_RFC_6238()
    {
        var geheim = "12345678901234567890"u8.ToArray();
        Totp.Code(geheim, DateTimeOffset.FromUnixTimeSeconds(59)).ShouldBe("287082");
    }
}
