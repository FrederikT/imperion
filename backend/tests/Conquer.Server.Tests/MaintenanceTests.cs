using Conquer.Application.Games;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;
using Conquer.Server.Maintenance;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Conquer.Server.Tests;

/// <summary>Issue #19: Rate-Limit je Verbindung/IP, Verdrängung inaktiver Sitzungen, Bereinigung nach NF-15.</summary>
public sealed class MaintenanceTests
{
    private static ConquerFactory Factory(params (string Key, string Value)[] settings) =>
        new(ConquerFactory.NewDatabasePath(), settings: settings.ToDictionary(s => s.Key, s => (string?)s.Value));

    [Fact]
    public async Task CreateGame_IsLimitedPerAddress()
    {
        await using var factory = Factory(("Conquer:CreateGamesPerMinute", "2"));
        await using var c = await factory.ConnectAsync();

        await Hub.CreateAsync(c, seed: null);
        await Hub.CreateAsync(c, seed: null);
        var error = await Assert.ThrowsAsync<HubException>(() => Hub.CreateAsync(c, seed: null));

        Assert.Contains("rate.limited", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OtherCalls_AreLimitedPerConnectionWithAShortBurst()
    {
        await using var factory = Factory(("Conquer:CallsPerSecond", "2"));
        await using var first = await factory.ConnectAsync();
        await using var second = await factory.ConnectAsync();

        // Stoß bis zum Doppelten (4) plus Nachfüllung über die Laufzeit; der Rest wird abgelehnt. Robust gegen langsame
        // Läufer: erlaubt sind höchstens 4 + 2 je angefangener Sekunde (Review #31).
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var accepted = 0;
        var rejected = 0;
        for (var i = 0; i < 30; i++)
        {
            try
            {
                await first.InvokeAsync<string>("Ping", "x");
                accepted++;
            }
            catch (HubException ex) when (ex.Message.Contains("rate.limited", StringComparison.Ordinal))
            {
                rejected++;
            }
        }

        var allowed = 4 + (2 * ((int)watch.Elapsed.TotalSeconds + 1));
        Assert.True(rejected > 0, "keine Ablehnung");
        Assert.InRange(accepted, 4, allowed);

        // Eine andere Verbindung hat ihr eigenes Kontingent
        Assert.Equal("y", await second.InvokeAsync<string>("Ping", "y"));
    }

    [Fact]
    public async Task IdleSessionsAreEvictedAndReloadedFromStorage()
    {
        await using var factory = Factory();
        await using var c = await factory.ConnectAsync();
        var (gameId, tokens) = await Hub.CreateAsync(c);
        var games = factory.Services.GetRequiredService<GameService>();
        Assert.Equal(1, games.CachedSessions);

        Assert.Equal(0, games.EvictIdle(TimeSpan.FromMinutes(30))); // gerade benutzt
        Assert.Equal(1, games.EvictIdle(TimeSpan.Zero - TimeSpan.FromSeconds(1)));
        Assert.Equal(0, games.CachedSessions);

        // Nach der Verdrängung geht die Partie unverändert weiter
        var attach = await Hub.AttachAsync(c, gameId, tokens);
        var view = attach.GetProperty("view");
        var (seat, action) = Hub.PlaceFirst(view);
        var result = await Hub.SubmitAsync(c, gameId, seat, view.GetProperty("version").GetInt64(), action);
        Assert.True(result.GetProperty("accepted").GetBoolean(), result.ToString());
        Assert.Equal(1, games.CachedSessions);
    }

    [Fact]
    public async Task EvictedSessionNeverWritesAgainAndCallersGetAFreshOne()
    {
        // Review #31: Wer die verdrängte Sitzung noch hält, darf nicht neben der neu geladenen schreiben.
        await using var factory = Factory();
        var games = factory.Services.GetRequiredService<GameService>();
        var gameId = (await games.CreateGameAsync([new("Anna", SeatKind.Human, 1), new("Ben", SeatKind.Human, 2)], seed: 4)).Value.GameId;
        var old = (await games.GetAsync(gameId))!;

        Assert.Equal(1, games.EvictIdle(TimeSpan.FromSeconds(-1)));
        Assert.True(old.Evicted);

        var state = old.State;
        var action = new Conquer.Engine.Actions.PlaceArmies(state.Territories.First(t => t.Value.Owner == state.CurrentPlayer).Key, state.PlacementQuota);
        var stale = await old.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, action);
        Assert.False(stale.Accepted);
        Assert.Equal(SessionErrors.StaleVersion, stale.ErrorCode);

        var fresh = (await games.GetAsync(gameId))!;
        Assert.NotSame(old, fresh);
        Assert.True((await fresh.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, action)).Accepted);
    }

    [Fact]
    public async Task GameWithNeutralArmyReloadsFromStorageAfterEviction()
    {
        // Review #37: neutraler Sitz (Art Neutral, Farbe 0) übersteht Speichern, Verdrängung und Neuladen
        await using var factory = Factory();
        var games = factory.Services.GetRequiredService<GameService>();
        var created = (await games.CreateGameAsync([new("Anna", SeatKind.Human, 1), new("Ben", SeatKind.Human, 2)],
            RuleSet.Classic with { TwoPlayer = TwoPlayerRule.NeutralArmy }, seed: 6)).Value;
        var before = (await games.GetAsync(created.GameId))!.State;

        Assert.Equal(1, games.EvictIdle(TimeSpan.FromSeconds(-1)));
        var reloaded = (await games.GetAsync(created.GameId))!;

        Assert.True(before.ContentEquals(reloaded.State));
        Assert.Equal(3, reloaded.Seats.Length);
        Assert.Equal((GameService.NeutralName, SeatKind.Neutral, 0), (reloaded.Seats[2].Name, reloaded.Seats[2].Kind, reloaded.Seats[2].ColorId));
        Assert.Equal(2, created.Tokens.Length);
        Assert.Equal([0, 1], GameService.AuthorizedSeats(reloaded, created.Tokens).ToArray()); // der neutrale Sitz 2 nie
    }

    [Fact]
    public async Task FinishedGamesAreDeletedAfterRetentionRunningOnesNever()
    {
        await using var factory = Factory(("Conquer:FinishedGameRetentionDays", "30"));
        var repository = factory.Services.GetRequiredService<IGameRepository>();
        var maintenance = factory.Services.GetRequiredService<MaintenanceService>();
        var running = await CreateAsync(repository, seed: 1);
        var finished = await CreateAsync(repository, seed: 2);
        await FinishAsync(repository, finished);

        // Frisch beendet: bleibt (30 Tage)
        Assert.Equal((0, 0), await maintenance.RunOnceAsync(CancellationToken.None));
        Assert.NotNull(await repository.LoadAsync(finished, CancellationToken.None));

        // Stichtag nach dem Ende: beendete Partie samt Sitzen und Ereignissen weg, laufende bleibt
        var deleted = await repository.DeleteFinishedBeforeAsync(DateTimeOffset.UtcNow.AddMinutes(1), CancellationToken.None);
        Assert.Equal([finished], deleted);
        Assert.Null(await repository.LoadAsync(finished, CancellationToken.None));
        Assert.NotNull(await repository.LoadAsync(running, CancellationToken.None));
        Assert.Equal(0, await CountAsync(factory, "GameEvents", finished));
        Assert.Equal(0, await CountAsync(factory, "Seats", finished));
        Assert.Equal(2, await CountAsync(factory, "Seats", running));
    }

    [Fact]
    public async Task ProcessedActionsAreRemovedAtGameEnd()
    {
        await using var factory = Factory();
        var repository = factory.Services.GetRequiredService<IGameRepository>();
        var gameId = await CreateAsync(repository, seed: 3);
        var (state, _) = (await repository.LoadAsync(gameId, CancellationToken.None))!.Value;
        await repository.SaveAsync(gameId, state with { Version = state.Version + 1 }, [], Guid.NewGuid(), CancellationToken.None);
        Assert.Equal(1, await CountAsync(factory, "ProcessedActions", gameId));

        await FinishAsync(repository, gameId);

        Assert.Equal(0, await CountAsync(factory, "ProcessedActions", gameId));
    }

    private static async Task<Guid> CreateAsync(IGameRepository repository, ulong seed)
    {
        var state = GameSetup.Create(TestMap, [new(SeatKind.Human, 1), new(SeatKind.Human, 2)], RuleSet.Classic, seed).Value.State;
        var id = Guid.NewGuid();
        await repository.CreateAsync(id, state, [new SeatInfo(0, "Anna", SeatKind.Human, 1, "a"), new SeatInfo(1, "Ben", SeatKind.Human, 2, "b")],
            CancellationToken.None);
        return id;
    }

    /// <summary>Speichert den Zustand als beendet (Phase GameOver), wie es die Sitzung beim Sieg tut.</summary>
    private static async Task FinishAsync(IGameRepository repository, Guid gameId)
    {
        var (state, _) = (await repository.LoadAsync(gameId, CancellationToken.None))!.Value;
        var over = state with { Version = state.Version + 1, Phase = GamePhase.GameOver, Winner = 0 };
        await repository.SaveAsync(gameId, over, [], Guid.NewGuid(), CancellationToken.None);
    }

    private static readonly Conquer.Engine.Maps.MapDefinition TestMap = Conquer.Engine.Maps.MapLoader.Parse(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "classic", "map.json")));

    private static async Task<long> CountAsync(ConquerFactory factory, string table, Guid gameId)
    {
        await using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={factory.DatabasePath};Pooling=False");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Tabellenname stammt aus dem Test selbst, nicht aus Eingaben
        command.CommandText = $"SELECT COUNT(*) FROM \"{table}\" WHERE \"GameId\" = $id";
#pragma warning restore CA2100
        command.Parameters.AddWithValue("$id", gameId.ToString().ToUpperInvariant());
        var count = (long)(await command.ExecuteScalarAsync())!;
        if (count == 0)
        {
            command.Parameters["$id"].Value = gameId.ToString();
            count = (long)(await command.ExecuteScalarAsync())!;
        }

        return count;
    }
}
