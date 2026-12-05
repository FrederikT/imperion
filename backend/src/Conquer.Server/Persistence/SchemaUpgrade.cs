using Microsoft.EntityFrameworkCore;

namespace Conquer.Server.Persistence;

/// <summary>
/// Ergänzt Spalten, die nach dem ersten <c>EnsureCreated</c> dazugekommen sind, damit gespeicherte Partien erhalten
/// bleiben (ADR-0004 Nachtrag). shortcut: nur additive Spalten; vor der ersten Veröffentlichung auf EF-Migrationen umstellen.
/// </summary>
internal static class SchemaUpgrade
{
    public static async Task ApplyAsync(ConquerDbContext db)
    {
        var connection = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync().ConfigureAwait(false);
        try
        {
            await using var check = connection.CreateCommand();
            check.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Seats') WHERE name = 'DiceStyle'";
            if (Convert.ToInt64(await check.ExecuteScalarAsync().ConfigureAwait(false), System.Globalization.CultureInfo.InvariantCulture) == 0)
            {
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE Seats ADD COLUMN DiceStyle TEXT NULL").ConfigureAwait(false);
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync().ConfigureAwait(false);
        }
    }
}
