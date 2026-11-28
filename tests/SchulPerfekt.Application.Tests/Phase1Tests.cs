using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Aufgaben;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Klassenbuch;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Application.Vertretung;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Klassenbuch;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Domain.Vertretung;
using SchulPerfekt.Fachregeln;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Wirkungsketten W1 und W2 der Phase 1 gegen die Demoschule (Montag, 23.11.2026).</summary>
[Collection("Demoschule")]
public sealed class Phase1Tests(Testumgebung umgebung)
{
    private static readonly DateOnly Montag = new(2026, 11, 23);

    [Fact]
    public async Task Tagesplan_hat_Stunden_am_Unterrichtstag_und_keine_am_Feiertag()
    {
        await using var s = umgebung.Als("sekretariat");
        var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
        var tag = await plan.TagesplanAsync(umgebung.Demo.SchuleId, Montag);
        tag.Count.ShouldBeGreaterThan(60);
        tag.Select(t => t.StundeninstanzId).Distinct().Count().ShouldBe(tag.Count);
        (await plan.TagesplanAsync(umgebung.Demo.SchuleId, new DateOnly(2026, 12, 25))).ShouldBeEmpty();
        (await plan.KalendertagAsync(umgebung.Demo.SchuleId, new DateOnly(2026, 11, 18))).Art.ShouldBe(Domain.Stundenplan.Kalendertagart.PaedagogischerTag);
    }

    [Fact]
    public async Task W2_Lehrkraft_krank_Vorschlag_Freigabe_Benachrichtigung()
    {
        var tag = Montag.AddDays(1); // Dienstag: alle Stunden liegen in der Zukunft
        Guid lauf;
        await using (var s = umgebung.Als("lehrkraft-web", kanal: Kanal.LehrkraefteApp))
        {
            var a = s.ServiceProvider.GetRequiredService<Ausfuehrung>();
            var e = await s.ServiceProvider.GetRequiredService<VertretungDienst>().MeldenAsync(a.Person, Abwesenheitsart.Krank, tag, tag, null, null);
            e.Folgeschritte.Hauptschritt!.Text.ShouldBe("Arbeitsaufträge hinterlegen");
        }

        await using (var s = umgebung.Als("konrektor"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<VertretungDienst>();
            var faelle = await dienst.OffeneFaelleAsync(tag);
            faelle.Count.ShouldBeGreaterThan(0);
            var ergebnis = await dienst.VorschlagErzeugenAsync(tag);
            lauf = ergebnis.Wert;
            var vorschlag = await dienst.VorschlagAsync(lauf);
            vorschlag.Count.ShouldBe(faelle.Count);
            vorschlag.ShouldAllBe(v => v.Begruendung.Length > 0);
            // Grundschule: kein ersatzloser Entfall, solange Personal frei ist
            vorschlag.Count(v => v.Art == Domain.Vertretung.Massnahmenart.Entfall).ShouldBe(0);
            (await dienst.DarfFreigebenAsync(lauf)).Erlaubt.ShouldBeTrue();
            var folge = await dienst.FreigebenAsync(lauf);
            folge.Meldung.ShouldContain("Stand 1");
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
            var stunden = await plan.TagesplanAsync(umgebung.Demo.SchuleId, tag);
            stunden.Count(x => x.Massnahme is not null).ShouldBeGreaterThan(0);
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Postausgangseintrag>().CountAsync(p => p.Betreff == "Vertretungsplan geändert")).ShouldBeGreaterThan(0);
            (await s.ServiceProvider.GetRequiredService<VertretungDienst>().OffeneFaelleAsync(tag)).ShouldBeEmpty();
            // F7: Sekretariat sieht die Art (erfasst sie), eine Lehrkraft nicht
            (await s.ServiceProvider.GetRequiredService<VertretungDienst>().AbwesenheitenAsync(tag)).ShouldContain(z => z.Art == "Krank");
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            (await s.ServiceProvider.GetRequiredService<VertretungDienst>().AbwesenheitenAsync(tag)).ShouldAllBe(z => z.Art == null);
        }
    }

    [Fact]
    public async Task W1_Krankmeldung_Vorbelegung_Erfassung_Fehlzeit_entschuldigt()
    {
        // Unabhängig von der Reihenfolge: Montagmorgen, Erfassungszeit der Vorgänge passend zur Uhr (andere Tests stellen die Uhr vor)
        umgebung.Zeit.AdjustTime(Testumgebung.Startzeit);
        Vorgaenge.UhrZuruecksetzen(umgebung.Zeit);
        var mia = umgebung.Demo.Personen["mia"];
        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var folge = await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([mia], Montag, Montag, null, "Fieber");
            folge.Meldung.ShouldContain("Mia");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
            var klassenbuch = s.ServiceProvider.GetRequiredService<KlassenbuchDienst>();
            var stunde = (await plan.TagesplanAsync(umgebung.Demo.SchuleId, Montag)).Where(x => x.Lerngruppen.Contains(umgebung.Demo.Klassen["2b"])).OrderBy(x => x.Stunde).First();
            var liste = await klassenbuch.ListeAsync(stunde.StundeninstanzId, Montag);
            liste.Zeilen.Single(z => z.PersonId == mia).Vorbelegung.ShouldBe("krank gemeldet");
            umgebung.Zeit.AdjustTime(Schulzeit.AlsUtc(Montag, stunde.Beginn).AddMinutes(5));
            await klassenbuch.ErfassenAsync(stunde.StundeninstanzId, Montag, [new Abweichung(mia, Beobachtungsart.Abwesend)]);
            var fehl = await klassenbuch.FehlzeitenAsync(mia, Montag, Montag);
            fehl.ShouldNotBeEmpty();
            fehl.First().Ergebnis.Bewertung.ShouldBe(Fehlzeitbewertung.Entschuldigt);
        }

        umgebung.Zeit.AdjustTime(Testumgebung.Startzeit);
    }

    [Fact]
    public async Task Nachfrage_bei_unerklaertem_Fehlen_einmal_je_Tag_und_schliesst_mit_Krankmeldung()
    {
        var noah = umgebung.Demo.Personen["noah"];
        var tag = Montag;
        await using (var s = umgebung.Als("konrektor"))
        {
            var plan = s.ServiceProvider.GetRequiredService<StundenplanDienst>();
            var stunde = (await plan.TagesplanAsync(umgebung.Demo.SchuleId, tag)).Where(x => x.Lerngruppen.Contains(umgebung.Demo.Klassen["1a"]) && x.Stunde <= 2)
                .OrderBy(x => x.Stunde).First();
            umgebung.Zeit.AdjustTime(Schulzeit.AlsUtc(tag, stunde.Beginn).AddMinutes(1));
            await s.ServiceProvider.GetRequiredService<KlassenbuchDienst>().ErfassenAsync(stunde.StundeninstanzId, tag, [new Abweichung(noah, Beobachtungsart.Abwesend)]);
        }

        umgebung.Zeit.AdjustTime(Schulzeit.AlsUtc(tag, new TimeOnly(9, 40)));
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<Nachfrage>().PruefenAsync(umgebung.Demo.SchuleId)).ShouldBeGreaterThanOrEqualTo(1);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<Nachfrage>().PruefenAsync(umgebung.Demo.SchuleId)).ShouldBe(0, "nur einmal je Person und Tag");
        }

        await using (var s = umgebung.Als("mutter-noah", kanal: Kanal.Elternportal))
        {
            var posteingang = await s.ServiceProvider.GetRequiredService<KommunikationDienst>().PosteingangAsync();
            posteingang.ShouldContain(p => p.Nachricht.IstNachfrage && p.KindId == noah);
            await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([noah], tag, tag, null, null);
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var offen = await s.ServiceProvider.GetRequiredService<AufgabenDienst>().MeineAsync();
            offen.ShouldNotContain(a => a.Aufgabe.Regel == Aufgabenregeln.UnerklaertesFehlen && a.Aufgabe.BezugId == noah);
            var auto = await s.ServiceProvider.GetRequiredService<AufgabenDienst>().HeuteAutomatischAsync();
            auto.ShouldContain(g => g.Regel == "Nachfrage bei unerklärtem Fehlen");
        }

        umgebung.Zeit.AdjustTime(Testumgebung.Startzeit);
    }

    [Fact]
    public async Task Elternbrief_mit_Regel_alle_Wechselmodell_und_Bestaetigungsstand()
    {
        Guid nachricht;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<KommunikationDienst>();
            nachricht = await dienst.EntwurfAsync("Wandertag am Freitag", "Bitte festes Schuhwerk und Proviant mitgeben.",
                [new Nachrichtenziel { Art = Zielart.Lerngruppe, LerngruppeId = umgebung.Demo.Klassen["2b"] }], Wichtigkeit.Wichtig,
                Domain.Kommunikation.Bestaetigungsregel.AlleSorgeberechtigten, Bestaetigungsart.Gelesen, Montag.AddDays(4), 2);
            var vorschau = await dienst.VorschauAsync(nachricht);
            vorschau.Kinder.ShouldBeGreaterThan(20);
            (vorschau.Portal + vorschau.Mail + vorschau.Papier).ShouldBe(vorschau.Empfaenger);
            vorschau.Portal.ShouldBeGreaterThan(0);
            // Nachrichten bleiben im System und werden ohne Zertifikat versendet (Klaus, 23.11.2026)
            await dienst.VersendenAsync(nachricht);
            (await Should.ThrowAsync<FachlicherFehler>(() => dienst.VersendenAsync(nachricht))).Grundcode.ShouldBe("SCHON_VERSENDET");
        }

        var mia = umgebung.Demo.Personen["mia"];
        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            await s.ServiceProvider.GetRequiredService<KommunikationDienst>().BestaetigenAsync(nachricht, mia, "gelesen");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await s.ServiceProvider.GetRequiredService<KommunikationDienst>().StandAsync(nachricht)).Single(x => x.KindId == mia).Stand.ShouldBe(Bestaetigungsstand.Teilweise);
        }

        await using (var s = umgebung.Als("vater-mia", kanal: Kanal.Elternportal))
        {
            var eingang = await s.ServiceProvider.GetRequiredService<KommunikationDienst>().PosteingangAsync();
            eingang.Single(e => e.Nachricht.Id == nachricht).AndereAntworten.ShouldContain(a => a.Contains("Julia"));
            await s.ServiceProvider.GetRequiredService<KommunikationDienst>().BestaetigenAsync(nachricht, mia, "gelesen");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await s.ServiceProvider.GetRequiredService<KommunikationDienst>().StandAsync(nachricht)).Single(x => x.KindId == mia).Stand.ShouldBe(Bestaetigungsstand.Erfuellt);
        }
    }

    [Fact]
    public async Task Beurlaubung_vor_Ferien_entscheidet_die_Schulleitung_mit_persoenlicher_Signatur()
    {
        var ben = umgebung.Demo.Personen["ben"];
        Guid antrag;
        await using (var s = umgebung.Als("mutter-ben", kanal: Kanal.Elternportal))
        {
            var e = await s.ServiceProvider.GetRequiredService<KommunikationDienst>().BeurlaubungBeantragenAsync(ben, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 22), "Familienfeier", null);
            antrag = e.Wert;
            e.Folgeschritte.Meldung.ShouldContain("Schulleitung");
        }

        await using (var s = umgebung.Als("konrektor"))
        {
            await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<KommunikationDienst>().BeurlaubungBescheidVorbereitenAsync(antrag, true, "ok"));
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<KommunikationDienst>();
            var (dok, pruefwert) = await dienst.BeurlaubungBescheidVorbereitenAsync(antrag, true, "Familienfeier, Ausnahme vor den Ferien");
            var (zert, schluessel) = await ZertifikatAsync(s);
            var folge = await dienst.BeurlaubungEntscheidenAsync(antrag, true, "Familienfeier, Ausnahme vor den Ferien", dok, zert,
                schluessel.SignData(Convert.FromHexString(pruefwert), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
            folge.Meldung.ShouldContain("Genehmigt");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var sig = await db.Q<Domain.Dokumente.Signatur>().SingleAsync(x => x.GegenstandId == dok);
            var pruefung = await s.ServiceProvider.GetRequiredService<Signaturdienst>().PruefenAsync(sig.Id, pruefwert);
            pruefung!.Gueltig.ShouldBeTrue();
            pruefung.Funktion.ShouldBe("Schulleitung");
            schluessel.Dispose();
        }

        await using (var s = umgebung.Als("sekretariat"))
        {
            var erkl = await s.ServiceProvider.GetRequiredService<KlassenbuchDienst>().ErklaerungenAsync([ben], new DateOnly(2026, 12, 21), 1);
            erkl[ben].ShouldContain(e => e.Text == "beurlaubt");
        }
    }

    /// <summary>Wie der Browser: Schlüssel erzeugen, Besitznachweis signieren, Zertifikat ausstellen lassen.</summary>
    internal static async Task<(Guid Zertifikat, ECDsa Schluessel)> ZertifikatAsync(AsyncServiceScope s)
    {
        var a = s.ServiceProvider.GetRequiredService<Ausfuehrung>();
        var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var nachweis = k.SignData(Encoding.UTF8.GetBytes(Signaturdienst.Herausforderung(a.Person, a.Heute)), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var z = await s.ServiceProvider.GetRequiredService<Signaturdienst>().AusstellenAsync(k.ExportSubjectPublicKeyInfo(), nachweis, "Testgerät");
        return (z.Wert.Id, k);
    }
}
