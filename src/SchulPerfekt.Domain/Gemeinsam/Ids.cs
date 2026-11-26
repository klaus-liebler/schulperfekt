using System.Security.Cryptography;
using System.Text;

namespace SchulPerfekt.Domain.Gemeinsam;

/// <summary>Ids als UUIDv7 (zeitlich sortierbar, architektur.md „Schema-Regeln“).</summary>
public static class Ids
{
    public static Guid Neu() => Guid.CreateVersion7();

    public static Guid Neu(DateTimeOffset zeitpunkt) => Guid.CreateVersion7(zeitpunkt);

    /// <summary>
    /// Deterministische Id aus einem fachlichen Schlüssel (namensbasiert, SHA-256 gekürzt, Version 8).
    /// Genutzt für Stundeninstanzen (FK-04 R2): Datum × Zeitfenster × Unterricht ergibt immer dieselbe Kennung.
    /// </summary>
    public static Guid AusSchluessel(string schluessel)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(schluessel), hash);
        var bytes = hash[..16].ToArray();
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80); // Version 8 (benutzerdefiniert)
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // Variante RFC 9562
        return new Guid(bytes, bigEndian: true);
    }
}
