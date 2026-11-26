using Microsoft.EntityFrameworkCore;
using SchulPerfekt.Application.Kern;
using SchulPerfekt.Domain.Betrieb;
using SchulPerfekt.Domain.Gemeinsam;

namespace SchulPerfekt.Infrastructure.Persistenz;

/// <summary>
/// Rücknahme eines ganzen Vorgangs über alle bitemporalen Tabellen (FK-03 „Rückgängig“: alle Versionen des Vorgangs werden ersetzt):
/// Versionen, die der Vorgang angelegt hat, gelten als ersetzt durch den Rücknahmevorgang; Versionen, die er ersetzt hat, werden als neue
/// Versionen des Rücknahmevorgangs wiederhergestellt. Noch nicht versendete Ausgänge werden zurückgezogen.
/// </summary>
public sealed class Vorgangsruecknahme(Application.Daten.Datenbank db) : IVorgangsruecknahme
{
    public async Task<int> ZuruecknehmenAsync(Guid vorgangId, Guid ruecknahmeId, CancellationToken abbruch = default)
    {
        var anzahl = 0;
        // eine Transaktion: die Ausschlussbedingungen sind aufgeschoben und werden erst am Ende geprüft
        await using var transaktion = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(abbruch) : null;
        foreach (var typ in Application.Daten.Datenbank.Entitaetstypen.Where(t => typeof(BitemporaleVersion).IsAssignableFrom(t)))
        {
            var entitaet = db.Model.FindEntityType(typ)!;
            var tabelle = entitaet.GetTableName()!;
            var spalten = entitaet.GetProperties().Select(p => p.GetColumnName()).ToList();
            var auswahl = string.Join(", ", spalten.Select(s => s switch
            {
                "Id" => "gen_random_uuid()",
                "ErfasstDurchId" => "{1}",
                "ErsetztDurchId" => "NULL",
                _ => $"\"{s}\"",
            }));
            var liste = string.Join(", ", spalten.Select(s => $"\"{s}\""));
            // erst die vom Vorgang ersetzten Versionen als neue Versionen wiederherstellen …
            // Tabellen- und Spaltennamen stammen aus dem EF-Modell, Werte gehen als Parameter.
            var einfuegen =
                $"INSERT INTO \"{tabelle}\" ({liste}) SELECT {auswahl.Replace("{1}", "@p1", StringComparison.Ordinal)} FROM \"{tabelle}\" WHERE \"ErsetztDurchId\" = @p0 AND \"ErfasstDurchId\" <> @p0";
            var wieder = await db.Database.ExecuteSqlRawAsync(einfuegen,
                [new Npgsql.NpgsqlParameter("p0", vorgangId), new Npgsql.NpgsqlParameter("p1", ruecknahmeId)], abbruch);
            // … dann die vom Vorgang angelegten Versionen ersetzen (nicht die eben wiederhergestellten).
            var aktualisieren = $"UPDATE \"{tabelle}\" SET \"ErsetztDurchId\" = @p1 WHERE \"ErfasstDurchId\" = @p0 AND \"ErsetztDurchId\" IS NULL";
            var ersetzt = await db.Database.ExecuteSqlRawAsync(aktualisieren,
                [new Npgsql.NpgsqlParameter("p0", vorgangId), new Npgsql.NpgsqlParameter("p1", ruecknahmeId)], abbruch);
            anzahl += wieder + ersetzt;
        }

        await db.Database.ExecuteSqlRawAsync(
            "UPDATE \"Postausgangseintrag\" SET \"Status\" = @p1 WHERE \"VorgangId\" = @p0 AND \"Status\" = @p2",
            [new Npgsql.NpgsqlParameter("p0", vorgangId), new Npgsql.NpgsqlParameter("p1", nameof(Ausgangsstatus.Zurueckgezogen)), new Npgsql.NpgsqlParameter("p2", nameof(Ausgangsstatus.Wartend))],
            abbruch);
        if (transaktion is not null)
        {
            await transaktion.CommitAsync(abbruch);
        }

        return anzahl;
    }
}
