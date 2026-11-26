using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Video;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Videoraum je Lerngruppe (FA-1404): ohne Anbindung erklärt gesperrt, Lehrkraft moderiert, Eltern nehmen teil, Token signiert.</summary>
[Collection("Organisation")]
public sealed class VideoTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Lehrkraft_moderiert_Eltern_nehmen_teil_Fremde_nicht_Token_ist_signiert()
    {
        var klasse = umgebung.Demo.Klassen["2b"];
        var optionen = umgebung.Dienste.GetRequiredService<Videooptionen>();
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            optionen.Adresse = null;
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<VideoDienst>().BetretenAsync(klasse))).Grundcode.ShouldBe("NICHT_ANGEBUNDEN");
        }

        optionen.Adresse = "https://video.example.org";
        optionen.AppId = "schulperfekt";
        optionen.Geheimnis = "test-geheimnis-nur-fuer-tests-0123456789";
        try
        {
            string raum;
            await using (var s = umgebung.Als("lehrkraft-lor"))
            {
                var v = s.ServiceProvider.GetRequiredService<VideoDienst>();
                (await v.RaeumeAsync()).Single(r => r.LerngruppeId == klasse).Moderation.ShouldBeTrue();
                var z = await v.BetretenAsync(klasse);
                z.Moderation.ShouldBeTrue();
                z.Adresse.ShouldStartWith($"https://video.example.org/{z.Raum}?jwt=");
                raum = z.Raum;
                var teile = z.Adresse.Split("?jwt=")[1].Split('.');
                var erwartet = Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(optionen.Geheimnis), Encoding.ASCII.GetBytes($"{teile[0]}.{teile[1]}")))
                    .TrimEnd('=').Replace('+', '-').Replace('/', '_');
                teile[2].ShouldBe(erwartet);
                var inhalt = JsonDocument.Parse(Convert.FromBase64String(teile[1].Replace('-', '+').Replace('_', '/').PadRight((teile[1].Length + 3) / 4 * 4, '='))).RootElement;
                inhalt.GetProperty("room").GetString().ShouldBe(raum);
                inhalt.GetProperty("moderator").GetBoolean().ShouldBeTrue();
                inhalt.GetRawText().ShouldNotContain("@", Case.Sensitive, "keine E-Mail-Adresse im Token");
            }

            await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
            {
                var z = await s.ServiceProvider.GetRequiredService<VideoDienst>().BetretenAsync(klasse);
                z.Moderation.ShouldBeFalse();
                z.Raum.ShouldBe(raum, "derselbe Raum für alle");
            }

            await using (var s = umgebung.Als("hausmeister"))
            {
                (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<VideoDienst>().BetretenAsync(klasse))).Grundcode.ShouldBe("KEIN_RECHT");
            }
        }
        finally
        {
            optionen.Adresse = null;
        }
    }
}
