using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Dateien;
using SchulPerfekt.Application.Lernen;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Dateien;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Lernen;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Werkzeug-Rahmen (FA-1427 ff.): gehostete Werkzeuge mit Stand beim Kind, LTI 1.3 mit Pseudonym und signiertem id_token.</summary>
[Collection("Organisation")]
public sealed class WerkzeugTests(OrganisationUmgebung umgebung)
{
    private AsyncServiceScope AlsKind(Guid kind)
    {
        var scope = umgebung.Dienste.CreateAsyncScope();
        var a = scope.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>();
        (a.PersonId, a.SchuleId) = (kind, umgebung.Demo.SchuleId);
        return scope;
    }

    private async Task<Guid> AppAsync(string name, Einbindung art, bool av)
    {
        await using var s = umgebung.Als("systemverwaltung");
        var d = s.ServiceProvider.GetRequiredService<LernappDienst>();
        var id = await d.AufnehmenAsync(name, "Test", "https://werkzeug.example/" + name.ToLowerInvariant());
        if (art == Einbindung.Lti13)
        {
            await s.ServiceProvider.GetRequiredService<WerkzeugDienst>().LtiEinrichtenAsync(id, "client-42", "dep-1", "https://werkzeug.example/login", "https://werkzeug.example/start");
        }
        else
        {
            await d.EinbindenAsync(id, art);
        }

        await d.FreigebenAsync(id, av, false, 1);
        return id;
    }

    [Fact]
    public async Task GeoGebra_Stand_liegt_beim_Kind_und_die_Lehrkraft_sieht_die_Abgabe()
    {
        var app = await AppAsync("GeoGebra-Test", Einbindung.GeoGebra, av: false);
        var klasse2b = umgebung.Demo.Klassen["2b"];
        Guid einsatz, kind;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var w = s.ServiceProvider.GetRequiredService<WerkzeugDienst>();
            (await w.VerfuegbarAsync()).ShouldContain(a => a.Id == app, "gehostet: ohne Vertrag zur Auftragsverarbeitung nutzbar");
            einsatz = await w.EinsetzenAsync(app, klasse2b, "Dreiecke", "Konstruiere ein gleichseitiges Dreieck.");
            kind = (await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, Schulzeit.Heute(umgebung.Zeit)))[0];
        }

        await using (var s = AlsKind(kind))
        {
            var w = s.ServiceProvider.GetRequiredService<WerkzeugDienst>();
            (await w.EinsaetzeAsync()).ShouldContain(e => e.Id == einsatz);
            var start = await w.OeffnenAsync(einsatz);
            start.Einbindung.ShouldBe(Einbindung.GeoGebra);
            start.Lehrkraft.ShouldBeFalse();
            start.HatStand.ShouldBeFalse();
            await w.SpeichernAsync(einsatz, "UEsDBBQ="u8.ToArray(), "application/vnd.geogebra.file");
            await w.SpeichernAsync(einsatz, "UEsDBBQ=zwei"u8.ToArray(), "application/vnd.geogebra.file");
            (await w.StandAsync(einsatz)).ShouldBe("UEsDBBQ=zwei"u8.ToArray());
            var d = s.ServiceProvider.GetRequiredService<DateiDienst>();
            var wurzel = (await d.WurzelnAsync()).First(o => o.Art == Ordnerart.Persoenlich);
            var ordner = (await d.InhaltAsync(wurzel.Id)).Unterordner.Single(o => o.Name == WerkzeugDienst.Ordnername);
            (await d.InhaltAsync(ordner.Id)).Dateien.ShouldContain(f => f.Name == "Dreiecke.ggb");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var w = s.ServiceProvider.GetRequiredService<WerkzeugDienst>();
            var abgaben = await w.AbgabenAsync(einsatz);
            var a = abgaben.Single(x => x.PersonId == kind);
            a.Zeitpunkt.ShouldNotBeNull();
            (await w.AbgabeAsync(einsatz, a.DateiversionId!.Value)).ShouldBe("UEsDBBQ=zwei"u8.ToArray());
            abgaben.Count(x => x.Zeitpunkt is null).ShouldBe(abgaben.Count - 1);
            await w.BeendenAsync(einsatz);
        }

        await using (var s = AlsKind(kind))
        {
            (await s.ServiceProvider.GetRequiredService<WerkzeugDienst>().EinsaetzeAsync()).ShouldNotContain(e => e.Id == einsatz, "beendet");
        }

        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<WerkzeugDienst>().AbgabenAsync(einsatz))).Grundcode.ShouldBe("KEIN_RECHT");
        }
    }

    [Fact]
    public async Task LTI_Start_liefert_signiertes_Token_mit_Pseudonym_und_nur_fuer_dieselbe_Person()
    {
        var ohneAv = await AppAsync("Extern-ohne-AV", Einbindung.Lti13, av: false);
        var app = await AppAsync("Extern-LTI", Einbindung.Lti13, av: true);
        var klasse2b = umgebung.Demo.Klassen["2b"];
        Guid einsatz, kind, anderes;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var w = s.ServiceProvider.GetRequiredService<WerkzeugDienst>();
            (await w.VerfuegbarAsync()).ShouldNotContain(a => a.Id == ohneAv, "extern nur mit Vertrag");
            einsatz = await w.EinsetzenAsync(app, klasse2b, "Lesetraining", "");
            var kinder = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, Schulzeit.Heute(umgebung.Zeit));
            (kind, anderes) = (kinder[1], kinder[2]);
        }

        Ltistart start;
        await using (var s = AlsKind(kind))
        {
            var w = s.ServiceProvider.GetRequiredService<WerkzeugDienst>();
            start = await w.LtiStartenAsync(einsatz);
            start.LoginAdresse.ShouldBe("https://werkzeug.example/login");
            start.Felder["client_id"].ShouldBe("client-42");
            var anfrage = new Dictionary<string, string>
            {
                ["scope"] = "openid", ["response_type"] = "id_token", ["response_mode"] = "form_post", ["prompt"] = "none", ["client_id"] = "client-42",
                ["redirect_uri"] = "https://werkzeug.example/start", ["login_hint"] = start.Felder["login_hint"], ["state"] = "abc", ["nonce"] = "n-1",
            };
            var antwort = await w.LtiAntwortenAsync(anfrage);
            antwort.State.ShouldBe("abc");
            antwort.Ziel.ShouldBe("https://werkzeug.example/start");

            // Signatur mit dem veröffentlichten Schlüssel prüfen
            var jwks = System.Text.Json.JsonSerializer.SerializeToElement(await w.JwksAsync()).GetProperty("keys")[0];
            using var rsa = RSA.Create();
            rsa.ImportParameters(new RSAParameters { Modulus = B64(jwks.GetProperty("n").GetString()!), Exponent = B64(jwks.GetProperty("e").GetString()!) });
            var claims = Ltitoken.Pruefen(antwort.IdToken, rsa).ShouldNotBeNull();
            claims.GetProperty("sub").GetString().ShouldBe("sc-" + Pseudonym.Kurz(kind, app));
            claims.GetProperty("nonce").GetString().ShouldBe("n-1");
            claims.GetProperty("aud").GetString().ShouldBe("client-42");
            claims.TryGetProperty("given_name", out _).ShouldBeFalse("Vorname nur mit Freigabe");
            claims.GetProperty("https://purl.imsglobal.org/spec/lti/claim/roles")[0].GetString()!.ShouldEndWith("#Learner");
            antwort.IdToken.ShouldNotContain(kind.ToString("N"));

            (await Should.ThrowAsync<FachlicherFehler>(() => w.LtiAntwortenAsync(new Dictionary<string, string>(anfrage) { ["redirect_uri"] = "https://boese.example/" })))
                .Grundcode.ShouldBe("LTI_ANFRAGE");
        }

        await using (var s = AlsKind(anderes))
        {
            var anfrage = new Dictionary<string, string>
            {
                ["scope"] = "openid", ["response_type"] = "id_token", ["response_mode"] = "form_post", ["client_id"] = "client-42",
                ["redirect_uri"] = "https://werkzeug.example/start", ["login_hint"] = start.Felder["login_hint"], ["nonce"] = "n-2",
            };
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<WerkzeugDienst>().LtiAntwortenAsync(anfrage)))
                .Grundcode.ShouldBe("LTI_ANMELDUNG", "fremder login_hint");
        }
    }

    private static byte[] B64(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}
