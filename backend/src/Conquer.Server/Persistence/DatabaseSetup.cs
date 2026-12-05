using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Conquer.Server.Persistence;

/// <summary>
/// Bringt die Datenbank per EF-Core-Migrationen auf den aktuellen Stand (ADR-0004 Nachtrag 2). Dateien aus der Zeit
/// vor den Migrationen (angelegt mit <c>EnsureCreated</c>) werden einmalig übernommen: fehlende Spalte ergänzen und
/// <c>InitialCreate</c> als angewendet eintragen, damit gespeicherte Partien erhalten bleiben.
/// </summary>
internal static class DatabaseSetup
{
    public static async Task MigrateAsync(ConquerDbContext db)
    {
        await db.Database.OpenConnectionAsync().ConfigureAwait(false);
        try
        {
            if (await CountAsync(db, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Games'").ConfigureAwait(false) == 1
                && await CountAsync(db, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsHistory'").ConfigureAwait(false) == 0)
            {
                await AdoptEnsureCreatedAsync(db).ConfigureAwait(false);
            }

            await db.Database.MigrateAsync().ConfigureAwait(false);
        }
        finally
        {
            await db.Database.CloseConnectionAsync().ConfigureAwait(false);
        }
    }

    private static async Task AdoptEnsureCreatedAsync(ConquerDbContext db)
    {
        const string tables = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Games', 'Seats', 'GameEvents', 'ProcessedActions')";
        if (await CountAsync(db, tables).ConfigureAwait(false) != 4)
        {
            throw new InvalidOperationException("Datenbank unvollständig: nicht alle Tabellen aus InitialCreate vorhanden, Übernahme abgebrochen.");
        }

        // Stand vor F-67: Spalte fehlt; alles andere entspricht InitialCreate
        if (await CountAsync(db, "SELECT COUNT(*) FROM pragma_table_info('Seats') WHERE name = 'DiceStyle'").ConfigureAwait(false) == 0)
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Seats ADD COLUMN DiceStyle TEXT NULL").ConfigureAwait(false);
        }

        var history = db.GetService<IHistoryRepository>();
        await db.Database.ExecuteSqlRawAsync(history.GetCreateScript()).ConfigureAwait(false);
        await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(db.Database.GetMigrations().First(), ProductInfo.GetVersion()))).ConfigureAwait(false);
    }

    private static async Task<long> CountAsync(ConquerDbContext db, string sql)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync().ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture);
    }
}
