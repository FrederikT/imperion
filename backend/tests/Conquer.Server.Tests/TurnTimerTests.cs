using Conquer.Application.Games;
using Conquer.Application.Lobbies;
using Conquer.Engine.Actions;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Conquer.Server.Tests;

/// <summary>GR-S-14 (F-60, E-33): Zug-Timer im Server.</summary>
public sealed class TurnTimerTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 16, 0, 0, TimeSpan.Zero));
    private readonly ConquerFactory _base = new(ConquerFactory.NewDatabasePath());
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _factory;

    public TurnTimerTests() =>
        _factory = _base.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _base.DisposeAsync();
        GameHubTests.TryDelete(_base.DatabasePath);
    }

    private TurnTimer Timer => _factory.Services.GetRequiredService<TurnTimer>();

    private async Task<GameSession> NewGameAsync(int minutes, int perTurn = 1)
    {
        _ = Timer;
        var games = _factory.Services.GetRequiredService<GameService>();
        var created = await games.CreateGameAsync(
            [new SeatRequest("Anna", SeatKind.Human, 1), new SeatRequest("Ben", SeatKind.Human, 2)],
            RuleSet.Classic with { TurnTimeLimitMinutes = minutes, InitialPlacementPerTurn = perTurn }, 11);
        var session = (await games.GetAsync(created.Value.GameId))!;
        Timer.Watch(session.Id); // wie beim Anbinden
        return session;
    }

    private async Task ArmedAsync(int expected = 1)
    {
        for (var i = 0; i < 200 && Timer.Waiting != expected; i++)
        {
            await Task.Delay(25);
        }

        Assert.Equal(expected, Timer.Waiting);
        await Task.Delay(50); // Task.Delay am FakeTimeProvider ist registriert
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(30);
        }

        Assert.True(condition());
    }

    private async Task Submit(GameSession session, GameAction action)
    {
        var broadcaster = _factory.Services.GetRequiredService<GameBroadcaster>();
        var result = await session.SubmitAsync(session.State.CurrentPlayer, Guid.NewGuid(), session.State.Version, action,
            (accepted, next) => broadcaster.BroadcastAsync(session, accepted, next));
        Assert.True(result.Accepted, result.ErrorCode);
    }

    [Fact]
    public async Task WhenTheTimeRunsOutTheStepEnds()
    {
        var session = await NewGameAsync(2);
        await ArmedAsync();
        var (seat, version) = (session.State.CurrentPlayer, session.State.Version);

        _clock.Advance(TimeSpan.FromSeconds(119));
        await Task.Delay(100);
        Assert.Equal(version, session.State.Version);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await UntilAsync(() => session.State.Version > version);
        Assert.NotEqual(seat, session.State.CurrentPlayer);
    }

    [Fact]
    public async Task AStepInTimeStartsANewClock()
    {
        var session = await NewGameAsync(2);
        await ArmedAsync();
        _clock.Advance(TimeSpan.FromSeconds(100));

        var s = session.State;
        await Submit(session, new PlaceArmies(s.Territories.First(t => t.Value.Owner == s.CurrentPlayer).Key, s.PlacementQuota));
        await Task.Delay(200);
        var version = session.State.Version;

        _clock.Advance(TimeSpan.FromSeconds(100)); // 200 s seit Start, aber nur 100 s im neuen Schritt
        await Task.Delay(150);
        Assert.Equal(version, session.State.Version);
    }

    [Fact]
    public async Task APartialPlacementKeepsTheStepClockRunning()
    {
        var session = await NewGameAsync(2, perTurn: 3);
        await ArmedAsync();
        _clock.Advance(TimeSpan.FromSeconds(100));

        var s = session.State;
        var seat = s.CurrentPlayer;
        await Submit(session, new PlaceArmies(s.Territories.First(t => t.Value.Owner == seat).Key, 1));
        await Task.Delay(200);
        var version = session.State.Version;
        Assert.Equal(seat, session.State.CurrentPlayer);

        _clock.Advance(TimeSpan.FromSeconds(20)); // 120 s im selben Setzschritt (E-57)
        await UntilAsync(() => session.State.Version > version);
        Assert.NotEqual(seat, session.State.CurrentPlayer);
    }

    [Fact]
    public async Task RapidStepsLeaveTheLatestClockRunning()
    {
        var session = await NewGameAsync(2);
        await ArmedAsync();
        for (var i = 0; i < 4; i++)
        {
            // Setzschritte direkt nacheinander: jede Bewertung startet einen eigenen Task (Review-Befund: Überholen)
            var s = session.State;
            await Submit(session, new PlaceArmies(s.Territories.First(t => t.Value.Owner == s.CurrentPlayer).Key, s.PlacementQuota));
        }

        var (seat, version) = (session.State.CurrentPlayer, session.State.Version);
        // Die letzte Bewertung kann noch laufen, wenn die Uhr vorrückt: in Schritten vorstellen statt einmal um 2 min
        for (var i = 0; i < 60 && session.State.Version == version; i++) // bis 15 min Spielzeit, endet beim Zugende
        {
            _clock.Advance(TimeSpan.FromSeconds(15));
            await Task.Delay(50);
        }

        await UntilAsync(() => session.State.Version > version); // hängt eine Uhr, bleibt der Zug für immer stehen
        Assert.NotEqual(seat, session.State.CurrentPlayer);
    }

    [Fact]
    public async Task NoClockWithoutALimitOrDuringAPause()
    {
        await NewGameAsync(0);
        await Task.Delay(200);
        Assert.Equal(0, Timer.Waiting);

        var session = await NewGameAsync(2);
        await ArmedAsync();
        var paused = await session.SubmitSystemAsync(session.State.Version, new PauseGame(_clock.GetUtcNow().AddMinutes(5), session.State.CurrentPlayer),
            (a, n) => _factory.Services.GetRequiredService<GameBroadcaster>().BroadcastAsync(session, a, n));
        Assert.True(paused.Accepted);
        await ArmedAsync(0);

        _clock.Advance(TimeSpan.FromMinutes(5));
        await Task.Delay(100);
        Assert.NotNull(session.State.Pause); // Pause bleibt, kein Zugende
    }

    [Fact]
    public void LobbyGamesCarryTheChosenLimit()
    {
        Assert.Equal(5, new LobbyOptions(TurnTimeLimitMinutes: 5).ToRuleSet().TurnTimeLimitMinutes);
        Assert.Equal(0, new LobbyOptions().ToRuleSet().TurnTimeLimitMinutes);
    }
}
