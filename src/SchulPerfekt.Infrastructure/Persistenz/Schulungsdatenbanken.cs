using Npgsql;

namespace SchulPerfekt.Infrastructure.Persistenz;

/// <summary>
/// Datenbanken des Schulungsbetriebs (FK-14) im selben PostgreSQL-Container: Vorlagen je Sprungmarke und Instanzdatenbanken, kopiert mit
/// <c>CREATE DATABASE … TEMPLATE …</c>. Gelöscht wird nur, was als Schulungsinstanz oder Vorlage gekennzeichnet ist (FK-14 R2).
/// </summary>
public sealed class Schulungsdatenbanken(string verbindung)
{
    public const string Instanzkennung = "SchulPerfekt-Schulungsinstanz";
    public const string Vorlagenkennung = "SchulPerfekt-Vorlage";

    private readonly NpgsqlConnectionStringBuilder basis = new(verbindung);

    /// <summary>Name der Datenbank aus der Verbindung (die Instanzdatenbank).</summary>
    public string Datenbank => basis.Database ?? throw new InvalidOperationException("Die Verbindung nennt keine Datenbank.");

    public async Task<bool> VorhandenAsync(string name, CancellationToken abbruch = default) =>
        await SkalarAsync("SELECT 1 FROM pg_database WHERE datname = @n", name, abbruch) is not null;

    /// <summary>Kommentar der Datenbank (Kennzeichnung) oder null.</summary>
    public async Task<string?> KommentarAsync(string name, CancellationToken abbruch = default) =>
        await SkalarAsync("SELECT shobj_description(oid, 'pg_database') FROM pg_database WHERE datname = @n", name, abbruch) as string;

    /// <summary>Alle Vorlagen mit ihrem Kommentar (Name → Kommentar).</summary>
    public async Task<Dictionary<string, string>> VorlagenAsync(string praefix, CancellationToken abbruch = default)
    {
        await using var con = await VerbindenAsync(abbruch);
        await using var cmd = new NpgsqlCommand(
            "SELECT datname, coalesce(shobj_description(oid, 'pg_database'), '') FROM pg_database WHERE datname LIKE @p", con);
        cmd.Parameters.AddWithValue("p", praefix + "\\_%");
        var ergebnis = new Dictionary<string, string>();
        await using var r = await cmd.ExecuteReaderAsync(abbruch);
        while (await r.ReadAsync(abbruch))
        {
            ergebnis[r.GetString(0)] = r.GetString(1);
        }

        return ergebnis;
    }

    /// <summary>Leere Datenbank mit Kennzeichnung anlegen (Vorlagenbau).</summary>
    public async Task LeerAnlegenAsync(string name, string kommentar, CancellationToken abbruch = default)
    {
        await using var con = await VerbindenAsync(abbruch);
        await AusfuehrenAsync(con, $"CREATE DATABASE {Bezeichner(name)}", abbruch);
        await AusfuehrenAsync(con, $"COMMENT ON DATABASE {Bezeichner(name)} IS {Text(kommentar)}", abbruch);
    }

    /// <summary>
    /// <paramref name="ziel"/> als Kopie von <paramref name="quelle"/> anlegen. Die Quelle darf keine offenen Verbindungen haben; PostgreSQL meldet
    /// sonst „wird von anderen Benutzern verwendet“ – dann wird kurz gewartet und wiederholt (gleichzeitige Sprünge mehrerer Instanzen).
    /// </summary>
    public async Task KopierenAsync(string quelle, string ziel, string kommentar, CancellationToken abbruch = default)
    {
        NpgsqlConnection.ClearAllPools();
        await using var con = await VerbindenAsync(abbruch);
        for (var versuch = 1; ; versuch++)
        {
            try
            {
                await AusfuehrenAsync(con, $"CREATE DATABASE {Bezeichner(ziel)} TEMPLATE {Bezeichner(quelle)}", abbruch);
                break;
            }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.ObjectInUse && versuch < 60)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250 + Random.Shared.Next(250)), abbruch);
            }
        }

        await AusfuehrenAsync(con, $"COMMENT ON DATABASE {Bezeichner(ziel)} IS {Text(kommentar)}", abbruch);
    }

    /// <summary>Gekennzeichnete Datenbank löschen (offene Verbindungen werden getrennt); jede andere wird verweigert (FK-14 R2).</summary>
    public async Task LoeschenAsync(string name, CancellationToken abbruch = default)
    {
        if (!await VorhandenAsync(name, abbruch))
        {
            return;
        }

        var kommentar = await KommentarAsync(name, abbruch) ?? "";
        if (!kommentar.StartsWith(Instanzkennung, StringComparison.Ordinal) && !kommentar.StartsWith(Vorlagenkennung, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Die Datenbank „{name}“ ist keine Datenbank des Schulungsbetriebs (Kommentar „{kommentar}“) und wird nicht gelöscht (FK-14 R2).");
        }

        NpgsqlConnection.ClearAllPools();
        await using var con = await VerbindenAsync(abbruch);
        await AusfuehrenAsync(con, $"DROP DATABASE IF EXISTS {Bezeichner(name)} WITH (FORCE)", abbruch);
    }

    private async Task<object?> SkalarAsync(string sql, string name, CancellationToken abbruch)
    {
        await using var con = await VerbindenAsync(abbruch);
        await using var cmd = new NpgsqlCommand(sql, con);
        cmd.Parameters.AddWithValue("n", name);
        var wert = await cmd.ExecuteScalarAsync(abbruch);
        return wert is DBNull ? null : wert;
    }

    private async Task<NpgsqlConnection> VerbindenAsync(CancellationToken abbruch)
    {
        var admin = new NpgsqlConnectionStringBuilder(basis.ConnectionString) { Database = "postgres", Pooling = false, CommandTimeout = 300 };
        var con = new NpgsqlConnection(admin.ConnectionString);
        await con.OpenAsync(abbruch);
        return con;
    }

    private static async Task AusfuehrenAsync(NpgsqlConnection con, string sql, CancellationToken abbruch)
    {
        await using var cmd = new NpgsqlCommand(sql, con);
        await cmd.ExecuteNonQueryAsync(abbruch);
    }

    /// <summary>Nur Kleinbuchstaben, Ziffern und Unterstrich – Datenbanknamen kommen aus Konfiguration und Sprungmarken, nie von Nutzern.</summary>
    public static string Bezeichner(string name) =>
        name.Length is > 0 and <= 63 && name.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_')
            ? "\"" + name + "\""
            : throw new ArgumentException($"Unzulässiger Datenbankname „{name}“ (nur a–z, 0–9, _).", nameof(name));

    private static string Text(string s) => "'" + s.Replace("'", "''") + "'";
}
