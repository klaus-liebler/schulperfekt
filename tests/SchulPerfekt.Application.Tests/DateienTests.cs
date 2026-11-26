using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Dateien;
using SchulPerfekt.Domain.Dateien;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Kommunikation;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Dateiablage (FA-1401, UC-1401): persönlich, Lerngruppe, Versionen, Papierkorb, Freigabelinks, Kontingent.</summary>
[Collection("Organisation")]
public sealed class DateienTests(OrganisationUmgebung umgebung)
{
    [Fact]
    public async Task Persoenlich_nur_fuer_mich_Lerngruppe_lesen_Mitglieder_schreiben_Lehrkraefte_Versionen_und_Link()
    {
        Guid privat, klassenordner, arbeitsblatt;
        string link;
        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<DateiDienst>();
            var wurzeln = await d.WurzelnAsync();
            privat = wurzeln.Single(w => w.Art == Ordnerart.Persoenlich).Id;
            klassenordner = wurzeln.Single(w => w.Art == Ordnerart.Lerngruppe && w.Name == "2b").Id;
            wurzeln.Single(w => w.Id == klassenordner).Schreiben.ShouldBeTrue();

            await d.HochladenAsync(privat, "Notizen.txt", Encoding.UTF8.GetBytes("nur für mich"), "text/plain");
            (await Should.ThrowAsync<FachlicherFehler>(() => d.HochladenAsync(privat, "../böse.txt", [1], "text/plain"))).Grundcode.ShouldBe("NAME_UNGUELTIG");
            var material = await d.UnterordnerAsync(klassenordner, "Material");
            arbeitsblatt = await d.HochladenAsync(material, "Arbeitsblatt.txt", Encoding.UTF8.GetBytes("Version 1"), "text/plain");
            (await d.HochladenAsync(material, "Arbeitsblatt.txt", Encoding.UTF8.GetBytes("Version 2"), "text/plain")).ShouldBe(arbeitsblatt);
            (await d.VersionenAsync(arbeitsblatt)).Select(v => v.Nummer).ShouldBe([2, 1]);
            Encoding.UTF8.GetString((await d.HerunterladenAsync(arbeitsblatt, 1)).Daten).ShouldBe("Version 1");
            (await d.SpeicherAsync()).Belegt.ShouldBe(Encoding.UTF8.GetByteCount("nur für mich"), "Lerngruppenordner zählen nicht zum persönlichen Kontingent");
            link = await d.LinkAsync(arbeitsblatt, 7);
        }

        await using (var s = umgebung.Als("mutter-mia", kanal: Kanal.Elternportal))
        {
            var d = s.ServiceProvider.GetRequiredService<DateiDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.InhaltAsync(privat))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        await using (var s = umgebung.Als("hausmeister"))
        {
            var d = s.ServiceProvider.GetRequiredService<DateiDienst>();
            (await Should.ThrowAsync<FachlicherFehler>(() => d.HerunterladenAsync(arbeitsblatt))).Grundcode.ShouldBe("KEIN_RECHT");
        }

        // ohne Anmeldung über den Link; nach dem Löschen nicht mehr
        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            Encoding.UTF8.GetString((await s.ServiceProvider.GetRequiredService<DateiDienst>().LinkOeffnenAsync(link))!.Daten).ShouldBe("Version 2");
            (await s.ServiceProvider.GetRequiredService<DateiDienst>().LinkOeffnenAsync("falsch")).ShouldBeNull();
        }

        await using (var s = umgebung.Als("lehrkraft-lor"))
        {
            var d = s.ServiceProvider.GetRequiredService<DateiDienst>();
            await d.LoeschenAsync(arbeitsblatt);
            (await Should.ThrowAsync<FachlicherFehler>(() => d.LinkAsync(arbeitsblatt, 1))).Grundcode.ShouldBe("GELOESCHT");
            await d.WiederherstellenAsync(arbeitsblatt);
        }

        await using (var s = umgebung.Dienste.CreateAsyncScope())
        {
            (await s.ServiceProvider.GetRequiredService<DateiDienst>().LinkOeffnenAsync(link)).ShouldBeNull("Löschen widerruft Links, Wiederherstellen erneuert sie nicht");
        }
    }
}
