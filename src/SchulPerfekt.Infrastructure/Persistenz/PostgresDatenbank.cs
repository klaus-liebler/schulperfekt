using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SchulPerfekt.Application.Daten;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Infrastructure.Persistenz;

/// <summary>
/// PostgreSQL-Umsetzung (architektur.md „Datenbank“): ICU-Collation nach DIN 5007-2 für Namen, btree_gist für die
/// Ausschlussbedingungen der bitemporalen Tabellen, Protokoll nur anhängend mit Prüfsummenkette (FK-00 R5).
/// </summary>
public sealed class PostgresDatenbank(DbContextOptions<PostgresDatenbank> optionen) : Application.Daten.Datenbank(optionen)
{
    public const string Collation = "din5007";

    /// <summary>Schule der Ausführung für die Mandantentrennung (Row-Level Security); null = ohne Ausführung (Schemaanlage, Startdaten).</summary>
    public Func<Guid?>? Schule { get; set; }

    protected override void ModellErgaenzen(ModelBuilder modell)
    {
        modell.HasPostgresExtension("btree_gist");
        modell.HasCollation(Collation, locale: "de-DE-u-co-phonebk", provider: "icu", deterministic: true);
        modell.Entity<Domain.Personen.Personenname>().Property(n => n.Nachname).UseCollation(Collation);
        modell.Entity<Domain.Personen.Personenname>().Property(n => n.Vorname).UseCollation(Collation);
        modell.Entity<Domain.Personen.Personenname>().Property(n => n.Rufname).UseCollation(Collation);
        modell.Entity<Protokolleintrag>().Property(p => p.Nummer).UseIdentityAlwaysColumn();
    }

    /// <summary>Schreibt für jeden neuen Vorgang einen verketteten Protokolleintrag (FK-00 R5) in derselben Transaktion.</summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var neueVorgaenge = ChangeTracker.Entries<Vorgang>().Where(e => e.State == EntityState.Added).Select(e => e.Entity).ToList();
        if (neueVorgaenge.Count == 0)
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        var eigeneTransaktion = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
            var bezuege = ChangeTracker.Entries<VorgangBezug>().Where(e => e.State == EntityState.Added).Select(e => e.Entity).ToList();
            await Protokoll.KetteSperrenAsync(this, cancellationToken);
            var vorige = await Protokoll.LetztePruefsummeAsync(this, cancellationToken);
            foreach (var v in neueVorgaenge.OrderBy(v => v.Zeitpunkt).ThenBy(v => v.Id))
            {
                var bezug = bezuege.FirstOrDefault(b => b.VorgangId == v.Id);
                var eintrag = Protokoll.Eintrag(Protokollart.Aenderung, v.SchuleId, v.KontoId, bezug?.Gegenstandsart ?? string.Empty,
                    bezug?.GegenstandId, $"{v.Art} [{v.Kanal}, {v.Kontext}{(v.Regel is null ? "" : ", Regel " + v.Regel)}]", v.Zeitpunkt, vorige, v.Id);
                vorige = eintrag.Pruefsumme;
                Add(eintrag);
            }

            var ergebnis = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            if (eigeneTransaktion is not null)
            {
                await eigeneTransaktion.CommitAsync(cancellationToken);
            }

            return ergebnis;
        }
        finally
        {
            if (eigeneTransaktion is not null)
            {
                await eigeneTransaktion.DisposeAsync();
            }
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        SaveChangesAsync(acceptAllChangesOnSuccess).GetAwaiter().GetResult();
}

internal static class Protokoll
{
    /// <summary>Transaktionssperre, damit die Kette nicht verzweigt (zwei gleichzeitige Vorgänge).</summary>
    public static Task KetteSperrenAsync(DbContext db, CancellationToken abbruch) =>
        db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(4711)", abbruch);

    public static async Task<string> LetztePruefsummeAsync(DbContext db, CancellationToken abbruch) =>
        await db.Set<Protokolleintrag>().OrderByDescending(p => p.Nummer).Select(p => p.Pruefsumme).FirstOrDefaultAsync(abbruch) ?? string.Empty;

    public static Protokolleintrag Eintrag(Protokollart art, Guid? schuleId, Guid? kontoId, string gegenstandsart, Guid? gegenstandId,
        string text, DateTimeOffset zeitpunkt, string vorige, Guid? vorgangId = null)
    {
        var e = new Protokolleintrag
        {
            Art = art,
            VorgangId = vorgangId,
            SchuleId = schuleId,
            KontoId = kontoId,
            Gegenstandsart = gegenstandsart,
            GegenstandId = gegenstandId,
            Text = text,
            // PostgreSQL speichert Mikrosekunden; die Prüfsumme muss nach dem Lesen gleich bleiben.
            Zeitpunkt = new DateTimeOffset(zeitpunkt.UtcTicks - (zeitpunkt.UtcTicks % 10), TimeSpan.Zero),
            VorherigePruefsumme = vorige,
        };
        e.Pruefsumme = Pruefsumme(e);
        return e;
    }

    public static string Pruefsumme(Protokolleintrag e) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            $"{e.VorherigePruefsumme}|{e.Zeitpunkt.ToUniversalTime():O}|{e.Art}|{e.SchuleId}|{e.KontoId}|{e.VorgangId}|{e.Gegenstandsart}|{e.GegenstandId}|{e.Text}")));
}

/// <summary>SQL, das EF nicht aus dem Modell erzeugt: Ausschlussbedingungen und Schutz des Protokolls.</summary>
internal static class Zusatzschema
{
    public static IEnumerable<string> Anweisungen()
    {
        foreach (var typ in Application.Daten.Datenbank.Entitaetstypen.Where(t => typeof(BitemporaleVersion).IsAssignableFrom(t)))
        {
            var schluessel = typ.GetCustomAttribute<ZeitlichkeitAttribute>()!.Schluessel;
            if (schluessel.Count == 0)
            {
                continue;
            }

            var teile = schluessel.Select(s =>
            {
                var p = typ.GetProperty(s)!;
                var spalte = $"\"{s}\"";
                if (Nullable.GetUnderlyingType(p.PropertyType) == typeof(Guid))
                {
                    return $"coalesce({spalte}, '00000000-0000-0000-0000-000000000000'::uuid) WITH =";
                }

                if (Nullable.GetUnderlyingType(p.PropertyType) is { IsEnum: true })
                {
                    return $"coalesce({spalte}, '') WITH =";
                }

                return Nullable.GetUnderlyingType(p.PropertyType) == typeof(int) ? $"coalesce({spalte}, -1) WITH =" : $"{spalte} WITH =";
            });
            yield return $"""
                ALTER TABLE "{typ.Name}" ADD CONSTRAINT "{typ.Name}_keine_ueberlappung"
                EXCLUDE USING gist ({string.Join(", ", teile)}, daterange("GueltigVon", "GueltigBis", '[)') WITH &&)
                WHERE ("ErsetztDurchId" IS NULL) DEFERRABLE INITIALLY DEFERRED;
                """;
        }

        yield return """
            CREATE OR REPLACE FUNCTION protokoll_nur_anhaengen() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Das Protokoll ist nur anhängend (FK-00 R5).'; END $$;
            """;
        yield return """
            CREATE TRIGGER protokoll_unveraenderlich BEFORE UPDATE OR DELETE ON "Protokolleintrag"
            FOR EACH ROW EXECUTE FUNCTION protokoll_nur_anhaengen();
            """;
        yield return """
            CREATE TABLE "Schemaversion" ("Pruefwert" text NOT NULL, "Angelegt" timestamptz NOT NULL DEFAULT now());
            """;

        foreach (var sql in Mandantentrennung.Anweisungen())
        {
            yield return sql;
        }
    }
}

/// <summary>
/// Mandantentrennung in der Datenbank als zweite Linie hinter der Rechteprüfung (Fahrplan I6, NFA-03): Row-Level Security auf allen Tabellen
/// mit Spalte „SchuleId“. Die Anwendung arbeitet in der Rolle <see cref="Rolle"/>; je Verbindung setzt <see cref="Mandantenbindung"/> die Schule
/// der Ausführung. Ist eine Schule gesetzt, sind nur ihre Zeilen (und schulunabhängige mit SchuleId NULL) sichtbar und schreibbar; ohne Schule
/// (Systemläufe, Anmeldung, Startdaten) gilt keine Einschränkung. Personen-Stammdaten haben bewusst keine Schule (eine Person, mehrere Schulen)
/// und bleiben durch die Rechteprüfung geschützt.
/// </summary>
public static class Mandantentrennung
{
    public const string Rolle = "schulperfekt_anwendung";
    public const string Einstellung = "schulperfekt.schule";

    public static IReadOnlyList<Type> Tabellen { get; } = Application.Daten.Datenbank.Entitaetstypen
        .Where(t => t.GetProperty("SchuleId") is { } p && (p.PropertyType == typeof(Guid) || p.PropertyType == typeof(Guid?))).ToList();

    public static IEnumerable<string> Anweisungen()
    {
        yield return $"""
            DO $$ BEGIN
              IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = '{Rolle}') THEN CREATE ROLE {Rolle} NOLOGIN; END IF;
            END $$;
            """;
        yield return $"""
            GRANT USAGE ON SCHEMA public TO {Rolle};
            GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO {Rolle};
            GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO {Rolle};
            """;
        yield return $"""
            CREATE OR REPLACE FUNCTION sc_schule_sichtbar(s uuid) RETURNS boolean LANGUAGE sql STABLE AS $$
              SELECT nullif(current_setting('{Einstellung}', true), '') IS NULL OR s IS NULL OR s = nullif(current_setting('{Einstellung}', true), '')::uuid
            $$;
            """;
        foreach (var t in Tabellen)
        {
            yield return $"""
                ALTER TABLE "{t.Name}" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "{t.Name}" FORCE ROW LEVEL SECURITY;
                CREATE POLICY schule_trennen ON "{t.Name}" USING (sc_schule_sichtbar("SchuleId")) WITH CHECK (sc_schule_sichtbar("SchuleId"));
                """;
        }
    }
}

/// <summary>
/// Setzt beim Öffnen jeder Verbindung die Rolle der Anwendung und die Schule der Ausführung (Row-Level Security). Kontexte ohne Ausführung
/// (Schemaanlage, Startdaten, Werkzeuge) bleiben beim Verbindungsbenutzer. Npgsql setzt beides beim Zurückgeben in den Pool zurück (DISCARD ALL).
/// </summary>
public sealed class Mandantenbindung : Microsoft.EntityFrameworkCore.Diagnostics.DbConnectionInterceptor
{
    public override async Task ConnectionOpenedAsync(System.Data.Common.DbConnection verbindung,
        Microsoft.EntityFrameworkCore.Diagnostics.ConnectionEndEventData daten, CancellationToken abbruch = default)
    {
        if (daten.Context is PostgresDatenbank { Schule: { } schule })
        {
            await using var cmd = verbindung.CreateCommand();
            cmd.CommandText = $"SET ROLE {Mandantentrennung.Rolle}; SELECT set_config('{Mandantentrennung.Einstellung}', @s, false)";
            var p = cmd.CreateParameter();
            p.ParameterName = "s";
            p.Value = schule()?.ToString() ?? "";
            cmd.Parameters.Add(p);
            await cmd.ExecuteNonQueryAsync(abbruch);
        }
    }

    public override void ConnectionOpened(System.Data.Common.DbConnection verbindung, Microsoft.EntityFrameworkCore.Diagnostics.ConnectionEndEventData daten) =>
        ConnectionOpenedAsync(verbindung, daten).GetAwaiter().GetResult();
}

/// <summary>Datenbank anlegen bzw. Schema gegen den Prüfwert des Modells prüfen (Entwicklungsphase ohne Migrationen, wie VhsPerfekt).</summary>
public static class DatenbankInitialisierung
{
    public static string SchemaPruefwert(DbContext db)
    {
        var skript = db.Database.GenerateCreateScript() + string.Join("\n", Zusatzschema.Anweisungen());
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(skript)))[..16];
    }

    /// <summary>
    /// Legt Datenbank und Schema an. Weicht das Schema einer bestehenden Datenbank vom Modell ab, wird sie nur neu angelegt, wenn
    /// <paramref name="beiAbweichungNeuAnlegen"/> gesetzt ist (Entwicklung mit Testdaten), sonst gibt es eine klare Meldung.
    /// </summary>
    public static async Task<bool> InitialisierenAsync(PostgresDatenbank db, bool beiAbweichungNeuAnlegen, CancellationToken abbruch = default)
    {
        var pruefwert = SchemaPruefwert(db);
        var verbindung = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        var vorhanden = await DatenbankVorhandenAsync(verbindung, abbruch);
        if (vorhanden)
        {
            var gespeichert = await GespeicherterPruefwertAsync(db, abbruch);
            if (gespeichert == pruefwert)
            {
                return false;
            }

            // Migrationsskript „<ist>_<soll>.sql“ vorhanden: in einer Transaktion einspielen und den Prüfwert fortschreiben
            if (gespeichert is not null && Migrationsskript(gespeichert, pruefwert) is { } skript)
            {
                await using var tx = await db.Database.BeginTransactionAsync(abbruch);
                await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(skript, abbruch), abbruch);
                await db.Database.ExecuteSqlRawAsync("UPDATE \"Schemaversion\" SET \"Pruefwert\" = {0}", [pruefwert], abbruch);
                await tx.CommitAsync(abbruch);
                Console.WriteLine($"Migration {Path.GetFileName(skript)} eingespielt ({gespeichert} → {pruefwert})");
                return false;
            }

            // Frische, leere Datenbank (z. B. vom postgres-Abbild über POSTGRES_DB angelegt): Schema einfach anlegen
            var leer = gespeichert is null && await db.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM pg_tables WHERE schemaname = 'public'").SingleAsync(abbruch) == 0;
            if (!leer)
            {
                if (!beiAbweichungNeuAnlegen)
                {
                    throw new DatenbankschemaVeraltetException(
                        $"Das Schema der Datenbank „{verbindung.Database}“ ({gespeichert ?? "unbekannt"}) passt nicht zum Modell ({pruefwert}). " +
                        "In der Entwicklungsphase ohne Migrationen: Datenbank löschen oder Datenbank:BeiAbweichungNeuAnlegen=true setzen.");
                }

                await db.Database.EnsureDeletedAsync(abbruch);
            }
        }

        await db.Database.EnsureCreatedAsync(abbruch);
        foreach (var sql in Zusatzschema.Anweisungen())
        {
            await db.Database.ExecuteSqlRawAsync(sql, abbruch);
        }

        await db.Database.ExecuteSqlRawAsync("INSERT INTO \"Schemaversion\" (\"Pruefwert\") VALUES ({0})", [pruefwert], abbruch);
        return true;
    }

    /// <summary>Ordner der Migrationsskripte im Programmverzeichnis; Name „&lt;ist&gt;_&lt;soll&gt;.sql“ (Prüfwerte, siehe Migrationen/LIESMICH.md).</summary>
    public static string Migrationsordner => Path.Combine(AppContext.BaseDirectory, "Migrationen");

    public static string? Migrationsskript(string ist, string soll)
    {
        var pfad = Path.Combine(Migrationsordner, $"{ist}_{soll}.sql");
        return File.Exists(pfad) ? pfad : null;
    }

    /// <summary>
    /// Was ein Start DIESER Version mit der vorhandenen Datenbank täte – ohne etwas zu ändern (Vorabprüfung beim Ausrollen,
    /// <c>SchulPerfekt.Web.dll --datenbankstand</c>; gleiches Muster wie VhsPerfekt).
    /// </summary>
    public static async Task<Datenbankzustand> StandAsync(PostgresDatenbank db, CancellationToken abbruch = default)
    {
        var soll = SchemaPruefwert(db);
        var verbindung = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        var name = verbindung.Database ?? "?";
        try
        {
            if (!await DatenbankVorhandenAsync(verbindung, abbruch))
            {
                return new(name, Standart.Neu, null, soll, "fehlt – wird beim Start angelegt (mit Start- und Demodaten, falls eingeschaltet)");
            }

            var ist = await GespeicherterPruefwertAsync(db, abbruch);
            if (ist == soll)
            {
                return new(name, Standart.Aktuell, ist, soll, "passt");
            }

            if (ist is null && await db.Database.SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM pg_tables WHERE schemaname = 'public'").SingleAsync(abbruch) == 0)
            {
                return new(name, Standart.Neu, null, soll, "leer – Schema wird beim Start angelegt");
            }

            return ist is not null && Migrationsskript(ist, soll) is { } skript
                ? new(name, Standart.Migrierbar, ist, soll, $"Migration {Path.GetFileName(skript)} wird beim Start eingespielt")
                : new(name, Standart.Neuaufbau, ist, soll, "Schema weicht ab, kein Migrationsskript – nur Neuaufbau (-DbNeu) hilft");
        }
        catch (Exception e) when (e is NpgsqlException or TimeoutException or InvalidOperationException)
        {
            return new(name, Standart.KeineVerbindung, null, soll, e.Message);
        }
    }

    private static async Task<bool> DatenbankVorhandenAsync(NpgsqlConnectionStringBuilder verbindung, CancellationToken abbruch)
    {
        var admin = new NpgsqlConnectionStringBuilder(verbindung.ConnectionString) { Database = "postgres", Pooling = false };
        await using var con = new NpgsqlConnection(admin.ConnectionString);
        await con.OpenAsync(abbruch);
        await using var cmd = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @n", con);
        cmd.Parameters.AddWithValue("n", verbindung.Database!);
        return await cmd.ExecuteScalarAsync(abbruch) is not null;
    }

    private static async Task<string?> GespeicherterPruefwertAsync(DbContext db, CancellationToken abbruch)
    {
        var vorhanden = await db.Database.SqlQueryRaw<bool>("SELECT to_regclass('\"Schemaversion\"') IS NOT NULL AS \"Value\"").SingleAsync(abbruch);
        return vorhanden
            ? await db.Database.SqlQueryRaw<string>("SELECT \"Pruefwert\" AS \"Value\" FROM \"Schemaversion\" LIMIT 1").FirstOrDefaultAsync(abbruch)
            : null;
    }
}

public sealed class DatenbankschemaVeraltetException(string meldung) : Exception(meldung);

/// <summary>Was ein Start dieser Version mit der Datenbank täte (Exitcodes für Skripte: <see cref="Datenbankzustand.Exitcode"/>).</summary>
public enum Standart
{
    /// <summary>Datenbank fehlt oder ist leer: wird beim Start angelegt.</summary>
    Neu,

    /// <summary>Schema passt zu dieser Version.</summary>
    Aktuell,

    /// <summary>Schema weicht ab, ein Migrationsskript führt es über; der Start spielt es ein.</summary>
    Migrierbar,

    /// <summary>Schema weicht ab, kein Migrationsskript: der Start bricht ab („passt nicht zum Modell“), nur ein Neuaufbau hilft (-DbNeu).</summary>
    Neuaufbau,

    /// <summary>Server nicht erreichbar oder Anmeldung abgelehnt.</summary>
    KeineVerbindung,
}

public sealed record Datenbankzustand(string Datenbank, Standart Stand, string? Ist, string Soll, string Hinweis)
{
    /// <summary>0 = startbereit, 3 = Neuaufbau nötig, 5 = keine Verbindung (wie VhsPerfekt).</summary>
    public int Exitcode => Stand switch { Standart.KeineVerbindung => 5, Standart.Neuaufbau => 3, _ => 0 };

    /// <summary>Eine Zeile für Skripte: „DATENBANKSTAND|haupt|Datenbank|Stand|ist|soll|Hinweis“.</summary>
    public string Zeile => $"DATENBANKSTAND|haupt|{Datenbank}|{Stand}|{Ist ?? "-"}|{Soll}|{Hinweis.ReplaceLineEndings(" ")}";
}
