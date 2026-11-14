using System.Collections.Immutable;
using System.Text.Json;
using Conquer.Application.Games;
using Conquer.Application.Protocol;
using Conquer.Engine.Events;
using Conquer.Engine.State;
using Microsoft.EntityFrameworkCore;

namespace Conquer.Server.Persistence;

/// <summary>
/// Persistenz über EF Core/SQLite (ADR-0004): Snapshot + Ereignisprotokoll + verarbeitete Aktion in einer Transaktion,
/// optimistische Nebenläufigkeit über die Version.
/// </summary>
internal sealed class EfGameRepository(IDbContextFactory<ConquerDbContext> factory, TimeProvider clock) : IGameRepository
{
    public async Task CreateAsync(Guid gameId, GameState state, ImmutableArray<SeatInfo> seats, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        db.Games.Add(new GameRecord
        {
            Id = gameId,
            Version = state.Version,
            SnapshotJson = GameJson.SerializeSnapshot(state),
            CreatedAt = now,
            UpdatedAt = now,
            Seats = [.. seats.Select(s => new SeatRecord
            {
                GameId = gameId, SeatIndex = s.Seat, TokenHash = s.TokenHash, DisplayName = s.Name, Color = s.ColorId, Kind = s.Kind.ToString(),
            })],
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAsync(Guid gameId, GameState state, IReadOnlyList<GameEvent> events, Guid actionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(events);

        await using var db = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var game = await db.Games.SingleAsync(g => g.Id == gameId, cancellationToken).ConfigureAwait(false);

        // Optimistische Nebenläufigkeit: nur von der direkten Vorgängerversion aus speichern.
        db.Entry(game).Property(g => g.Version).OriginalValue = state.Version - 1;
        game.Version = state.Version;
        game.SnapshotJson = GameJson.SerializeSnapshot(state);
        game.Status = state.Phase == GamePhase.GameOver ? "finished" : "running";
        game.UpdatedAt = clock.GetUtcNow();

        db.GameEvents.AddRange(events.Select((e, i) => new GameEventRecord
        {
            GameId = gameId,
            Version = state.Version,
            Sequence = i,
            Type = GameJson.TypeName(e.GetType()),
            PayloadJson = JsonSerializer.Serialize(e, GameJson.SnapshotOptions),
        }));
        db.ProcessedActions.Add(new ProcessedActionRecord { GameId = gameId, ActionId = actionId, ResultVersion = state.Version });

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<(GameState State, ImmutableArray<SeatInfo> Seats)?> LoadAsync(Guid gameId, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var game = await db.Games.AsNoTracking().Include(g => g.Seats).SingleOrDefaultAsync(g => g.Id == gameId, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return null;
        }

        var seats = game.Seats.OrderBy(s => s.SeatIndex)
            .Select(s => new SeatInfo(s.SeatIndex, s.DisplayName, Enum.Parse<SeatKind>(s.Kind), s.Color, s.TokenHash))
            .ToImmutableArray();
        return (GameJson.DeserializeSnapshot(game.SnapshotJson), seats);
    }
}
