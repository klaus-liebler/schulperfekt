using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.DependencyInjection;
using SchulPerfekt.Application.Dokumente;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Dokumente;
using SchulPerfekt.Domain.Gemeinsam;
using SchulPerfekt.Tests.Gemeinsam;

namespace SchulPerfekt.Application.Tests;

/// <summary>Eingebettete PDF-Signatur mit dem Schulsiegel (PAdES, Fahrplan I5, FA-2107 ff.).</summary>
[Collection("Demoschule")]
public sealed class PdfSignaturTests(Testumgebung umgebung)
{
    [Fact]
    public async Task Dokument_traegt_das_Schulsiegel_im_PDF_und_jede_Aenderung_faellt_auf()
    {
        await using var s = umgebung.Als("sekretariat");
        var v = s.ServiceProvider.GetRequiredService<Vorgaenge>().Neu("Test: Bescheinigung");
        var d = await s.ServiceProvider.GetRequiredService<Dokumentdienst>().ErzeugenAsync(v, Dokumentart.Schulbescheinigung, "Person",
            umgebung.Demo.Personen["mia"], Schulzeit.Heute(umgebung.Zeit), "Schulbescheinigung", "Mia Berger besucht die Klasse 2b.");
        var pdf = s.ServiceProvider.GetRequiredService<IPdfErzeuger>();
        var ca = await s.ServiceProvider.GetRequiredService<Signaturdienst>().CaZertifikatAsync(umgebung.Demo.SchuleId);

        var befund = pdf.SignaturenPruefen(d.Pdf, ca).ShouldHaveSingleItem();
        befund.Gueltig.ShouldBeTrue();
        befund.GanzesDokument.ShouldBeTrue();
        befund.VonSchulCa.ShouldBeTrue();
        befund.Unterzeichner.ShouldContain("Schulsiegel");
        d.Pruefsumme.ShouldBe(Pruefwerte.Von(d.Pdf), "die Prüfsumme gilt für das signierte PDF");

        // ein Byte im signierten Bereich geändert → ungültig
        var verfaelscht = (byte[])d.Pdf.Clone();
        verfaelscht[300] ^= 0x01;
        pdf.SignaturenPruefen(verfaelscht, ca).ShouldHaveSingleItem().Gueltig.ShouldBeFalse();

        // etwas angehängt → Signatur deckt nicht mehr das ganze Dokument
        var angehaengt = d.Pdf.Concat("\n% angehängt\n"u8.ToArray()).ToArray();
        pdf.SignaturenPruefen(angehaengt, ca).ShouldHaveSingleItem().GanzesDokument.ShouldBeFalse();

        // fremde CA ist kein Vertrauensanker
        using var fremd = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var fremdeCa = new CertificateRequest("CN=Fremde CA", fremd, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        pdf.SignaturenPruefen(d.Pdf, fremdeCa).ShouldHaveSingleItem().VonSchulCa.ShouldBeFalse();
    }
}
