using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace SchulPerfekt.Application.Zugang;

/// <summary>
/// Anmeldekonto nach ASP.NET Core Identity (Passwort-Hash, Sperre nach Fehlversuchen, Sicherheitsstempel, zweiter Faktor, Passkeys,
/// verknüpfte Identitätsdienste). Die Id ist die Id der Person bzw. des Fachkontos – Rollen und Rechte bleiben im Fachmodell, das
/// Anmeldekonto weiß nur, WIE sich jemand ausweist. Gemeinsamer Baustein „Anmeldung“ (gleich in SchulPerfekt und VhsPerfekt).
/// </summary>
public sealed class Anmeldekonto : IdentityUser<Guid>
{
    /// <summary>Letzte erfolgreiche Anmeldung (für die Übersicht der Zugänge).</summary>
    public DateTimeOffset? LetzteAnmeldung { get; set; }
}

/// <summary>Tabellennamen der Identity-Tabellen (deutsch, eigener Präfix statt „AspNet…“).</summary>
public static class AnmeldeModell
{
    /// <summary>
    /// Identity liest die Schemaversion (3 = mit Passkeys) aus den Diensten der Anwendung. Kontexte außerhalb der Anwendung (Entwurfszeit der
    /// Migrationen, Tests) bekommen sie hierüber – sonst wiche ihr Modell von dem der laufenden Anwendung ab.
    /// </summary>
    public static readonly IServiceProvider Schema = new ServiceCollection()
        .Configure<IdentityOptions>(o => o.Stores.SchemaVersion = IdentitySchemaVersions.Version3)
        .BuildServiceProvider();

    /// <summary>Für Kontexte, die nicht aus der Anwendung kommen: Identity-Schemaversion wie im Betrieb.</summary>
    public static DbContextOptionsBuilder<T> MitAnmeldeSchema<T>(this DbContextOptionsBuilder<T> o)
        where T : DbContext
    {
        ArgumentNullException.ThrowIfNull(o);
        return o.UseApplicationServiceProvider(Schema);
    }

    public static void Konfigurieren(ModelBuilder m)
    {
        ArgumentNullException.ThrowIfNull(m);
        m.Entity<Anmeldekonto>(e =>
        {
            e.ToTable("Anmeldekonten");
            e.Property(k => k.UserName).HasMaxLength(100);
            e.Property(k => k.NormalizedUserName).HasMaxLength(100);
            e.Property(k => k.Email).HasMaxLength(256);
            e.Property(k => k.NormalizedEmail).HasMaxLength(256);
        });
        m.Entity<IdentityUserClaim<Guid>>().ToTable("AnmeldeClaims");
        m.Entity<IdentityUserLogin<Guid>>().ToTable("AnmeldeVerknuepfungen");
        m.Entity<IdentityUserToken<Guid>>().ToTable("AnmeldeTokens");
        // Passkeys wie Identity-Schema 3. Zur Laufzeit legt Identity das selbst an (Schemaversion aus den Optionen); zur Entwurfszeit der
        // Migrationen fehlen die Optionen – dann hier dasselbe Modell, damit Migration und Laufzeit übereinstimmen.
        m.Entity<IdentityUserPasskey<Guid>>(e =>
        {
            e.ToTable("AnmeldePasskeys");
            e.HasKey(p => p.CredentialId);
            e.Property(p => p.CredentialId).HasMaxLength(1024);
            if (e.Metadata.FindComplexProperty(nameof(IdentityUserPasskey<Guid>.Data)) is null)
            {
                e.ComplexProperty(p => p.Data).ToJson();
                e.HasOne<Anmeldekonto>().WithMany().HasForeignKey(p => p.UserId).IsRequired().OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(p => p.UserId);
            }
        });
    }
}
