using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Eigene Geräteverwaltung (FA-1501 ff.): Einrichtung wie die Android-App (Keystore-Schlüssel, DER-Signatur), Befehle, Bericht, Rückgabe.</summary>
[Collection("Demoschule")]
public sealed class GeraeteTests(Testumgebung umgebung)
{
    private static Einrichtungsanfrage Anfrage(ECDsa schluessel, string code) => new(code, Convert.ToBase64String(schluessel.ExportSubjectPublicKeyInfo()),
        Convert.ToBase64String(schluessel.SignData(Encoding.UTF8.GetBytes(GeraeteDienst.Herausforderung(code)), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)),
        "EMU-0001", "16", "0.1.0");

    [Fact]
    public async Task Einrichtung_Befehle_Bericht_Rueckgabe_und_Zuruecksetzen()
    {
        Einrichtungsauftrag auftrag;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            auftrag = await s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtungscodeAsync("Tablet 2b-01", Eigentumsmodell.Schulgeraet);
            using var qr = JsonDocument.Parse(auftrag.QrInhalt);
            qr.RootElement.GetProperty("android.app.extra.PROVISIONING_DEVICE_ADMIN_COMPONENT_NAME").GetString().ShouldBe("de.schulperfekt.geraete/.Verwaltungsempfaenger");
            qr.RootElement.GetProperty("android.app.extra.PROVISIONING_ADMIN_EXTRAS_BUNDLE").GetProperty("code").GetString().ShouldBe(auftrag.Code);
        }

        // Geräte-App: Schlüssel im Keystore, Besitznachweis über die Herausforderung
        using var schluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Geraeteeinrichtung einrichtung;
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var dienst = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
            using var fremd = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var falsch = Anfrage(schluessel, auftrag.Code) with { OeffentlicherSchluessel = Convert.ToBase64String(fremd.ExportSubjectPublicKeyInfo()) };
            (await Should.ThrowAsync<FachlicherFehler>(() => dienst.EinrichtenAsync(falsch))).Grundcode.ShouldBe("BESITZNACHWEIS_UNGUELTIG");
            einrichtung = await dienst.EinrichtenAsync(Anfrage(schluessel, auftrag.Code));
        }

        // Zertifikat stammt von der Schul-CA und gehört zum Geräteschlüssel
        using (var zert = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(einrichtung.Zertifikat)))
        using (var ca = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(einrichtung.CaZertifikat)))
        {
            zert.Issuer.ShouldBe(ca.Subject);
            zert.PublicKey.ExportSubjectPublicKeyInfo().ShouldBe(schluessel.ExportSubjectPublicKeyInfo());
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtenAsync(Anfrage(schluessel, auftrag.Code))))
                .Grundcode.ShouldBe("CODE_VERBRAUCHT");
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GeraeteDienst>().AnmeldenAsync($"{einrichtung.GeraetId:N}.falsch")))
                .Grundcode.ShouldBe("GERAET_UNBEKANNT");
        }

        Geraeterichtlinie richtlinie;
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var dienst = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
            richtlinie = await dienst.RichtlinieAsync(await dienst.AnmeldenAsync(einrichtung.Token));
            richtlinie.Gesperrt.ShouldBeFalse();
            richtlinie.InstallierenAus.ShouldBeTrue();
            richtlinie.Befehle.ShouldBeEmpty();
        }

        // Sekretariat sperrt und setzt Prüfungsmodus; Fernlöschen ist eine Freigabe und bleibt dem Sekretariat verwehrt
        await using (var s = umgebung.Als("sekretariat"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
            await dienst.BefehlAsync(einrichtung.GeraetId, Geraetebefehlsart.Sperren, "Bitte im Sekretariat melden.", null);
            await dienst.BefehlAsync(einrichtung.GeraetId, Geraetebefehlsart.Pruefungsmodus, "de.schulperfekt.geraete", null);
            (await dienst.DarfLoeschenAsync()).Erlaubt.ShouldBeFalse();
            await Should.ThrowAsync<FachlicherFehler>(() => dienst.BefehlAsync(einrichtung.GeraetId, Geraetebefehlsart.Zuruecksetzen, null, null));
            var zeile = (await dienst.UebersichtAsync()).Single(z => z.GeraetId == einrichtung.GeraetId);
            zeile.Gesperrt.ShouldBeTrue();
            zeile.OffeneBefehle.ShouldBe(2);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var dienst = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
            var g = await dienst.AnmeldenAsync(einrichtung.Token);
            var neu = await dienst.RichtlinieAsync(g);
            neu.Gesperrt.ShouldBeTrue();
            neu.Sperrtext.ShouldBe("Bitte im Sekretariat melden.");
            neu.Pruefungsmodus.ShouldBeTrue();
            neu.KameraAus.ShouldBeTrue();
            neu.Pruefwert.ShouldNotBe(richtlinie.Pruefwert);
            var danach = await dienst.BerichtAsync(g, new Geraetebericht(neu.Pruefwert, true, true, true, "16", "0.1.0", neu.Befehle.Select(b => b.BefehlId).ToList()));
            danach.Befehle.ShouldBeEmpty();
        }

        // Ausgabe an Mia, Rückgabe → Zurücksetzen; nach der Quittung gilt das Token nicht mehr
        await using (var s = umgebung.Als("sekretariat"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
            await dienst.ZuordnenAsync(einrichtung.GeraetId, umgebung.Demo.Personen["mia"], Schulzeit.Heute(umgebung.Zeit).AddDays(-7));
            var zeile = (await dienst.UebersichtAsync()).Single(z => z.GeraetId == einrichtung.GeraetId);
            zeile.Person.ShouldNotBeNull().ShouldContain("Mia");
            zeile.Abweichungen.ShouldBeEmpty();
            await dienst.RueckgabeAsync(einrichtung.GeraetId);
            (await dienst.UebersichtAsync()).Single(z => z.GeraetId == einrichtung.GeraetId).PersonId.ShouldBeNull();
            await Should.ThrowAsync<FachlicherFehler>(() => dienst.RueckgabeAsync(einrichtung.GeraetId));
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var dienst = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
            var g = await dienst.AnmeldenAsync(einrichtung.Token);
            var r = await dienst.RichtlinieAsync(g);
            var reset = r.Befehle.ShouldHaveSingleItem();
            reset.Art.ShouldBe(Geraetebefehlsart.Zuruecksetzen);
            await dienst.BerichtAsync(g, new Geraetebericht(r.Pruefwert, true, true, true, "16", "0.1.0", [reset.BefehlId]));
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GeraeteDienst>().AnmeldenAsync(einrichtung.Token));
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Geraetezuordnung>().CountAsync(z => z.GeraetId == einrichtung.GeraetId)).ShouldBeGreaterThan(0);
        }
    }

    [Fact]
    public async Task Privatgeraet_kann_nicht_ganz_gesperrt_werden_und_Lehrkraft_verwaltet_keine_Geraete()
    {
        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtungscodeAsync("Mein Handy", Eigentumsmodell.Privatgeraet));
        }

        Einrichtungsauftrag auftrag;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            auftrag = await s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtungscodeAsync("BYOD Test", Eigentumsmodell.Privatgeraet);
        }

        using var schluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Geraeteeinrichtung e;
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            e = await s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtenAsync(Anfrage(schluessel, auftrag.Code));
        }

        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var dienst = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
            var f = await Should.ThrowAsync<FachlicherFehler>(() => dienst.BefehlAsync(e.GeraetId, Geraetebefehlsart.Sperren, null, null));
            f.Grundcode.ShouldBe("NUR_SCHULBEREICH");
            (await dienst.BefehlAsync(e.GeraetId, Geraetebefehlsart.Zuruecksetzen, null, "Verlust gemeldet")).Meldung.ShouldContain("zurückgesetzt");
        }
    }
}
