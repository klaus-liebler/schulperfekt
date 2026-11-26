using SchulPerfekt.Domain.Betrieb;

namespace SchulPerfekt.Application.Kern;

/// <summary>Zustellweg nach außen (Mail, Push, SMS, Druck, Schnittstelle). Nur der Postausgang ruft ihn auf (FK-00 R10).</summary>
public interface IZustellkanal
{
    Ausgangskanal Kanal { get; }

    /// <summary>Für die Betriebsseite, z. B. „SMTP mail.example.org:587“ oder „Mock-Postfach (Testsystem)“; ohne Geheimnisse.</summary>
    string Beschreibung { get; }

    /// <summary>Verlässt eine Zustellung wirklich das System (sonst Mock)?</summary>
    bool Echt { get; }

    Task SendenAsync(Postausgangseintrag eintrag, CancellationToken abbruch);
}

/// <summary>Welche Zustellkanäle angebunden sind (nur lesend, für die Betriebsseite; versenden darf nur der Postausgang).</summary>
public interface IKanaluebersicht
{
    IReadOnlyList<Kanalbeschreibung> Kanaele { get; }
}

public sealed record Kanalbeschreibung(Ausgangskanal Kanal, string Beschreibung, bool Echt);

/// <summary>Verschlüsselung besonderer Felder und Server-Schlüssel (Schlüssel außerhalb der Datenbank, NFA-07).</summary>
public interface ISchluesseldienst
{
    byte[] Verschluesseln(ReadOnlySpan<byte> klartext);

    byte[] Entschluesseln(ReadOnlySpan<byte> geheimtext);
}

/// <summary>PDF-Erzeugung für eingefrorene Dokumente (PDFsharp/MigraDoc, QR-Code mit Prüfadresse) mit eingebetteter Signatur (PAdES, FA-2107 ff.).</summary>
public interface IPdfErzeuger
{
    byte[] Erzeugen(PdfInhalt inhalt);

    /// <summary>Bettet eine PAdES-Signatur (CMS, SHA-256) mit dem Zertifikat samt privatem Schlüssel ein; jede Änderung am PDF macht sie ungültig.</summary>
    byte[] Versiegeln(byte[] pdf, System.Security.Cryptography.X509Certificates.X509Certificate2 zertifikat, string grund, string ort);

    /// <summary>Prüft alle eingebetteten Signaturen: Signaturwert über die Byte-Bereiche, Abdeckung des ganzen Dokuments, Ausstellung durch die Schul-CA.</summary>
    IReadOnlyList<PdfSignaturbefund> SignaturenPruefen(byte[] pdf, System.Security.Cryptography.X509Certificates.X509Certificate2? schulCa);

    /// <summary>Inventaretiketten (A4, 3 × 8 je Seite) mit QR-Code, großer Nummer und kleiner Zeile (FA-1532).</summary>
    byte[] Etiketten(IReadOnlyList<(string Gross, string Klein, string Qr)> etiketten);
}

public sealed record PdfSignaturbefund(bool Gueltig, bool GanzesDokument, bool VonSchulCa, string Unterzeichner, DateTimeOffset? Zeitpunkt, string Hinweis);

public sealed record PdfInhalt(
    string Briefkopf,
    string Titel,
    string Text,
    string Pruefadresse,
    string? Wasserzeichen,
    string? Signaturvermerk);

/// <summary>Übersetzung (Mock bzw. Dienst des Trägers) für die Übersetzungsseite „Translate this letter“ (FK-09 R6).</summary>
public interface IUebersetzer
{
    IReadOnlyList<(string Code, string Name)> Sprachen { get; }

    Task<string> UebersetzenAsync(string text, string zielsprache, CancellationToken abbruch);
}

/// <summary>Geokodierung für den Schulweg (FK-12 R5), Entfernung in Metern.</summary>
public interface IGeokodierer
{
    Task<int?> SchulwegMeterAsync(string anschrift, string schulanschrift, CancellationToken abbruch);
}

/// <summary>Protokoll für Lesezugriffe, Anmeldungen und KI-Aufrufe (eigene Verbindung, damit es unabhängig vom Fachvorgang gespeichert wird).</summary>
public interface IProtokoll
{
    Task SchreibenAsync(Protokollart art, Guid? schuleId, Guid? kontoId, string gegenstandsart, Guid? gegenstandId, string text,
        CancellationToken abbruch = default);
}

/// <summary>Rücknahme aller Versionen eines Vorgangs (FK-03 „Rückgängig“ vor dem Stichtag).</summary>
public interface IVorgangsruecknahme
{
    Task<int> ZuruecknehmenAsync(Guid vorgangId, Guid ruecknahmeId, CancellationToken abbruch = default);
}
