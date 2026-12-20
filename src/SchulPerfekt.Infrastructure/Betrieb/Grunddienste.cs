using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Application.Landesprofile;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Infrastructure.Persistenz;

namespace SchulPerfekt.Infrastructure.Betrieb;

/// <summary>Liest die Landesprofile aus <c>Landesprofile/*/landesprofil.json</c> (beim Bauen aus <c>landesprofile/</c> kopiert).</summary>
public sealed class Landesprofilspeicher : ILandesprofile
{
    private static readonly JsonSerializerOptions Optionen = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    private readonly Dictionary<string, Landesprofil> profile;

    public Landesprofilspeicher(string verzeichnis)
    {
        profile = Directory.Exists(verzeichnis)
            ? Directory.GetFiles(verzeichnis, "landesprofil.json", SearchOption.AllDirectories)
                .Select(d => JsonSerializer.Deserialize<Landesprofil>(File.ReadAllText(d), Optionen)!)
                .ToDictionary(p => p.Kuerzel, StringComparer.OrdinalIgnoreCase)
            : [];
        if (profile.Count == 0)
        {
            throw new InvalidOperationException($"Keine Landesprofile in „{verzeichnis}“ gefunden.");
        }
    }

    public IReadOnlyList<Landesprofil> Alle => profile.Values.OrderBy(p => p.Kuerzel, StringComparer.Ordinal).ToList();

    public Landesprofil Profil(string kuerzel) =>
        profile.TryGetValue(kuerzel, out var p) ? p : throw new InvalidOperationException($"Landesprofil „{kuerzel}“ ist nicht geladen.");

    public static string StandardVerzeichnis => Path.Combine(AppContext.BaseDirectory, "Landesprofile");
}

/// <summary>
/// AES-GCM mit einem Schlüssel außerhalb der Datenbank (Umgebungsvariable bzw. Konfiguration „Sicherheit:Feldschluessel“, Base64, 32 Byte).
/// In der Entwicklung wird ein Schlüssel im Datenverzeichnis erzeugt (nie im Repository).
/// </summary>
public sealed class Schluesseldienst : ISchluesseldienst
{
    private readonly byte[] schluessel;

    public Schluesseldienst(IConfiguration konfiguration, string datenverzeichnis)
    {
        var wert = konfiguration["Sicherheit:Feldschluessel"];
        if (string.IsNullOrWhiteSpace(wert))
        {
            Directory.CreateDirectory(datenverzeichnis);
            var datei = Path.Combine(datenverzeichnis, "feldschluessel.txt");
            if (!File.Exists(datei))
            {
                File.WriteAllText(datei, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            }

            wert = File.ReadAllText(datei).Trim();
        }

        schluessel = Convert.FromBase64String(wert);
        if (schluessel.Length != 32)
        {
            throw new InvalidOperationException("Sicherheit:Feldschluessel muss 32 Byte (Base64) lang sein.");
        }
    }

    public byte[] Verschluesseln(ReadOnlySpan<byte> klartext)
    {
        var ergebnis = new byte[12 + 16 + klartext.Length];
        var nonce = ergebnis.AsSpan(0, 12);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(schluessel, 16);
        aes.Encrypt(nonce, klartext, ergebnis.AsSpan(28), ergebnis.AsSpan(12, 16));
        return ergebnis;
    }

    public byte[] Entschluesseln(ReadOnlySpan<byte> geheimtext)
    {
        var klartext = new byte[geheimtext.Length - 28];
        using var aes = new AesGcm(schluessel, 16);
        aes.Decrypt(geheimtext[..12], geheimtext[28..], geheimtext[12..28], klartext);
        return klartext;
    }
}

/// <summary>Protokoll für Lesezugriffe, Anmeldungen und KI-Aufrufe mit eigener Datenbankverbindung (FK-00 R6).</summary>
public sealed class Protokolldienst(IDbContextFactory<PostgresDatenbank> fabrik, TimeProvider zeit) : IProtokoll
{
    public async Task SchreibenAsync(Protokollart art, Guid? schuleId, Guid? kontoId, string gegenstandsart, Guid? gegenstandId, string text,
        CancellationToken abbruch = default)
    {
        await using var db = await fabrik.CreateDbContextAsync(abbruch);
        await using var t = await db.Database.BeginTransactionAsync(abbruch);
        await Protokoll.KetteSperrenAsync(db, abbruch);
        var vorige = await Protokoll.LetztePruefsummeAsync(db, abbruch);
        db.Add(Protokoll.Eintrag(art, schuleId, kontoId, gegenstandsart, gegenstandId, text, zeit.GetUtcNow(), vorige));
        await db.SaveChangesAsync(abbruch);
        await t.CommitAsync(abbruch);
    }

    /// <summary>Prüft die Kette (NFA-14); liefert die Nummer des ersten defekten Eintrags oder <c>null</c>.</summary>
    public async Task<long?> KettePruefenAsync(CancellationToken abbruch = default)
    {
        await using var db = await fabrik.CreateDbContextAsync(abbruch);
        var vorige = string.Empty;
        await foreach (var e in db.Set<Protokolleintrag>().OrderBy(p => p.Nummer).AsAsyncEnumerable().WithCancellation(abbruch))
        {
            if (e.VorherigePruefsumme != vorige || Protokoll.Pruefsumme(e) != e.Pruefsumme)
            {
                return e.Nummer;
            }

            vorige = e.Pruefsumme;
        }

        return null;
    }
}
