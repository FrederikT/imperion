using System.Collections.Concurrent;
using System.Text.Json;
using Conquer.Application.Games;
using Conquer.Engine.State;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Conquer.Server.Tests;

/// <summary>M3, Schritt 9.2: KI-Züge auf dem Server (E-17, E-18), KI-Sitze nicht von Clients spielbar, mindestens ein Mensch (E-20).</summary>
public sealed class AiDriverTests : IAsyncDisposable
{
    private readonly ConquerFactory _factory = new(ConquerFactory.NewDatabasePath());

    private static readonly object[] OneHumanTwoAi =
    [
        new { name = "Anna", kind = "human", colorId = 1 },
        new { name = "KI 1", kind = "ai", colorId = 2 },
        new { name = "KI 2", kind = "ai", colorId = 3 },
    ];

    private async Task<GameState> WaitForHumanAsync(Guid gameId)
    {
        var games = _factory.Services.GetRequiredService<GameService>();
        for (var i = 0; i < 500; i++)
        {
            var state = (await games.GetAsync(gameId))!.State;
            if (state.Phase == GamePhase.GameOver || state.Players[state.CurrentPlayer].Kind == SeatKind.Human)
            {
                return state;
            }

            await _factory.Services.GetRequiredService<AiDriver>().WhenIdleAsync(gameId);
            await Task.Yield();
        }

        throw new TimeoutException("Die KI hat den Zug nicht abgegeben.");
    }

    [Fact]
    public async Task AiSeatsPlayAutomaticallyAndEveryVersionIsBroadcast()
    {
        await using var c = await _factory.ConnectAsync();
        var versions = new ConcurrentQueue<long>();
        c.On<JsonElement>("StateChanged", m => versions.Enqueue(m.GetProperty("version").GetInt64()));
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = OneHumanTwoAi, seed = 11 });
        Assert.True(created.GetProperty("ok").GetBoolean(), created.ToString());
        var gameId = created.GetProperty("gameId").GetGuid();
        var token = created.GetProperty("tokens")[0].GetString()!;
        await Hub.AttachAsync(c, gameId, token);

        // Die Menschin setzt, die KI-Sitze setzen von selbst, bis sie wieder dran ist – durch die ganze Setzrunde
        var state = await WaitForHumanAsync(gameId);
        var placements = 0;
        while (state.Phase == GamePhase.InitialPlacement)
        {
            var own = state.Territories.First(t => t.Value.Owner == 0).Key;
            var result = await Hub.SubmitAsync(c, gameId, 0, state.Version, new { type = "placeArmies", territoryId = own, count = state.PlacementQuota });
            Assert.True(result.GetProperty("accepted").GetBoolean(), result.ToString());
            placements++;
            state = await WaitForHumanAsync(gameId);
        }

        Assert.True(placements > 5);
        Assert.Equal(0, state.CurrentPlayer);
        Assert.True(state.Turn >= 1);
        // Die KI hat ihre Startkontingente vollständig gesetzt (in Zug 1 kann sie danach schon angegriffen haben)
        Assert.All(state.Players.Where(p => p.Kind == SeatKind.Ai), p => Assert.Equal(0, p.ArmiesToPlace));

        // Jede Version kam beim Client an, auch die der KI-Züge
        for (var i = 0; i < 100 && versions.Distinct().Count() < state.Version; i++)
        {
            await Task.Delay(50); // Zustellung an den Client ist asynchron
        }

        Assert.Equal(Enumerable.Range(1, (int)state.Version).Select(v => (long)v), versions.Distinct().Order());
    }

    [Fact]
    public async Task AiSeatsGetNoTokenSoNobodySeesTheirHandOrActsForThem()
    {
        await using var c = await _factory.ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = OneHumanTwoAi, seed = 12 });
        var gameId = created.GetProperty("gameId").GetGuid();
        var tokens = created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!).ToArray();

        // Nur der Mensch bekommt ein Token (Review #33)
        Assert.NotEmpty(tokens[0]);
        Assert.Equal(["", ""], tokens[1..]);
        var attach = await Hub.AttachAsync(c, gameId, tokens);
        Assert.Equal([0], attach.GetProperty("seats").EnumerateArray().Select(x => x.GetInt32()));
        var state = await WaitForHumanAsync(gameId);

        // Für einen KI-Sitz zu handeln scheitert schon an der fehlenden Berechtigung
        var result = await Hub.SubmitAsync(c, gameId, 1, state.Version, new { type = "endTurn" });
        Assert.False(result.GetProperty("accepted").GetBoolean());
        Assert.Equal(SessionErrors.NotAuthorized, result.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task RejectedAiActionFallsBackToASafeActionInsteadOfLooping()
    {
        // Eine KI, die nur ungültige Aktionen liefert: Der Treiber setzt die sichere Ersatzaktion, die Partie läuft weiter.
        var driver = _factory.Services.GetRequiredService<AiDriver>();
        driver.CreateAi = _ => new BrokenAi();
        await using var c = await _factory.ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = OneHumanTwoAi, seed = 14 });
        var gameId = created.GetProperty("gameId").GetGuid();
        var token = created.GetProperty("tokens")[0].GetString()!;
        await Hub.AttachAsync(c, gameId, token);

        var state = await WaitForHumanAsync(gameId);
        var own = state.Territories.First(t => t.Value.Owner == 0).Key;
        await Hub.SubmitAsync(c, gameId, 0, state.Version, new { type = "placeArmies", territoryId = own, count = state.PlacementQuota });
        var after = await WaitForHumanAsync(gameId);

        Assert.True(after.Version >= state.Version + 3, $"Version {after.Version}"); // Mensch + zwei KI-Ersatzaktionen
        Assert.Equal(0, after.CurrentPlayer);
    }

    private sealed class BrokenAi : Conquer.Application.Ai.IAiPlayer
    {
        public Conquer.Engine.Actions.GameAction NextAction(Conquer.Engine.Maps.MapDefinition map, Conquer.Application.Views.PlayerView view) =>
            new Conquer.Engine.Actions.PlaceArmies("nirgendwo", 1);
    }

    [Theory]
    [InlineData(GamePhase.Attack, typeof(Conquer.Engine.Actions.EndAttack))]
    [InlineData(GamePhase.Fortify, typeof(Conquer.Engine.Actions.EndTurn))]
    [InlineData(GamePhase.ForcedTrade, null)]
    public void FallbackActionEndsThePhase(GamePhase phase, Type? expected)
    {
        var map = Conquer.Engine.Maps.MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "classic", "map.json")));
        var state = Conquer.Engine.Setup.GameSetup.Create(map, [new(SeatKind.Human, 1), new(SeatKind.Ai, 2)], Conquer.Engine.Rules.RuleSet.Classic, 1).Value.State;

        Assert.Equal(expected, AiDriver.FallbackAction(state with { Phase = phase })?.GetType());
    }

    [Fact]
    public async Task GamesNeedAtLeastOneHuman()
    {
        await using var c = await _factory.ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame",
            new { seats = new[] { new { name = "KI 1", kind = "ai", colorId = 1 }, new { name = "KI 2", kind = "ai", colorId = 2 } } });

        Assert.False(created.GetProperty("ok").GetBoolean());
        Assert.Equal("game.noHuman", created.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task AiTurnsResumeAfterRestartWhenSomeoneAttaches()
    {
        // Erste Instanz mit langer KI-Pause: Nach der Setzaktion der Menschin ist eine KI am Zug, als der Server endet.
        var path = ConquerFactory.NewDatabasePath();
        Guid gameId;
        string token;
        long version;
        await using (var first = new ConquerFactory(path, settings: new Dictionary<string, string?> { ["Conquer:AiActionDelayMs"] = "5000" }))
        {
            await using var c = await first.ConnectAsync();
            // Seed, bei dem die Menschin die Setzrunde beginnt (sonst wartet schon die erste KI-Aktion 5 s)
            var map = Conquer.Engine.Maps.MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "classic", "map.json")));
            var seed = Enumerable.Range(1, 100).First(x => Conquer.Engine.Setup.GameSetup.Create(map,
                [new(SeatKind.Human, 1), new(SeatKind.Ai, 2), new(SeatKind.Ai, 3)], Conquer.Engine.Rules.RuleSet.Classic, (ulong)x).Value.State.CurrentPlayer == 0);
            var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = OneHumanTwoAi, seed });
            gameId = created.GetProperty("gameId").GetGuid();
            token = created.GetProperty("tokens")[0].GetString()!;
            var view = (await Hub.AttachAsync(c, gameId, token)).GetProperty("view");
            Assert.Equal(0, view.GetProperty("currentPlayer").GetInt32());
            var (seat, action) = Hub.PlaceFirst(view);
            await Hub.SubmitAsync(c, gameId, seat, view.GetProperty("version").GetInt64(), action);
            var games = first.Services.GetRequiredService<GameService>();
            var state = (await games.GetAsync(gameId))!.State;
            Assert.Equal(SeatKind.Ai, state.Players[state.CurrentPlayer].Kind);
            version = state.Version;
        }

        // Neustart ohne Pause: Attach stößt die KI an, bis die Menschin wieder dran ist
        await using var restarted = new ConquerFactory(path);
        await using var c2 = await restarted.ConnectAsync();
        Assert.True((await Hub.AttachAsync(c2, gameId, token)).GetProperty("ok").GetBoolean());
        var games2 = restarted.Services.GetRequiredService<GameService>();
        for (var i = 0; i < 200; i++)
        {
            var s = (await games2.GetAsync(gameId))!.State;
            if (s.Players[s.CurrentPlayer].Kind == SeatKind.Human)
            {
                Assert.True(s.Version > version);
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail("Die KI wurde nach dem Neustart nicht fortgesetzt.");
    }

    [Fact]
    public void SeedIsDeterministicPerGameSeatAndVersion()
    {
        var id = Guid.Parse("2a9f7526-9638-4b8f-89e9-09dad83ed99a");

        Assert.Equal(AiDriver.Seed(id, 1, 5), AiDriver.Seed(id, 1, 5));
        Assert.NotEqual(AiDriver.Seed(id, 1, 5), AiDriver.Seed(id, 2, 5));
        Assert.NotEqual(AiDriver.Seed(id, 1, 5), AiDriver.Seed(id, 1, 6));
    }

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();
}
