using Conquer.Application.Games;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Time.Testing;

namespace Conquer.Server.Tests;

/// <summary>GR-A-08 (E-28, ADR-0007): Zeitlimit der manuellen Verteidigerwahl.</summary>
public sealed class DefenseTimerTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly ConquerFactory _base = new(ConquerFactory.NewDatabasePath());
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _factory;
    private string[]? _tokens;

    private async Task<HubConnection> ConnectAsync()
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "hubs/game"), o =>
            {
                o.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    public DefenseTimerTests() =>
        _factory = _base.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _base.DisposeAsync();
        GameHubTests.TryDelete(_base.DatabasePath);
    }

    /// <summary>Lässt die Hintergrundprüfung (Task.Run) laufen, bevor die Uhr weiterläuft.</summary>
    private static Task Settle() => Task.Delay(300);

    private async Task Advance(int seconds)
    {
        await Settle();
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        await Settle();
    }

    private async Task<SubmitResult> Submit(GameSession session, int seat, GameAction action)
    {
        var broadcaster = _factory.Services.GetRequiredService<GameBroadcaster>();
        var result = await session.SubmitAsync(seat, Guid.NewGuid(), session.State.Version, action,
            (accepted, next) => broadcaster.BroadcastAsync(session, accepted, next));
        Assert.True(result.Accepted, result.ErrorCode + ": " + result.Message);
        return result;
    }

    /// <summary>Zwei Menschen mit manueller Verteidigung; Setzrunde und Verstärkung, dann ein Angriff mit echter Wahl.</summary>
    private async Task<GameSession> AwaitingDefenseAsync()
    {
        _ = _factory.Services.GetRequiredService<DefenseTimer>();
        var games = _factory.Services.GetRequiredService<GameService>();
        var created = await games.CreateGameAsync(
            [new SeatRequest("Anna", SeatKind.Human, 1), new SeatRequest("Ben", SeatKind.Human, 2)],
            RuleSet.Classic with { DefenderDice = DefenderDiceRule.Manual }, 11);
        _tokens = [.. created.Value.Tokens];
        var session = (await games.GetAsync(created.Value.GameId))!;
        var map = session.Map;

        while (session.State.Phase != GamePhase.Attack)
        {
            var s = session.State;
            var me = s.CurrentPlayer;
            // Alles auf ein eigenes Land, das an ein fremdes mit mindestens 2 Einheiten grenzt
            var target = s.Territories.Where(kv => kv.Value.Owner == me)
                .Select(kv => kv.Key)
                .FirstOrDefault(id => map.NeighborsOf(id).Any(n => s.Territories[n].Owner != me && s.Territories[n].Armies >= 2))
                ?? s.Territories.First(kv => kv.Value.Owner == me).Key;
            await Submit(session, me, new PlaceArmies(target, s.PlacementQuota));
        }

        var state = session.State;
        var attacker = state.CurrentPlayer;
        var (from, to) = state.Territories.Where(kv => kv.Value.Owner == attacker && kv.Value.Armies >= 2)
            .SelectMany(kv => map.NeighborsOf(kv.Key).Where(n => state.Territories[n].Owner != attacker && state.Territories[n].Armies >= 2)
                .Select(n => (kv.Key, n)))
            .First();
        await Submit(session, attacker, new Attack(from, to, Combat.MaxAttackDice(state.Territories[from].Armies)));
        Assert.Equal(GamePhase.AwaitDefense, session.State.Phase);
        return session;
    }

    /// <summary>Wartet, bis der Zeitgeber seine Wartezeit registriert hat (statt auf eine feste Zeit, Review #68).</summary>
    private async Task TimerArmedAsync()
    {
        var timer = _factory.Services.GetRequiredService<DefenseTimer>();
        for (var i = 0; i < 200 && timer.Waiting == 0; i++)
        {
            await Task.Delay(25);
        }

        Assert.Equal(1, timer.Waiting);
        await Task.Delay(50); // Task.Delay am FakeTimeProvider ist direkt nach TryAdd registriert
    }

    [Fact]
    public async Task WithoutAChoiceTheMaximumIsRolledAfterThirtySeconds()
    {
        var session = await AwaitingDefenseAsync();
        var version = session.State.Version;
        await TimerArmedAsync();

        await Advance(29);
        Assert.Equal(GamePhase.AwaitDefense, session.State.Phase);

        await Advance(1);
        for (var i = 0; i < 50 && session.State.Version == version; i++)
        {
            await Task.Delay(50);
        }

        Assert.Equal(version + 1, session.State.Version);
        Assert.NotEqual(GamePhase.AwaitDefense, session.State.Phase);
        Assert.Null(session.State.PendingAttack);
    }

    [Fact]
    public async Task AChoiceInTimeIsNotOverriddenByTheTimeout()
    {
        var session = await AwaitingDefenseAsync();
        await TimerArmedAsync();
        await Submit(session, session.State.PendingAttack!.DefenderId, new ChooseDefense(1));
        var version = session.State.Version;

        await Advance(60);

        Assert.Equal(version, session.State.Version);
    }

    [Fact]
    public async Task OnlyTheDefendersDeviceCanChooseOverTheHub()
    {
        var session = await AwaitingDefenseAsync();
        var attacker = session.State.CurrentPlayer;
        var defender = session.State.PendingAttack!.DefenderId;
        var tokens = _tokens!;
        await using var c = await ConnectAsync();
        await Hub.AttachAsync(c, session.Id, tokens[attacker]);
        var version = session.State.Version;

        // Angreifer-Gerät für den Verteidiger-Sitz: kein Token
        var foreign = await Hub.SubmitAsync(c, session.Id, defender, version, new { type = "chooseDefense", dice = 1 });
        Assert.Equal(SessionErrors.NotAuthorized, foreign.GetProperty("errorCode").GetString());

        // Angreifer-Sitz selbst: nicht der Verteidiger
        var own = await Hub.SubmitAsync(c, session.Id, attacker, version, new { type = "chooseDefense", dice = 1 });
        Assert.Equal("action.notDefender", own.GetProperty("errorCode").GetString());
        Assert.Equal(version, session.State.Version);
    }

    [Fact]
    public void LobbyGamesAlwaysUseTheManualDefence()
    {
        Assert.Equal(DefenderDiceRule.Manual, new Conquer.Application.Lobbies.LobbyOptions().ToRuleSet().DefenderDice);
    }

    [Fact]
    public void DefenseRequestedIsPublic()
    {
        Assert.False(typeof(PrivateGameEvent).IsAssignableFrom(typeof(DefenseRequested)));
    }
}
