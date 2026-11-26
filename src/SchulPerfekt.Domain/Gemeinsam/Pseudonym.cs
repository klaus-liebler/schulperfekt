using System.Security.Cryptography;

namespace SchulPerfekt.Domain.Gemeinsam;

/// <summary>
/// Kurze Pseudonyme für Protokolle, Postausgang und Anzeigen (NFA-20). Gebildet aus einem SHA-256-Hash der vollen Id –
/// nie aus einem Präfix der UUIDv7, denn deren erste Stellen sind nur der Zeitstempel: Ids aus derselben Millisekunde
/// (Massenbriefe) hätten sonst dasselbe Pseudonym.
/// </summary>
public static class Pseudonym
{
    /// <summary>Länge der Kurzkennung in Hex-Zeichen (40 Bit).</summary>
    public const int Laenge = 10;

    /// <summary>Kurzkennung einer Id, z. B. „3f9a0c17be“.</summary>
    public static string Kurz(Guid id)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(id.ToByteArray(bigEndian: true), hash);
        return Convert.ToHexStringLower(hash[..(Laenge / 2)]);
    }

    /// <summary>Kurzkennung einer Id für einen Zweck (z. B. eine Lern-App): je Zweck anders, damit Anbieter Personen nicht verknüpfen können.</summary>
    public static string Kurz(Guid id, Guid zweck)
    {
        Span<byte> daten = stackalloc byte[32];
        id.TryWriteBytes(daten[..16], bigEndian: true, out _);
        zweck.TryWriteBytes(daten[16..], bigEndian: true, out _);
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(daten, hash);
        return Convert.ToHexStringLower(hash[..(Laenge / 2)]);
    }

    /// <summary>Pseudonym eines Empfängers im Postausgang, z. B. „Person 3f9a0c17be“.</summary>
    public static string Person(Guid personId) => $"Person {Kurz(personId)}";
}
