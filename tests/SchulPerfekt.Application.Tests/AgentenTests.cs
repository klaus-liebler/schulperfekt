using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Kommunikation;
using SchulPerfekt.Application.Statistik;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Aufgaben;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Statistik;
using SchulPerfekt.Fachregeln;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>SmartStatistics: KI-Agenten über OAuth 2.1 mit PKCE (nur freigegebene Clients) und Live-Trigger mit Freigabe (FA-2207, FA-1711).</summary>
[Collection("Organisation")]
public sealed class AgentenTests(OrganisationUmgebung umgebung)
{
    private static (string Verifier, string Challenge) Pkce()
    {
        var verifier = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return (verifier, challenge);
    }

    [Fact]
    public async Task Nur_freigegebene_Clients_mit_PKCE_bekommen_eine_widerrufbare_Sitzung_im_Namen_der_Person()
    {
        const string adresse = "http://localhost:33418/callback";
        string clientId;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<AgentenDienst>().ClientAnlegenAsync("x", [adresse]))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("systemverwaltung"))
        {
            clientId = await s.ServiceProvider.GetRequiredService<AgentenDienst>().ClientAnlegenAsync("Claude Desktop", [adresse]);
        }

        var (verifier, challenge) = Pkce();
        string code;
        Guid person;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<AgentenDienst>();
            person = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>().Person;
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AutorisierenAsync(clientId, "https://boese.example/", challenge, "S256"))).Grundcode.ShouldBe("ADRESSE_UNBEKANNT");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AutorisierenAsync("sc-unbekannt", adresse, challenge, "S256"))).Grundcode.ShouldBe("CLIENT_UNBEKANNT");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AutorisierenAsync(clientId, adresse, challenge, "plain"))).Grundcode.ShouldBe("PKCE");
            code = await d.AutorisierenAsync(clientId, adresse, challenge, "S256");
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var d = s.ServiceProvider.GetRequiredService<AgentenDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.TokenAsync(code, "falsch-" + verifier, clientId, adresse))).Grundcode.ShouldBe("invalid_grant");
        }

        string token;
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            var d = s.ServiceProvider.GetRequiredService<AgentenDienst>();
            (token, var sekunden) = await d.TokenAsync(code, verifier, clientId, adresse);
            sekunden.ShouldBe(8 * 3600);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.TokenAsync(code, verifier, clientId, adresse))).Grundcode.ShouldBe("invalid_grant", "Code nur einmal");
            var k = (await d.SitzungAsync(token)).ShouldNotBeNull();
            k.PersonId.ShouldBe(person);
            k.SchuleId.ShouldBe(umgebung.Demo.SchuleId);
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Agentensitzung>().AnyAsync(x => x.TokenPruefwert == token)).ShouldBeFalse("Token nur als Prüfwert gespeichert");
        }

        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<AgentenDienst>();
            var sitzung = (await d.MeineSitzungenAsync()).First(x => x.Aktiv);
            await d.WiderrufenAsync(sitzung.Id);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<AgentenDienst>().SitzungAsync(token)).ShouldBeNull("widerrufen");
        }
    }

    [Fact]
    public async Task Live_Trigger_laeuft_erst_nach_Freigabe_und_legt_ab_Schwellwert_eine_Aufgabe_an()
    {
        var heute = Schulzeit.Heute(umgebung.Zeit);
        Guid abo;
        await using (var s = umgebung.Als("schulleitung"))
        {
            var d = s.ServiceProvider.GetRequiredService<SmartStatistikDienst>();
            var id = await d.SpeichernAsync("Fehltage heute", new Statistikbeschreibung("fehltage", ["jahrgang"], new Dictionary<string, IReadOnlyList<string>>(), heute, heute),
                false, true);
            var a = s.ServiceProvider.GetRequiredService<StatistikaboDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => a.VorschlagenAsync(id, "Tabelle.Geaendert", Abowirkung.Nachfuehren, null, null))).Grundcode.ShouldBe("EREIGNIS_UNBEKANNT");
            abo = await a.VorschlagenAsync(id, Kern.Ereignisarten.SchuelerabwesenheitGemeldet, Abowirkung.Aufgabe, 1, "Schulleitung");
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<StatistikaboDienst>().FreigebenAsync(abo))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        async Task KrankAsync(int index)
        {
            Guid kind;
            await using (var s = umgebung.Als("lehrkraft-lor"))
            {
                kind = (await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(umgebung.Demo.Klassen["4a"], heute))[index];
            }

            await using (var s = umgebung.Als("sekretariat"))
            {
                await s.ServiceProvider.GetRequiredService<KommunikationDienst>().KrankmeldenAsync([kind], heute, heute, null, "Live-Trigger-Test");
            }

            await umgebung.HintergrundAsync();
        }

        async Task<int> AufgabenAsync()
        {
            await using var s = umgebung.Dienste.CreateAsyncScope();
            return await s.ServiceProvider.GetRequiredService<Datenbank>().Q<Aufgabe>().CountAsync(x => x.Regel == "SmartStatistics");
        }

        await KrankAsync(0);
        (await AufgabenAsync()).ShouldBe(0, "ohne Freigabe läuft nichts");

        await using (var s = umgebung.Als("schulleitung"))
        {
            await s.ServiceProvider.GetRequiredService<StatistikaboDienst>().FreigebenAsync(abo);
        }

        // die Summe zählt erst ab 5 Kindern (Mindestzellgröße) – vorher entsteht auch keine Aufgabe
        for (var i = 1; i <= 5; i++)
        {
            await KrankAsync(i);
        }

        (await AufgabenAsync()).ShouldBe(1);
        await KrankAsync(6);
        (await AufgabenAsync()).ShouldBe(1, "höchstens eine Aufgabe je Tag");

        await using (var s = umgebung.Als("schulleitung"))
        {
            var a = s.ServiceProvider.GetRequiredService<StatistikaboDienst>();
            (await a.AbosAsync()).Single(x => x.Id == abo).Aktiv.ShouldBeTrue();
            await a.AbschaltenAsync(abo);
            (await a.AbosAsync()).Single(x => x.Id == abo).Aktiv.ShouldBeFalse();
            var db = s.ServiceProvider.GetRequiredService<Datenbank>();
            (await db.Q<Statistiklauf>().CountAsync(l => l.StatistikId != null && l.PersonId == null)).ShouldBeGreaterThan(0, "Automatik-Läufe stehen im Protokoll");
        }
    }
}
