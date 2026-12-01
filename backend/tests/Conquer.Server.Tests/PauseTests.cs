using System.Collections.Concurrent;
using System.Text.Json;
using Conquer.Application.Games;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Conquer.Server.Tests;

/// <summary>GR-P-01 … GR-P-06 (E-32, ADR-0008): Pause in Online-Partien über den Hub.</summary>
public sealed class PauseTests : IAsyncDisposable
{
    private static readonly object[] TwoHumans =
    [
        new { name = "Anna", kind = "human", colorId = 1 },
        new { name = "Ben", kind = "human", colorId = 2 },
    ];

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 14, 0, 0, TimeSpan.Zero));
    private readonly ConquerFactory _base = new(ConquerFactory.NewDatabasePath());
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _factory;
    private readonly List<HubConnection> _open = [];

    public PauseTests() =>
        _factory = _base.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));

    public async ValueTask DisposeAsync()
    {
        foreach (var c in _open)
        {
            await c.DisposeAsync();
        }

        await _factory.DisposeAsync();
        await _base.DisposeAsync();
        GameHubTests.TryDelete(_base.DatabasePath);
    }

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
        _open.Add(connection);
        return connection;
    }

    private static Task Settle() => Task.Delay(300);

    /// <summary>Zwei Geräte mit je einem Sitz (wie online); liefert beide Verbindungen und die Partie.</summary>
    private async Task<(HubConnection Anna, HubConnection Ben, Guid GameId, ConcurrentQueue<JsonElement> Requests, ConcurrentQueue<JsonElement> Ended)> TwoDevicesAsync()
    {
        var anna = await ConnectAsync();
        var created = await anna.InvokeAsync<JsonElement>("CreateGame", new { seats = TwoHumans, seed = 11UL });
        var gameId = created.GetProperty("gameId").GetGuid();
        string[] tokens = [.. created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!)];
        await Hub.AttachAsync(anna, gameId, tokens[0]);
        var ben = await ConnectAsync();
        await Hub.AttachAsync(ben, gameId, tokens[1]);
        var requests = new ConcurrentQueue<JsonElement>();
        var ended = new ConcurrentQueue<JsonElement>();
        ben.On<JsonElement>(GameHub.PauseRequested, requests.Enqueue);
        ben.On<JsonElement>(GameHub.PauseRequestEnded, ended.Enqueue);
        return (anna, ben, gameId, requests, ended);
    }

    private static async Task<JsonElement> UntilAsync(ConcurrentQueue<JsonElement> queue)
    {
        for (var i = 0; i < 100 && queue.IsEmpty; i++)
        {
            await Task.Delay(30);
        }

        Assert.True(queue.TryDequeue(out var message), "Push nicht erhalten");
        return message;
    }

    private async Task<Conquer.Engine.State.GameState> State(Guid gameId) =>
        (await _factory.Services.GetRequiredService<GameService>().GetAsync(gameId))!.State;

    private static async Task<string?> Pause(HubConnection c, string method, params object[] args)
    {
        var response = await c.InvokeCoreAsync<JsonElement>(method, args);
        return response.GetProperty("ok").GetBoolean() ? null : response.GetProperty("errorCode").GetString();
    }

    [Fact]
    public async Task APauseNeedsEveryoneAndThenOnlyEndsEarlyWithEveryoneOrAnyoneAfterTheTime()
    {
        var (anna, ben, gameId, requests, ended) = await TwoDevicesAsync();
        Assert.Equal(PauseErrors.InvalidDuration, await Pause(anna, "RequestPause", gameId, 20));

        Assert.Null(await Pause(anna, "RequestPause", gameId, 30));
        var request = await UntilAsync(requests);
        Assert.Equal([1], request.GetProperty("pending").EnumerateArray().Select(x => x.GetInt32()));
        Assert.Null((await State(gameId)).Pause); // erst mit allen Zusagen

        Assert.Null(await Pause(ben, "AnswerPause", gameId, request.GetProperty("requestId").GetGuid(), true));
        Assert.Equal("started", (await UntilAsync(ended)).GetProperty("reason").GetString());
        var paused = await State(gameId);
        Assert.Equal(_clock.GetUtcNow().AddMinutes(30), paused.Pause!.Until);

        // GR-P-02: Spielaktionen gesperrt
        var place = await Hub.SubmitAsync(paused.CurrentPlayer == 0 ? anna : ben, gameId, paused.CurrentPlayer, paused.Version,
            new { type = "placeArmies", territoryId = paused.Territories.First(t => t.Value.Owner == paused.CurrentPlayer).Key, count = 1 });
        Assert.Equal("action.paused", place.GetProperty("errorCode").GetString());

        // GR-P-04: „Weiter“ erst nach Ablauf, dann von jedem
        Assert.Equal("action.pauseNotOver", await Pause(ben, "ResumeGame", gameId));
        _clock.Advance(TimeSpan.FromMinutes(30));
        Assert.NotNull((await State(gameId)).Pause); // kein automatisches Weiter
        Assert.Null(await Pause(ben, "ResumeGame", gameId));
        Assert.Null((await State(gameId)).Pause);
    }

    [Fact]
    public async Task EarlyResumeNeedsEveryActiveHuman()
    {
        var (anna, ben, gameId, requests, _) = await TwoDevicesAsync();
        await Pause(anna, "RequestPause", gameId, 5);
        await Pause(ben, "AnswerPause", gameId, (await UntilAsync(requests)).GetProperty("requestId").GetGuid(), true);
        Assert.NotNull((await State(gameId)).Pause);

        var v = (await State(gameId)).Version;
        var first = await Hub.SubmitAsync(anna, gameId, 0, v, new { type = "voteResume" });
        Assert.True(first.GetProperty("accepted").GetBoolean(), first.ToString());
        Assert.NotNull((await State(gameId)).Pause);

        await Hub.SubmitAsync(ben, gameId, 1, v + 1, new { type = "voteResume" });
        Assert.Null((await State(gameId)).Pause);
    }

    [Fact]
    public async Task ARejectionBlocksTheRequesterAndAnUnansweredRequestExpires()
    {
        var (anna, ben, gameId, requests, ended) = await TwoDevicesAsync();
        await Pause(anna, "RequestPause", gameId, 15);
        await Pause(ben, "AnswerPause", gameId, (await UntilAsync(requests)).GetProperty("requestId").GetGuid(), false);
        Assert.Equal("rejected", (await UntilAsync(ended)).GetProperty("reason").GetString());
        Assert.Equal(PauseErrors.Cooldown, await Pause(anna, "RequestPause", gameId, 15));

        // Ben darf sofort; ohne Antwort verfällt die Anfrage nach 30 s
        Assert.Null(await Pause(ben, "RequestPause", gameId, 5));
        Assert.Equal(PauseErrors.RequestPending, await Pause(anna, "RequestPause", gameId, 5));
        await Task.Delay(100); // Task.Delay des Verfalls ist registriert, sobald die Anfrage im Speicher steht
        _clock.Advance(PauseCoordinator.RequestLifetime);
        Assert.Equal("expired", (await UntilAsync(ended)).GetProperty("reason").GetString());
        Assert.Null((await State(gameId)).Pause);
        Assert.Equal(0, _factory.Services.GetRequiredService<PauseCoordinator>().OpenRequests);
        Assert.Equal(PauseErrors.NoRequest, await Pause(anna, "AnswerPause", gameId, Guid.NewGuid(), true)); // Antwort nach Verfall

        _clock.Advance(PauseCoordinator.Cooldown);
        Assert.Null(await Pause(anna, "RequestPause", gameId, 5)); // Sperre vorbei
    }

    [Fact]
    public async Task NoAiMoveDuringThePauseAndNoStallAfterwards()
    {
        // KI mit Pause vor jeder Aktion (Uhr steht): Die KI wartet; währenddessen wird pausiert (Review/Architektur #3)
        await using var slowBase = new ConquerFactory(ConquerFactory.NewDatabasePath(),
            settings: new Dictionary<string, string?> { ["Conquer:AiActionDelayMs"] = "1000" });
        await using var slow = slowBase.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(slow.Server.BaseAddress, "hubs/game"), o =>
            {
                o.HttpMessageHandlerFactory = _ => slow.Server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
            })
            .Build();
        await connection.StartAsync();
        _open.Add(connection);
        var stalled = 0;
        connection.On<JsonElement>(GameHub.AiStalled, _ => Interlocked.Increment(ref stalled));
        var created = await connection.InvokeAsync<JsonElement>("CreateGame", new
        {
            seats = new object[] { new { name = "Anna", kind = "human", colorId = 1 }, new { name = "KI", kind = "ai", colorId = 2 } },
            seed = 11UL,
        });
        var gameId = created.GetProperty("gameId").GetGuid();
        await Hub.AttachAsync(connection, gameId, created.GetProperty("tokens")[0].GetString()!);
        var games = slow.Services.GetRequiredService<GameService>();
        var state = (await games.GetAsync(gameId))!.State;
        if (state.CurrentPlayer == 0)
        {
            await Hub.SubmitAsync(connection, gameId, 0, state.Version,
                new { type = "placeArmies", territoryId = state.Territories.First(t => t.Value.Owner == 0).Key, count = state.PlacementQuota });
        }

        await Settle();
        state = (await games.GetAsync(gameId))!.State;
        Assert.Equal(1, state.CurrentPlayer); // die KI wartet auf ihre Pause

        var response = await connection.InvokeAsync<JsonElement>("RequestPause", gameId, 5);
        Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        var pausedAt = (await games.GetAsync(gameId))!.State.Version;

        _clock.Advance(TimeSpan.FromSeconds(2)); // KI-Pause vorbei: sie darf jetzt nicht ziehen
        await Settle();
        Assert.Equal(pausedAt, (await games.GetAsync(gameId))!.State.Version);
        Assert.Equal(0, stalled);

        _clock.Advance(TimeSpan.FromMinutes(5));
        var resumed = await connection.InvokeAsync<JsonElement>("ResumeGame", gameId);
        Assert.True(resumed.GetProperty("ok").GetBoolean(), resumed.ToString());
        for (var i = 0; i < 20 && (await games.GetAsync(gameId))!.State.Version <= pausedAt + 1; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(2));
            await Task.Delay(100);
        }

        Assert.True((await games.GetAsync(gameId))!.State.Version > pausedAt + 1, "KI zieht nach dem Weiter wieder");
        Assert.Equal(0, stalled);
        await connection.StopAsync();
        await slow.DisposeAsync();
        await slowBase.DisposeAsync();
        GameHubTests.TryDelete(slowBase.DatabasePath);
    }

    [Fact]
    public async Task AHotseatDeviceNextToAnOnlineDeviceIsNotAskedToAgree()
    {
        // Gerät 1 hält Anna, Gerät 2 hält Ben und Clara (Hotseat): Ben/Clara können nicht abstimmen und zählen nicht mit
        var anna = await ConnectAsync();
        var created = await anna.InvokeAsync<JsonElement>("CreateGame", new
        {
            seats = new object[] { new { name = "Anna", kind = "human", colorId = 1 }, new { name = "Ben", kind = "human", colorId = 2 }, new { name = "Clara", kind = "human", colorId = 3 } },
            seed = 11UL,
        });
        var gameId = created.GetProperty("gameId").GetGuid();
        string[] tokens = [.. created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!)];
        await Hub.AttachAsync(anna, gameId, tokens[0]);
        var shared = await ConnectAsync();
        await Hub.AttachAsync(shared, gameId, tokens[1], tokens[2]);

        Assert.Null(await Pause(anna, "RequestPause", gameId, 5));

        Assert.NotNull((await State(gameId)).Pause);
    }

    [Fact]
    public async Task AHotseatDeviceCannotPause()
    {
        var c = await ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = TwoHumans, seed = 11UL });
        var gameId = created.GetProperty("gameId").GetGuid();
        await Hub.AttachAsync(c, gameId, [.. created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!)]);

        Assert.Equal(PauseErrors.Hotseat, await Pause(c, "RequestPause", gameId, 5));
    }

    [Fact]
    public async Task AlonePausesStartAtOnce()
    {
        var (anna, ben, gameId, _, _) = await TwoDevicesAsync();
        await ben.StopAsync(); // nur Anna verbunden: niemand sonst muss zustimmen
        await Settle();

        Assert.Null(await Pause(anna, "RequestPause", gameId, 5));

        Assert.NotNull((await State(gameId)).Pause);
    }
}
