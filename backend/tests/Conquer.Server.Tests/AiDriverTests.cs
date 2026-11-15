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
    public async Task ClientsCannotActForAiSeats()
    {
        await using var c = await _factory.ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = OneHumanTwoAi, seed = 12 });
        var gameId = created.GetProperty("gameId").GetGuid();
        var tokens = created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!).ToArray();
        await Hub.AttachAsync(c, gameId, tokens);
        var state = await WaitForHumanAsync(gameId);

        // Auch mit dem Token des KI-Sitzes darf ein Client nicht für ihn handeln
        var result = await Hub.SubmitAsync(c, gameId, 1, state.Version, new { type = "endTurn" });

        Assert.False(result.GetProperty("accepted").GetBoolean());
        Assert.Equal(SessionErrors.AiSeat, result.GetProperty("errorCode").GetString());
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
        Guid gameId;
        string token;
        {
            // Erste Instanz: Partie anlegen, die KI-Durchläufe abwarten, dann „Neustart“ (neue Instanz, gleiche Datei)
            await using var c = await _factory.ConnectAsync();
            var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = OneHumanTwoAi, seed = 13 });
            gameId = created.GetProperty("gameId").GetGuid();
            token = created.GetProperty("tokens")[0].GetString()!;
            await WaitForHumanAsync(gameId);
        }

        await using var restarted = new ConquerFactory(_factory.DatabasePath);
        await using var c2 = await restarted.ConnectAsync();
        var attach = await Hub.AttachAsync(c2, gameId, token);
        Assert.True(attach.GetProperty("ok").GetBoolean());
        Assert.Equal(0, attach.GetProperty("view").GetProperty("currentPlayer").GetInt32());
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
