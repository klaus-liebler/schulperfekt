using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Application.Finanzen;
using SchulPerfekt.Application.Gemeinschaft;
using SchulPerfekt.Application.Organisation;
using SchulPerfekt.Domain.Finanzen;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Domain.Organisation;
using SchulPerfekt.Domain.Stundenplan;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>WK-1210: Aufnahmeort und Gerät stehen nach dem Hochladen nicht mehr im Foto.</summary>
[Collection("Organisation")]
public sealed class FotoMetadatenTests(OrganisationUmgebung umgebung)
{
    /// <summary>Kleinstes JPEG-Gerüst mit Exif-Block, darin ein erfundener Aufnahmeort.</summary>
    internal static byte[] JpegMitOrt()
    {
        var exif = Encoding.ASCII.GetBytes("Exif\0\0GPS 52.00N 7.00E Testkamera");
        return
        [
            0xFF, 0xD8, 0xFF, 0xE1, 0, (byte)(exif.Length + 2), .. exif,
            0xFF, 0xC0, 0, 0x11, 8, 1, 0xE0, 2, 0x80, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1,
            0xFF, 0xDA, 0, 8, 1, 1, 0, 0, 0x3F, 0, 0x12, 0x34, 0xFF, 0xD9,
        ];
    }

    [Fact]
    public async Task Foto_vom_Fundstueck_verliert_Aufnahmeort_und_Geraet()
    {
        await using var s = umgebung.Als("hausmeister");
        var g = s.ServiceProvider.GetRequiredService<GemeinschaftDienst>();
        var id = await g.FundAsync("Blauer Schal", "Turnhalle", JpegMitOrt());
        OhneOrt((await g.FotoAsync(id))!);
    }

    [Fact]
    public async Task Foto_vom_Mangel_verliert_Aufnahmeort_und_Geraet()
    {
        await using var s = umgebung.Als("lehrkraft-lor");
        var db = s.ServiceProvider.GetRequiredService<Datenbank>();
        var raum = db.Q<Raum>().Where(r => r.SchuleId == umgebung.Demo.SchuleId).OrderBy(r => r.Id).Select(r => r.Id).First();
        var id = await s.ServiceProvider.GetRequiredService<GebaeudeDienst>().MeldenAsync(raum, null, "Lampe flackert", "", Dringlichkeit.Normal, JpegMitOrt());
        OhneOrt(db.Q<Mangel>().Single(m => m.Id == id).Foto!);
    }

    [Fact]
    public async Task Fotografierter_Beleg_verliert_Aufnahmeort_und_Geraet()
    {
        await using var s = umgebung.Als("lehrkraft-lor");
        var heute = s.ServiceProvider.GetRequiredService<Kern.Ausfuehrung>().Heute;
        var id = await s.ServiceProvider.GetRequiredService<FinanzDienst>().AuslageEinreichenAsync(heute, 12.30m, "Laden (erfunden)", "Kreide", "Klassenkasse", JpegMitOrt(), "image/jpeg");
        OhneOrt(s.ServiceProvider.GetRequiredService<Datenbank>().Q<Auslage>().Single(a => a.Id == id).Beleg);
    }

    private static void OhneOrt(byte[] foto)
    {
        foto.Take(2).ShouldBe([0xFF, 0xD8]);
        Encoding.ASCII.GetString(foto).ShouldNotContain("GPS");
        Encoding.ASCII.GetString(foto).ShouldNotContain("Testkamera");
    }
}
