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
        // Beginnt eine KI die Setzrunde, zieht sie schon vor dem Attach; verteilt wird erst ab der Attach-Version (Review #37)
        var attachedAt = (await Hub.AttachAsync(c, gameId, token)).GetProperty("view").GetProperty("version").GetInt64();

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
        var expected = Enumerable.Range((int)attachedAt + 1, (int)(state.Version - attachedAt)).Select(v => (long)v).ToList();
        for (var i = 0; i < 100 && versions.Distinct().Count(v => v > attachedAt) < expected.Count; i++)
        {
            await Task.Delay(50); // Zustellung an den Client ist asynchron
        }

        Assert.Equal(expected, versions.Distinct().Where(v => v > attachedAt).Order());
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

    [Fact]
    public async Task AStalledAiTurnIsForceEndedAndTheSeatResignsAfterTheFourthTime()
    {
        // E-25, GR-S-11 … GR-S-13: Wirft die KI, beendet der Server ihren Zug (statt die Partie anzuhalten, Issue #34).
        // Beide KI-Sitze hängen in jedem Setzschritt, geben beim 4. Mal auf, und die Menschin gewinnt.
        var driver = _factory.Services.GetRequiredService<AiDriver>();
        driver.CreateAi = _ => new ThrowingAi();
        var (state, events, stalled) = await PlayUntilOverAsync(_factory, seed: 15);

        Assert.Equal((GamePhase.GameOver, 0), (state.Phase, state.Winner));
        Assert.All(state.Players.Where(p => p.Kind == SeatKind.Ai), p => Assert.True(p.Resigned));
        // Mindestens die Züge nach dem Anbinden (eine KI kann vor dem Attach schon zwangsbeendet worden sein)
        Assert.InRange(events.Count(e => e == "turnForceEnded"), 6, 8);
        Assert.Equal(2, events.Count(e => e == "playerResigned"));
        Assert.Equal(0, stalled);
    }

    [Fact]
    public async Task TheActionLimitAlsoEndsTheTurnInsteadOfStoppingTheGame()
    {
        // Schutzgrenze 1: Nach einer KI-Aktion endet der Durchlauf; der Server beendet den Zug, die Partie läuft weiter.
        await using var factory = new ConquerFactory(ConquerFactory.NewDatabasePath(),
            settings: new Dictionary<string, string?> { ["Conquer:AiMaxActionsPerRun"] = "1" });
        var (state, events, stalled) = await PlayUntilOverAsync(factory, seed: 15);

        Assert.Contains("turnForceEnded", events);
        Assert.Equal(GamePhase.GameOver, state.Phase);
        Assert.Equal(0, stalled);
    }

    [Fact]
    public async Task ASystemActionForAnOutdatedVersionHasNoEffect()
    {
        await using var c = await _factory.ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = OneHumanTwoAi, seed = 16 });
        var gameId = created.GetProperty("gameId").GetGuid();
        await _factory.Services.GetRequiredService<AiDriver>().WhenIdleAsync(gameId);
        var session = (await _factory.Services.GetRequiredService<GameService>().GetAsync(gameId))!;
        var version = session.State.Version;

        var result = await session.SubmitSystemAsync(version - 1, new Conquer.Engine.Actions.ForceEndTurn());

        Assert.False(result.Accepted);
        Assert.Equal(SessionErrors.StaleVersion, result.ErrorCode);
        Assert.Equal(version, session.State.Version);
    }

    /// <summary>Ein Mensch, zwei KI: Der Mensch setzt (bzw. verzichtet), wann immer er dran ist, bis die Partie endet.</summary>
    private static async Task<(GameState State, List<string> Events, int Stalled)> PlayUntilOverAsync(ConquerFactory factory, int seed)
    {
        var games = factory.Services.GetRequiredService<GameService>();
        var driver = factory.Services.GetRequiredService<AiDriver>();
        await using var c = await factory.ConnectAsync();
        var events = new ConcurrentQueue<string>();
        var stalled = 0;
        c.On<JsonElement>("StateChanged", m =>
        {
            foreach (var e in m.GetProperty("events").EnumerateArray())
            {
                events.Enqueue(e.GetProperty("type").GetString()!);
            }
        });
        c.On<JsonElement>("AiStalled", _ => Interlocked.Increment(ref stalled));
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = OneHumanTwoAi, seed });
        var gameId = created.GetProperty("gameId").GetGuid();
        await Hub.AttachAsync(c, gameId, created.GetProperty("tokens")[0].GetString()!);

        GameState state;
        var deadline = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            Assert.True(deadline.Elapsed < TimeSpan.FromSeconds(60), "Partie endet nicht binnen 60 s");
            await driver.WhenIdleAsync(gameId);
            state = (await games.GetAsync(gameId))!.State;
            if (state.Phase == GamePhase.GameOver)
            {
                break;
            }

            if (state.Players[state.CurrentPlayer].Kind != SeatKind.Human)
            {
                await Task.Delay(20);
                continue;
            }

            object action = state.Phase switch
            {
                GamePhase.Attack => new { type = "endAttack" },
                GamePhase.Fortify => new { type = "endTurn" },
                _ => new { type = "placeArmies", territoryId = state.Territories.First(t => t.Value.Owner == state.CurrentPlayer).Key, count = state.PlacementQuota },
            };
            await Hub.SubmitAsync(c, gameId, state.CurrentPlayer, state.Version, action);
        }

        for (var i = 0; i < 100 && !events.Contains("gameWon"); i++)
        {
            await Task.Delay(50); // Zustellung ist asynchron
        }

        Assert.Contains("gameWon", events);

        return (state, [.. events], stalled);
    }

    private sealed class ThrowingAi : Conquer.Application.Ai.IAiPlayer
    {
        public Conquer.Engine.Actions.GameAction NextAction(Conquer.Engine.Maps.MapDefinition map, Conquer.Application.Views.PlayerView view) =>
            throw new InvalidOperationException("KI defekt (Test)");
    }

    private sealed class BrokenAi : Conquer.Application.Ai.IAiPlayer
    {
        public Conquer.Engine.Actions.GameAction NextAction(Conquer.Engine.Maps.MapDefinition map, Conquer.Application.Views.PlayerView view) =>
            new Conquer.Engine.Actions.PlaceArmies("nirgendwo", 1);
    }

    private static readonly Conquer.Engine.Maps.MapDefinition Map =
        Conquer.Engine.Maps.MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "classic", "map.json")));

    private static GameState NewState() =>
        Conquer.Engine.Setup.GameSetup.Create(Map, [new(SeatKind.Human, 1), new(SeatKind.Ai, 2)], Conquer.Engine.Rules.RuleSet.Classic, 1).Value.State;

    [Theory]
    [InlineData(GamePhase.Attack, typeof(Conquer.Engine.Actions.EndAttack))]
    [InlineData(GamePhase.Fortify, typeof(Conquer.Engine.Actions.EndTurn))]
    public void FallbackActionEndsThePhase(GamePhase phase, Type expected)
    {
        Assert.IsType(expected, AiDriver.FallbackAction(Map, NewState() with { Phase = phase }));
    }

    [Fact]
    public void FallbackActionIsLegalForPlacementAndTrades()
    {
        // Jede Ersatzaktion muss die Engine annehmen (Review #33)
        static void Legal(GameState state)
        {
            var action = AiDriver.FallbackAction(Map, state);
            Assert.NotNull(action);
            var result = Conquer.Engine.GameRules.Apply(Map, state, state.CurrentPlayer, action);
            Assert.True(result.IsSuccess, $"{action} -> {result.Error?.Code}");
        }

        var setup = NewState();
        Legal(setup); // Setzrunde

        var reinforce = setup;
        while (reinforce.Phase != GamePhase.Reinforce)
        {
            reinforce = Conquer.Engine.GameRules.Apply(Map, reinforce, reinforce.CurrentPlayer, AiDriver.FallbackAction(Map, reinforce)!).Value.State;
        }

        var me = reinforce.CurrentPlayer;
        Legal(reinforce); // Verstärken ohne Karten

        // Verstärken mit 5 Karten: zuerst Tausch
        var cards = Map.Territories.Select(t => t.Id).Take(5).ToArray();
        var withCards = reinforce with
        {
            Hands = reinforce.Hands.SetItem(me, [.. cards]),
            DrawPile = [.. reinforce.DrawPile.Where(c => !cards.Contains(c))],
        };
        Assert.IsType<Conquer.Engine.Actions.TradeCards>(AiDriver.FallbackAction(Map, withCards));
        Legal(withCards);

        // Pflichttausch mit Quote 0: Tausch; danach mit Restkontingent: Setzen
        var forced = withCards with
        {
            Phase = GamePhase.ForcedTrade,
            PlacementQuota = 0,
            Players = withCards.Players.SetItem(me, withCards.Players[me] with { ArmiesToPlace = 0 }),
        };
        Assert.IsType<Conquer.Engine.Actions.TradeCards>(AiDriver.FallbackAction(Map, forced));
        Legal(forced);
        var traded = Conquer.Engine.GameRules.Apply(Map, forced, me, AiDriver.FallbackAction(Map, forced)!).Value.State;
        Assert.IsType<Conquer.Engine.Actions.PlaceArmies>(AiDriver.FallbackAction(Map, traded));
        Legal(traded);
    }

    [Fact]
    public async Task WithTwoHumansAndAnAiNoHumanHandOrMissionIsShownWhileTheAiMoves()
    {
        // Review #35: Das Gerät hält zwei menschliche Sitze; während die KI zieht, darf es keine der beiden Hände oder
        // Missionen sehen (Zuschauersicht), danach wieder die des Menschen am Zug.
        await using var c = await _factory.ConnectAsync();
        var views = new ConcurrentQueue<JsonElement>();
        c.On<JsonElement>("StateChanged", m => views.Enqueue(m.GetProperty("view").Clone()));
        var seats = new object[]
        {
            new { name = "Anna", kind = "human", colorId = 1 },
            new { name = "Ben", kind = "human", colorId = 2 },
            new { name = "KI", kind = "ai", colorId = 3 },
        };
        var created = await c.InvokeAsync<JsonElement>("CreateGame",
            new { seats, seed = 21, options = new { victory = "missions" } });
        var gameId = created.GetProperty("gameId").GetGuid();
        var tokens = created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!).ToArray();
        await Hub.AttachAsync(c, gameId, tokens);

        // Zwei Menschen setzen über den Hub, bis Zug 1 begonnen hat und die KI mindestens einmal gezogen hat
        var state = await WaitForHumanAsync(gameId);
        for (var guard = 0; guard < 200 && (state.Turn < 2 || state.Phase == GamePhase.InitialPlacement); guard++)
        {
            var me = state.CurrentPlayer;
            object action = state.Phase switch
            {
                GamePhase.InitialPlacement or GamePhase.Reinforce => new { type = "placeArmies", territoryId = state.Territories.First(t => t.Value.Owner == me).Key, count = state.PlacementQuota },
                GamePhase.Attack => new { type = "endAttack" },
                _ => new { type = "endTurn" },
            };
            await Hub.SubmitAsync(c, gameId, me, state.Version, action);
            state = await WaitForHumanAsync(gameId);
        }

        for (var i = 0; i < 100 && views.Count < state.Version; i++)
        {
            await Task.Delay(25);
        }

        var aiViews = views.Where(v => v.GetProperty("currentPlayer").GetInt32() == 2).ToList();
        Assert.NotEmpty(aiViews);
        Assert.All(aiViews, v =>
        {
            Assert.Equal(JsonValueKind.Null, v.GetProperty("viewer").ValueKind);
            Assert.Empty(v.GetProperty("hand").EnumerateArray());
            Assert.Equal(JsonValueKind.Null, v.GetProperty("mission").ValueKind);
        });
        var humanViews = views.Where(v => v.GetProperty("currentPlayer").GetInt32() != 2).ToList();
        Assert.All(humanViews, v => Assert.Equal(v.GetProperty("currentPlayer").GetInt32(), v.GetProperty("viewer").GetInt32()));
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
