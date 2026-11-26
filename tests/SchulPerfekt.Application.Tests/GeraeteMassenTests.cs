using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Infrastructure.Hintergrund;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Massenaktionen der Geräteverwaltung (FA-1529 bis FA-1534): Vorschau, Bestätigung, Vier-Augen-Freigabe, Wellen, Lieferung, Last.</summary>
[Collection("Last")]
public sealed class GeraeteMassenTests(LastUmgebung umgebung)
{
    private async Task<int> AlleWellenAsync()
    {
        var fabrik = umgebung.Dienste.GetRequiredService<IServiceScopeFactory>();
        var summe = 0;
        for (var i = 0; i < 100 && await Massenauftraege.EinmalAsync(fabrik) is var n && n > 0; i++)
        {
            summe += n;
        }

        await Massenauftraege.EinmalAsync(fabrik); // Abschluss vermerken
        return summe;
    }

    [Fact]
    public async Task Abgaenger_Geraete_zuruecknehmen_mit_Zahl_Vier_Augen_und_Wellen()
    {
        Massenvorschau vorschau;
        Guid auftrag;
        var filter = new Geraetefilter(NurAbgaenger: true);
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var d = s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>();
            (await d.WechselvorschlagAsync()).Geraete.Count.ShouldBe(24, "Leihgeräte der vierten Klassen");
            vorschau = await d.VorschauAsync(Massenaktion.Rueckgabe, filter);
            vorschau.Moeglich.ShouldBe(24);
            vorschau.VierAugen.ShouldBeTrue("unumkehrbar und ab 20 Geräten");
            vorschau.Satz.ShouldStartWith("24 Geräte werden zurückgenommen und zurückgesetzt");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AnlegenAsync(Massenaktion.Rueckgabe, filter, 23))).Grundcode.ShouldBe("ZAHL_FALSCH");
            auftrag = await d.AnlegenAsync(Massenaktion.Rueckgabe, filter, 24);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.FreigebenAsync(auftrag, true))).Grundcode.ShouldBe("VIER_AUGEN");
        }

        (await AlleWellenAsync()).ShouldBe(0, "ohne Freigabe läuft nichts");

        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>();
            (await d.AuftraegeAsync()).Single(a => a.Id == auftrag).DarfFreigeben.ShouldBeTrue();
            await d.FreigebenAsync(auftrag, true);
        }

        (await AlleWellenAsync()).ShouldBe(24);
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var d = s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>();
            var stand = (await d.AuftraegeAsync()).Single(a => a.Id == auftrag);
            stand.Erteilt.ShouldBe(24, "Befehle warten auf die Geräte");
            (await d.WechselvorschlagAsync()).Geraete.ShouldBeEmpty("Zuordnungen beendet");
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var befehle = await db.Q<Geraetebefehl>().Where(b => b.Art == Geraetebefehlsart.Zuruecksetzen && b.Ausgefuehrt == null).ToListAsync();
            befehle.Count.ShouldBeGreaterThanOrEqualTo(24);

            // die Geräte melden sich und quittieren
            foreach (var b in befehle)
            {
                b.Ausgefuehrt = DateTimeOffset.UtcNow;
            }

            await db.SaveChangesAsync();
        }

        await AlleWellenAsync();
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var d = s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>();
            var stand = (await d.AuftraegeAsync()).Single(a => a.Id == auftrag);
            (stand.Status, stand.Erledigt).ShouldBe((Massenauftragsstatus.Abgeschlossen, 24));
            GeraeteMassenDienst.Csv(await d.BerichtAsync(auftrag)).Split('\n').Length.ShouldBeGreaterThan(24);
        }
    }

    [Fact]
    public async Task Lieferung_mit_einem_QR_Code_richtet_viele_Geraete_selbst_ein()
    {
        Guid lieferung, koffer;
        Einrichtungsauftrag code;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var d = s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>();
            koffer = await d.KofferAnlegenAsync("Koffer Lieferung Test");
            (lieferung, var n) = await d.LieferungAsync("LS-4711", "Testtablet", Plattform.Android, Eigentumsmodell.Schulgeraet, koffer, null,
                "Seriennummer;Inventarnummer\nSN-A1\nSN-A2;INV-TEST-2\nSN-A3", "TST");
            n.ShouldBe(3);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.LieferungAsync("LS-2", "x", Plattform.Android, Eigentumsmodell.Schulgeraet, koffer, null, "SN-A1")))
                .Grundcode.ShouldBe("DOPPELT");
            (await d.EtikettenAsync(lieferung)).Select(e => e.Inventarnummer).ShouldBe(["INV-TEST-2", "TST-00001", "TST-00002"]);
            code = await s.ServiceProvider.GetRequiredService<GeraeteDienst>().LieferungscodeAsync(lieferung);
        }

        Einrichtungsanfrage Anfrage(ECDsa k, string sn) => new(code.Code, Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()),
            Convert.ToBase64String(k.SignData(Encoding.UTF8.GetBytes(GeraeteDienst.Herausforderung(code.Code)), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)),
            sn, "15", "0.1.0");
        foreach (var sn in new[] { "SN-A1", "SN-A2", "SN-A3" })
        {
            await using var s = umgebung.Dienste.CreateAsyncScope();
            using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            await s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtenAsync(Anfrage(k, sn));
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtenAsync(Anfrage(k, "FREMD-1"))))
                .Grundcode.ShouldBe("NICHT_ERWARTET");
        }

        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var d = s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>();
            var (zeilen, _) = await d.AuswahlAsync(new Geraetefilter(PoolId: koffer));
            zeilen.Select(z => z.Inventarnummer).Order().ShouldBe(["INV-TEST-2", "TST-00001", "TST-00002"]);
            zeilen.ShouldAllBe(z => z.Eingerichtet && z.Modell == "Testtablet");
            (await d.LieferungenAsync()).Single(l => l.Id == lieferung).Eingerichtet.ShouldBe(3);
            (await d.AuswahlAsync(new Geraetefilter(Liste: "INV-TEST-2\nGIBTSNICHT"))).NichtGefunden.ShouldBe(["GIBTSNICHT"]);
        }
    }

    [Fact]
    public async Task Fuenfhundert_Geraete_sind_in_Sekunden_angestossen()
    {
        Guid koffer;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            var a = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
            koffer = await s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>().KofferAnlegenAsync("Lasttest 500");
            var v = s.ServiceProvider.GetRequiredService<Kern.Vorgaenge>().Neu("Lasttest: 500 simulierte Geräte");
            for (var i = 0; i < 500; i++)
            {
                var g = new Geraet
                {
                    SchuleId = a.Schule, Bezeichnung = $"SIM-{i:D3}", Inventarnummer = $"SIM-{i:D3}", Seriennummer = $"SIM{i:D6}", Modell = "Simulation",
                    TokenPruefwert = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)), LetzterKontakt = a.Jetzt,
                };
                db.Add(g);
                db.Add(Zeitachse.Erfassen(new Geraetezuordnung { GeraetId = g.Id, GeraetepoolId = koffer }, a.Heute, null, v));
            }

            await db.SaveChangesAsync();
        }

        var uhr = Stopwatch.StartNew();
        Guid auftrag;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var d = s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>();
            var filter = new Geraetefilter(PoolId: koffer);
            var vorschau = await d.VorschauAsync(Massenaktion.Sperren, filter);
            vorschau.Moeglich.ShouldBe(500);
            vorschau.VierAugen.ShouldBeFalse("Sperren ist umkehrbar");
            auftrag = await d.AnlegenAsync(Massenaktion.Sperren, filter, 500, "Bitte Tablet in den Koffer legen.");
        }

        var vorbereitet = uhr.Elapsed;
        (await AlleWellenAsync()).ShouldBe(500);
        uhr.Stop();
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var stand = (await s.ServiceProvider.GetRequiredService<GeraeteMassenDienst>().AuftraegeAsync()).Single(x => x.Id == auftrag);
            stand.Erteilt.ShouldBe(500);
        }

        // Ziel: 500 Geräte in Minuten angestoßen – gemessen werden Vorschau, Anlegen und alle Wellen (10 × 50)
        uhr.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(60), $"Vorschau und Anlegen {vorbereitet.TotalSeconds:0.0} s, gesamt {uhr.Elapsed.TotalSeconds:0.0} s");
    }
}
