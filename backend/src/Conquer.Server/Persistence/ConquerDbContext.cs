using Microsoft.EntityFrameworkCore;

namespace Conquer.Server.Persistence;

/// <summary>Partie mit aktuellem Snapshot (ADR-0004). <see cref="Version"/> ist Concurrency Token.</summary>
internal sealed class GameRecord
{
    public Guid Id { get; set; }

    public string Status { get; set; } = "running";

    public long Version { get; set; }

    public string SnapshotJson { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<SeatRecord> Seats { get; set; } = [];
}

/// <summary>Sitz einer Partie; gespeichert wird nur der Hash des Tokens (NF-14).</summary>
internal sealed class SeatRecord
{
    public Guid GameId { get; set; }

    public int SeatIndex { get; set; }

    public string TokenHash { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public int Color { get; set; }

    public string Kind { get; set; } = "";

    /// <summary>Würfelstil (F-67), <c>null</c> = Standard.</summary>
    public string? DiceStyle { get; set; }

    /// <summary>Kartenmuster (F-70), <c>null</c> = Standard.</summary>
    public string? Pattern { get; set; }
}

/// <summary>Ereignisprotokoll: alle Ereignisse einer Version (vollständig, serverintern).</summary>
internal sealed class GameEventRecord
{
    public Guid GameId { get; set; }

    public long Version { get; set; }

    public int Sequence { get; set; }

    public string Type { get; set; } = "";

    public string PayloadJson { get; set; } = "";
}

/// <summary>Verarbeitete Aktionen (Idempotenz über Neustarts hinweg nachvollziehbar, ADR-0002).</summary>
internal sealed class ProcessedActionRecord
{
    public Guid GameId { get; set; }

    public Guid ActionId { get; set; }

    public long ResultVersion { get; set; }
}

/// <summary>EF-Core-Kontext für SQLite (ADR-0004); kein providerspezifisches SQL.</summary>
internal sealed class ConquerDbContext(DbContextOptions<ConquerDbContext> options) : DbContext(options)
{
    public DbSet<GameRecord> Games => Set<GameRecord>();

    public DbSet<SeatRecord> Seats => Set<SeatRecord>();

    public DbSet<GameEventRecord> GameEvents => Set<GameEventRecord>();

    public DbSet<ProcessedActionRecord> ProcessedActions => Set<ProcessedActionRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GameRecord>(e =>
        {
            e.HasKey(g => g.Id);
            e.Property(g => g.Version).IsConcurrencyToken();
            e.Property(g => g.Status).HasMaxLength(16);
            e.HasMany(g => g.Seats).WithOne().HasForeignKey(s => s.GameId);
        });
        modelBuilder.Entity<SeatRecord>(e =>
        {
            e.HasKey(s => new { s.GameId, s.SeatIndex });
            e.Property(s => s.TokenHash).HasMaxLength(64);
            e.Property(s => s.DisplayName).HasMaxLength(32);
            e.Property(s => s.Kind).HasMaxLength(16);
            e.Property(s => s.DiceStyle).HasMaxLength(16);
            e.Property(s => s.Pattern).HasMaxLength(16);
        });
        modelBuilder.Entity<GameEventRecord>(e =>
        {
            e.HasKey(x => new { x.GameId, x.Version, x.Sequence });
            e.Property(x => x.Type).HasMaxLength(64);
        });
        modelBuilder.Entity<ProcessedActionRecord>(e => e.HasKey(x => new { x.GameId, x.ActionId }));
    }
}
