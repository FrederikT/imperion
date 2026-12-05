using Conquer.Server.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Conquer.Server.Tests;

public sealed class MigrationTests
{
    [Fact]
    public void Model_HasNoChangesWithoutMigration()
    {
        // Wer das Modell ändert, muss eine Migration anlegen (ADR-0004 Nachtrag 2)
        var options = new DbContextOptionsBuilder<ConquerDbContext>().UseSqlite("Data Source=:memory:").Options;
        using var db = new ConquerDbContext(options);
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
