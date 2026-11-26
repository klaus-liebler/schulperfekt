using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf.IO;
using PdfSharp.Pdf.Signatures;
using QRCoder;
using SchulPerfekt.Application.Kern;

namespace SchulPerfekt.Infrastructure.Dokumente;

/// <summary>
/// PDFs mit MigraDoc (architektur.md „PDF“): Briefkopf der Schule, Text, QR-Code zur Prüf- und Übersetzungsseite (FK-09 R6, R16),
/// Signaturvermerk und Wasserzeichen im Trockenlauf bzw. in der Übung. Schriften eingebettet (Liberation Sans, SIL OFL 1.1).
/// </summary>
public sealed partial class PdfErzeuger : IPdfErzeuger
{
    static PdfErzeuger() => Schriften.Einrichten();

    public byte[] Erzeugen(PdfInhalt inhalt)
    {
        var dok = new Document();
        dok.Info.Title = inhalt.Titel;
        var stil = dok.Styles[StyleNames.Normal]!;
        stil.Font.Name = "Arial";
        stil.Font.Size = 10.5;
        var s = dok.AddSection();
        s.PageSetup.PageFormat = PageFormat.A4;
        s.PageSetup.TopMargin = Unit.FromCentimeter(1.8);
        s.PageSetup.LeftMargin = Unit.FromCentimeter(2.5);
        s.PageSetup.RightMargin = Unit.FromCentimeter(2);
        s.PageSetup.BottomMargin = Unit.FromCentimeter(4.2);

        if (inhalt.Wasserzeichen is { } wz)
        {
            var kopf = s.Headers.Primary.AddParagraph(wz);
            kopf.Format.Font.Size = 16;
            kopf.Format.Font.Bold = true;
            kopf.Format.Font.Color = Colors.Firebrick;
            kopf.Format.Alignment = ParagraphAlignment.Center;
        }

        var fuss = s.Footers.Primary.AddTable();
        fuss.AddColumn(Unit.FromCentimeter(2.6));
        fuss.AddColumn(Unit.FromCentimeter(14));
        var fz = fuss.AddRow();
        var bild = fz.Cells[0].AddImage("base64:" + Convert.ToBase64String(Qr(inhalt.Pruefadresse)));
        bild.Width = Unit.FromCentimeter(2.3);
        bild.LockAspectRatio = true;
        var ft = fz.Cells[1].AddParagraph();
        ft.AddFormattedText("Translate this letter in your language · Echtheit prüfen", TextFormat.Bold);
        ft.AddLineBreak();
        ft.AddText("Diesen Brief in Ihrer Sprache lesen · Bu mektubu kendi dilinizde okuyun · Прочитати лист своєю мовою · Przeczytaj ten list w swoim języku");
        ft.AddLineBreak();
        ft.AddFormattedText(inhalt.Pruefadresse, new Font { Size = 7, Color = Colors.Gray });
        ft.Format.Font.Size = 8;

        var bk = s.AddParagraph();
        var zeilen = inhalt.Briefkopf.Split('\n');
        bk.AddFormattedText(zeilen[0], new Font { Size = 13, Bold = true });
        foreach (var z in zeilen.Skip(1))
        {
            bk.AddLineBreak();
            bk.AddFormattedText(z, new Font { Size = 8.5, Color = Colors.Gray });
        }

        bk.Format.SpaceAfter = Unit.FromCentimeter(1.2);
        var titel = s.AddParagraph(inhalt.Titel);
        titel.Format.Font.Size = 14;
        titel.Format.Font.Bold = true;
        titel.Format.SpaceAfter = Unit.FromCentimeter(0.5);
        foreach (var absatz in inhalt.Text.Split("\n\n"))
        {
            var p = s.AddParagraph();
            var teile = absatz.Split('\n');
            for (var i = 0; i < teile.Length; i++)
            {
                if (i > 0)
                {
                    p.AddLineBreak();
                }

                p.AddText(teile[i]);
            }

            p.Format.SpaceAfter = Unit.FromPoint(8);
        }

        if (inhalt.Signaturvermerk is { } vermerk)
        {
            var sv = s.AddParagraph(vermerk);
            sv.Format.SpaceBefore = Unit.FromCentimeter(1);
            sv.Format.Font.Size = 8;
            sv.Format.Font.Color = Colors.DimGray;
            sv.Format.Borders.Top.Width = 0.5;
        }

        var renderer = new PdfDocumentRenderer { Document = dok };
        renderer.RenderDocument();
        using var ms = new MemoryStream();
        renderer.PdfDocument.Save(ms, false);
        return ms.ToArray();
    }

    public byte[] Etiketten(IReadOnlyList<(string Gross, string Klein, string Qr)> etiketten)
    {
        var dok = new Document();
        dok.Info.Title = "Inventaretiketten";
        dok.Styles[StyleNames.Normal]!.Font.Name = "Arial";
        var s = dok.AddSection();
        s.PageSetup.PageFormat = PageFormat.A4;
        (s.PageSetup.TopMargin, s.PageSetup.BottomMargin, s.PageSetup.LeftMargin, s.PageSetup.RightMargin) =
            (Unit.FromCentimeter(1.3), Unit.FromCentimeter(1), Unit.FromCentimeter(0.8), Unit.FromCentimeter(0.8));
        var t = s.AddTable();
        for (var i = 0; i < 3; i++)
        {
            t.AddColumn(Unit.FromCentimeter(6.4));
        }

        Row? zeile = null;
        for (var i = 0; i < etiketten.Count; i++)
        {
            if (i % 3 == 0)
            {
                zeile = t.AddRow();
                zeile.Height = Unit.FromCentimeter(3.4);
                zeile.HeightRule = RowHeightRule.Exactly;
            }

            var (gross, klein, qr) = etiketten[i];
            var zelle = zeile!.Cells[i % 3];
            var innen = zelle.Elements.AddTable();
            innen.AddColumn(Unit.FromCentimeter(2.5));
            innen.AddColumn(Unit.FromCentimeter(3.8));
            var r = innen.AddRow();
            var bild = r.Cells[0].AddImage("base64:" + Convert.ToBase64String(Qr(qr)));
            bild.Width = Unit.FromCentimeter(2.3);
            bild.LockAspectRatio = true;
            var p = r.Cells[1].AddParagraph();
            p.AddFormattedText(gross, new Font { Size = 13, Bold = true });
            p.AddLineBreak();
            p.AddFormattedText(klein, new Font { Size = 7, Color = Colors.DimGray });
            p.Format.SpaceBefore = Unit.FromCentimeter(0.5);
        }

        var renderer = new PdfDocumentRenderer { Document = dok };
        renderer.RenderDocument();
        using var ms = new MemoryStream();
        renderer.PdfDocument.Save(ms, false);
        return ms.ToArray();
    }

    public byte[] Versiegeln(byte[] pdf, X509Certificate2 zertifikat, string grund, string ort)
    {
        using var ein = new MemoryStream(pdf);
        using var dokument = PdfReader.Open(ein, PdfDocumentOpenMode.Modify);
        var optionen = new DigitalSignatureOptions
        {
            Reason = grund,
            Location = ort,
            ContactInfo = "SchulPerfekt",
            PageIndex = 0,
            Rectangle = new XRect(0, 0, 0, 0), // unsichtbar; der sichtbare Vermerk steht im Fuß
        };
        DigitalSignatureHandler.ForDocument(dokument, new PdfSharpDefaultSigner(zertifikat, PdfMessageDigestType.SHA256, null), optionen);
        using var aus = new MemoryStream();
        dokument.Save(aus, false);
        return aus.ToArray();
    }

    public IReadOnlyList<PdfSignaturbefund> SignaturenPruefen(byte[] pdf, X509Certificate2? schulCa)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var befunde = new List<PdfSignaturbefund>();
        foreach (Match m in Bytebereich().Matches(text))
        {
            var b = m.Groups.Cast<Group>().Skip(1).Take(4).Select(g => long.Parse(g.Value, CultureInfo.InvariantCulture)).ToArray();
            var inhalt = Inhalt().Match(text, (int)Math.Max(0, m.Index - 30000), (int)Math.Min(60000, text.Length - Math.Max(0, m.Index - 30000)));
            if (!inhalt.Success)
            {
                befunde.Add(new(false, false, false, "?", null, "Signaturinhalt nicht gefunden"));
                continue;
            }

            try
            {
                var der = Kuerzen(Convert.FromHexString(inhalt.Groups[1].Value));
                var daten = new byte[b[1] + b[3]];
                Array.Copy(pdf, b[0], daten, 0, b[1]);
                Array.Copy(pdf, b[2], daten, b[1], b[3]);
                var cms = new SignedCms(new ContentInfo(daten), detached: true);
                cms.Decode(der);
                cms.CheckSignature(verifySignatureOnly: true);
                var unterzeichner = cms.SignerInfos[0].Certificate!;
                var ganz = b[2] + b[3] == pdf.Length;
                var vonCa = schulCa is not null && unterzeichner.Issuer == schulCa.Subject && Ausgestellt(unterzeichner, schulCa);
                var zeit = cms.SignerInfos[0].SignedAttributes.Cast<System.Security.Cryptography.CryptographicAttributeObject>()
                    .Where(a => a.Oid.Value == "1.2.840.113549.1.9.5").SelectMany(a => a.Values.Cast<System.Security.Cryptography.AsnEncodedData>())
                    .Select(v => (DateTimeOffset?)new Pkcs9SigningTime(v.RawData).SigningTime).FirstOrDefault();
                befunde.Add(new(true, ganz, vonCa, unterzeichner.GetNameInfo(X509NameType.SimpleName, false), zeit,
                    !ganz ? "Nach der Signatur wurde etwas angehängt." : vonCa ? "Unverändert, signiert mit dem Schulsiegel." : "Unverändert, aber nicht von dieser Schule signiert."));
            }
            catch (Exception e) when (e is System.Security.Cryptography.CryptographicException or FormatException or ArgumentException)
            {
                befunde.Add(new(false, false, false, "?", null, "Signatur ungültig – das Dokument wurde verändert."));
            }
        }

        return befunde;
    }

    /// <summary>Der Platzhalter im PDF ist länger als die Signatur; die DER-Länge steht im Kopf der äußeren SEQUENCE.</summary>
    private static byte[] Kuerzen(byte[] der)
    {
        if (der.Length < 2 || der[0] != 0x30)
        {
            return der;
        }

        int laenge, kopf;
        if (der[1] < 0x80)
        {
            laenge = der[1];
            kopf = 2;
        }
        else
        {
            var n = der[1] & 0x7F;
            laenge = 0;
            for (var i = 0; i < n; i++)
            {
                laenge = (laenge << 8) | der[2 + i];
            }

            kopf = 2 + n;
        }

        return der.AsSpan(0, Math.Min(der.Length, kopf + laenge)).ToArray();
    }

    private static bool Ausgestellt(X509Certificate2 zertifikat, X509Certificate2 ca)
    {
        using var kette = new X509Chain();
        kette.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        kette.ChainPolicy.CustomTrustStore.Add(ca);
        kette.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        kette.ChainPolicy.VerificationFlags = X509VerificationFlags.IgnoreNotTimeValid;
        return kette.Build(zertifikat);
    }

    [GeneratedRegex(@"/ByteRange\s*\[\s*(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s*\]")]
    private static partial Regex Bytebereich();

    [GeneratedRegex(@"/Contents\s*<([0-9A-Fa-f]+)>")]
    private static partial Regex Inhalt();

    public static byte[] Qr(string inhalt)
    {
        using var daten = QRCodeGenerator.GenerateQrCode(inhalt, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(daten).GetGraphic(10);
    }
}

/// <summary>Eingebettete Liberation-Sans-Schriften (SIL OFL 1.1) für PDFsharp/MigraDoc.</summary>
internal static class Schriften
{
    private static readonly Lock Sperre = new();
    private static bool eingerichtet;

    public static void Einrichten()
    {
        lock (Sperre)
        {
            if (!eingerichtet && GlobalFontSettings.FontResolver is null)
            {
                GlobalFontSettings.FontResolver = new Aufloeser();
            }

            eingerichtet = true;
        }
    }

    private sealed class Aufloeser : IFontResolver
    {
        private static readonly ConcurrentDictionary<string, byte[]> Cache = new(StringComparer.Ordinal);

        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
            new($"LiberationSans-{(isBold, isItalic) switch { (true, true) => "BoldItalic", (true, false) => "Bold", (false, true) => "Italic", _ => "Regular" }}");

        public byte[] GetFont(string faceName) => Cache.GetOrAdd(faceName, n =>
        {
            using var strom = Assembly.GetExecutingAssembly().GetManifestResourceStream($"SchulPerfekt.Schriften.{n}.ttf")
                              ?? throw new InvalidOperationException($"Schrift {n} fehlt.");
            using var ms = new MemoryStream();
            strom.CopyTo(ms);
            return ms.ToArray();
        });
    }
}
