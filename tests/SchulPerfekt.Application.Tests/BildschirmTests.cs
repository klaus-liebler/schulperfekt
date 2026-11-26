using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Geraete;
using SchulPerfekt.Application.Stundenplan;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Geraete;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Bildschirmübertragung in beide Richtungen (FA-1526) mit den Schutzregeln aus FA-1528.</summary>
[Collection("Stunden")]
public sealed class BildschirmTests(StundenUmgebung umgebung)
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 0xFF, 0xD9];
    private static readonly byte[] JpegZwei = [0xFF, 0xD8, 0xFF, 0xE0, 9, 9, 9, 0xFF, 0xD9];

    private async Task<(Guid Id, string Token)> GeraetAsync(string name, Guid kind)
    {
        Einrichtungsauftrag auftrag;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            auftrag = await s.ServiceProvider.GetRequiredService<GeraeteDienst>().EinrichtungscodeAsync(name, Eigentumsmodell.Schulgeraet);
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

    private async Task<T> AlsGeraetAsync<T>(string token, Func<GeraeteDienst, BildschirmDienst, Geraet, Task<T>> aktion)
    {
        await using var s = umgebung.Dienste.CreateAsyncScope();
        var gd = s.ServiceProvider.GetRequiredService<GeraeteDienst>();
        return await aktion(gd, s.ServiceProvider.GetRequiredService<BildschirmDienst>(), await gd.AnmeldenAsync(token));
    }

    [Fact]
    public async Task Ansehen_Weitergeben_Zeigen_Beenden_nur_in_der_eigenen_Stunde()
    {
        var klasse2b = umgebung.Demo.Klassen["2b"];
        var mia = umgebung.Demo.Personen["mia"];
        Guid anderesKind;
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            var mitglieder = await s.ServiceProvider.GetRequiredService<StundenplanDienst>().MitgliederAsync(klasse2b, Schulzeit.Heute(umgebung.Zeit));
            anderesKind = mitglieder.First(m => m != mia);
        }

        var tabletMia = await GeraetAsync("Tablet 2b-11", mia);
        var tabletAnders = await GeraetAsync("Tablet 2b-12", anderesKind);

        // vor der Stunde (07:30 Uhr): nicht erlaubt
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            (await Should.ThrowAsync<FachlicherFehler>(() => s.ServiceProvider.GetRequiredService<BildschirmDienst>().AnsehenAsync(klasse2b, [tabletMia.Id])))
                .Grundcode.ShouldBe("KEINE_STUNDE");
        }

        // Montag 08:10 Uhr: 1. Stunde Deutsch in der 2b bei Katrin Lorenz
        umgebung.Zeit.SetUtcNow(new DateTimeOffset(2026, 11, 23, 7, 10, 0, TimeSpan.Zero));
        Guid ansehen;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<BildschirmDienst>();
            (await d.StundenJetztAsync()).ShouldContain(x => x.LerngruppeId == klasse2b);
            (await d.GeraeteAsync(klasse2b)).Count(g => g.Eingerichtet).ShouldBeGreaterThanOrEqualTo(2);
            ansehen = await d.AnsehenAsync(klasse2b, [tabletMia.Id, tabletAnders.Id]);
        }

        // andere Lehrkraft ohne Stunde in der 2b: ohne Begründung nicht, fremde Übertragungen nie sehen
        await using (var s = umgebung.Als("lehrkraft-bra"))
        {
            var d = s.ServiceProvider.GetRequiredService<BildschirmDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.AnsehenAsync(klasse2b, [tabletMia.Id]))).Grundcode.ShouldBe("KEINE_STUNDE");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.LehrkraftHolenAsync(ansehen, tabletMia.Id))).Grundcode.ShouldBe("KEIN_RECHT");

            // NFA-21: der Plan ist falsch (kurzfristige Vertretung) – mit Begründung möglich, höchstens 45 Minuten, Schulleitung erhält einen Hinweis
            var ohnePlan = await d.AnsehenAsync(klasse2b, [tabletAnders.Id], "Vertretung für Frau Lorenz, Plan noch nicht aktualisiert");
            var u = await s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Daten.Datenbank>().Q<Bildschirmuebertragung>().SingleAsync(x => x.Id == ohnePlan);
            u.StundeninstanzId.ShouldBeNull();
            u.GrundOhnePlan.ShouldNotBeNull();
            (u.Ende - u.Beginn).ShouldBeLessThanOrEqualTo(BildschirmDienst.DauerOhnePlan);
            (await s.ServiceProvider.GetRequiredService<SchulPerfekt.Application.Daten.Datenbank>().Q<Domain.Aufgaben.Aufgabe>()
                .AnyAsync(a => a.Regel == SchulPerfekt.Application.Aufgaben.Aufgabenregeln.BildschirmOhnePlan && a.BezugId == ohnePlan)).ShouldBeTrue();
            await d.BeendenAsync(ohnePlan);
        }

        // Gerät erhält den Befehl sofort beim (langen) Abruf und sendet sein Bild
        var befehl = await AlsGeraetAsync(tabletMia.Token, async (gd, _, g) => (await gd.RichtlinieAsync(g, 5)).Befehle.Single());
        befehl.Art.ShouldBe(Geraetebefehlsart.BildschirmSenden);
        befehl.Parameter.ShouldBe(ansehen.ToString());
        await AlsGeraetAsync(tabletMia.Token, async (_, bd, g) => { await bd.GeraetBildAsync(g, ansehen, Jpeg); return true; });
        (await Should.ThrowAsync<FachlicherFehler>(() => AlsGeraetAsync(tabletMia.Token, async (_, bd, g) => { await bd.GeraetBildAsync(g, ansehen, [1, 2, 3]); return true; })))
            .Grundcode.ShouldBe("BILD_UNGUELTIG");

        Guid weitergabe;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<BildschirmDienst>();
            (await d.LehrkraftHolenAsync(ansehen, tabletMia.Id)).ShouldBe(Jpeg);
            (await d.StandAsync(ansehen)).Geraete.Single(g => g.GeraetId == tabletMia.Id).LetztesBild.ShouldNotBeNull();

            // Mias Bildschirm für alle zeigen: die anderen Geräte sehen ihn, Mias Gerät ist nicht Ziel
            weitergabe = await d.ZeigenAsync(klasse2b, tabletMia.Id);
        }

        (await AlsGeraetAsync(tabletAnders.Token, (_, bd, g) => bd.GeraetHolenAsync(g, weitergabe))).ShouldBe(Jpeg);
        (await Should.ThrowAsync<FachlicherFehler>(() => AlsGeraetAsync(tabletMia.Token, (_, bd, g) => bd.GeraetHolenAsync(g, weitergabe))))
            .Grundcode.ShouldBe("UEBERTRAGUNG_BEENDET");

        // Beenden der Quelle beendet auch die Weitergabe
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            await s.ServiceProvider.GetRequiredService<BildschirmDienst>().BeendenAsync(ansehen);
        }

        await Should.ThrowAsync<FachlicherFehler>(() => AlsGeraetAsync(tabletMia.Token, async (_, bd, g) => { await bd.GeraetBildAsync(g, ansehen, Jpeg); return true; }));
        await Should.ThrowAsync<FachlicherFehler>(() => AlsGeraetAsync(tabletAnders.Token, (_, bd, g) => bd.GeraetHolenAsync(g, weitergabe)));
        var ende = await AlsGeraetAsync(tabletAnders.Token, async (gd, _, g) => (await gd.RichtlinieAsync(g)).Befehle);
        ende.ShouldContain(b => b.Art == Geraetebefehlsart.BildschirmEnde);
        ende.ShouldNotContain(b => b.Art == Geraetebefehlsart.BildschirmZeigen, "Befehle beendeter Übertragungen gelten nicht mehr");

        // Bildschirm der Lehrkraft an die Klasse; endet automatisch mit der Stunde (08:45)
        Guid eigener;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<BildschirmDienst>();
            eigener = await d.ZeigenAsync(klasse2b, null);
            await d.LehrkraftBildAsync(eigener, JpegZwei);
        }

        (await AlsGeraetAsync(tabletMia.Token, (_, bd, g) => bd.GeraetHolenAsync(g, eigener))).ShouldBe(JpegZwei);

        // Prüfungsmodus von Hand in der Stunde (FA-1511) …
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            await s.ServiceProvider.GetRequiredService<BildschirmDienst>().PruefungsmodusAsync(klasse2b, [tabletMia.Id], true);
        }

        (await AlsGeraetAsync(tabletMia.Token, async (gd, _, g) => (await gd.RichtlinieAsync(g)).Pruefungsmodus)).ShouldBeTrue();
        umgebung.Zeit.SetUtcNow(new DateTimeOffset(2026, 11, 23, 7, 46, 0, TimeSpan.Zero));
        (await Should.ThrowAsync<FachlicherFehler>(() => AlsGeraetAsync(tabletMia.Token, (_, bd, g) => bd.GeraetHolenAsync(g, eigener))))
            .Grundcode.ShouldBe("UEBERTRAGUNG_BEENDET");

        // … und Beenden auch nach der Stunde – Beenden hängt nie am Plan (NFA-21)
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<BildschirmDienst>();
            await Should.ThrowAsync<FachlicherFehler>(() => d.PruefungsmodusAsync(klasse2b, [tabletMia.Id], true));
            await d.PruefungsmodusAsync(klasse2b, [tabletMia.Id], false);
        }

        (await AlsGeraetAsync(tabletMia.Token, async (gd, _, g) => (await gd.RichtlinieAsync(g)).Pruefungsmodus)).ShouldBeFalse();
    }

    [Fact]
    public async Task Langer_Abruf_wird_durch_einen_neuen_Befehl_geweckt()
    {
        var tablet = await GeraetAsync("Tablet 2b-13", umgebung.Demo.Personen["mia"]);
        var uhr = System.Diagnostics.Stopwatch.StartNew();
        var warten = AlsGeraetAsync(tablet.Token, async (gd, _, g) => (await gd.RichtlinieAsync(g, 20)).Befehle);
        await Task.Delay(300);
        await using (var s = umgebung.Als("systemverwaltung"))
        {
            await s.ServiceProvider.GetRequiredService<GeraeteDienst>().BefehlAsync(tablet.Id, Geraetebefehlsart.Sperren, null, null);
        }

        (await warten).ShouldContain(b => b.Art == Geraetebefehlsart.Sperren);
        uhr.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
    }
}
