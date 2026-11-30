using System.Text.Json;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conquer.Server.Tests;

/// <summary>Lobby über den Hub bis in die gestartete Partie (MULTIPLAYER §2, ADR-0006).</summary>
public sealed class LobbyHubTests : IAsyncDisposable
{
    private readonly ConquerFactory _factory = new(ConquerFactory.NewDatabasePath());

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        GameHubTests.TryDelete(_factory.DatabasePath);
    }

    private static async Task<(JsonElement Lobby, string Token, int Seat)> OkAsync(Task<JsonElement> call)
    {
        var r = await call;
        Assert.True(r.GetProperty("ok").GetBoolean(), r.ToString());
        return (r.GetProperty("lobby"), r.GetProperty("token").GetString()!, r.GetProperty("seat").GetInt32());
    }

    private static Task<JsonElement> Create(HubConnection c, string name = "Anna") =>
        c.InvokeAsync<JsonElement>("CreateLobby", new { name, colorId = 1, @public = true });

    [Fact]
    public async Task TwoDevicesMeetInALobbyAndPlayTheSameGame()
    {
        await using var anna = await _factory.ConnectAsync("hubs/lobby");
        await using var ben = await _factory.ConnectAsync("hubs/lobby");
        var annaSaw = new List<JsonElement>();
        anna.On<JsonElement>(LobbyHub.LobbyChanged, annaSaw.Add);
        var started = new TaskCompletionSource<JsonElement>();
        ben.On<JsonElement>(LobbyHub.LobbyChanged, l =>
        {
            if (l.GetProperty("gameId").ValueKind == JsonValueKind.String)
            {
                started.TrySetResult(l);
            }
        });

        var (lobby, annaToken, _) = await OkAsync(Create(anna));
        var id = lobby.GetProperty("id").GetGuid();
        var code = lobby.GetProperty("code").GetString()!;
        var listed = await ben.InvokeAsync<JsonElement>("ListLobbies");
        Assert.Contains(listed.EnumerateArray(), l => l.GetProperty("code").GetString() == code);

        var (joined, benToken, benSeat) = await OkAsync(ben.InvokeAsync<JsonElement>("JoinLobby", code.ToLowerInvariant(), "Ben"));
        Assert.Equal(1, benSeat);
        Assert.Equal(2, joined.GetProperty("seats").GetArrayLength());

        var notReady = await anna.InvokeAsync<JsonElement>("StartLobby", id, annaToken, (ulong?)5);
        Assert.Equal("lobby.notReady", notReady.GetProperty("errorCode").GetString());
        Assert.True((await ben.InvokeAsync<JsonElement>("SetReady", id, benToken, true)).GetProperty("ok").GetBoolean());
        Assert.True((await anna.InvokeAsync<JsonElement>("StartLobby", id, annaToken, (ulong?)5)).GetProperty("ok").GetBoolean());

        var final = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var gameId = final.GetProperty("gameId").GetGuid();
        Assert.NotEmpty(annaSaw); // Beitritt und Bereitschaft kamen als LobbyChanged an

        // Jedes Gerät bindet sich mit seinem Lobby-Token an genau seinen Sitz
        await using var annaGame = await _factory.ConnectAsync();
        await using var benGame = await _factory.ConnectAsync();
        var a = await Hub.AttachAsync(annaGame, gameId, annaToken);
        var b = await Hub.AttachAsync(benGame, gameId, benToken);
        Assert.Equal([0], a.GetProperty("seats").EnumerateArray().Select(s => s.GetInt32()));
        Assert.Equal([1], b.GetProperty("seats").EnumerateArray().Select(s => s.GetInt32()));
        Assert.Equal(1, b.GetProperty("view").GetProperty("viewer").GetInt32());
        Assert.Equal("lobby.started", (await ben.InvokeAsync<JsonElement>("SetReady", id, benToken, false)).GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task AttachAfterReloadAndLeaveClosesAnEmptyLobby()
    {
        await using var anna = await _factory.ConnectAsync("hubs/lobby");
        var (lobby, token, _) = await OkAsync(Create(anna));
        var id = lobby.GetProperty("id").GetGuid();

        await using var reloaded = await _factory.ConnectAsync("hubs/lobby");
        var removed = new TaskCompletionSource<Guid>();
        reloaded.On<Guid>(LobbyHub.LobbyRemoved, x => removed.TrySetResult(x));
        var (again, noToken, seat) = await OkAsync(reloaded.InvokeAsync<JsonElement>("AttachLobby", id, token));
        Assert.Equal(lobby.GetProperty("code").GetString(), again.GetProperty("code").GetString());
        Assert.Equal(0, seat);
        Assert.Null(noToken); // das Token gibt es nur beim Anlegen/Beitreten

        var stranger = await reloaded.InvokeAsync<JsonElement>("AttachLobby", id, "falsch");
        Assert.Equal("lobby.notMember", stranger.GetProperty("errorCode").GetString());

        Assert.True((await anna.InvokeAsync<JsonElement>("LeaveLobby", id, token)).GetProperty("ok").GetBoolean());
        // Auch die zweite Verbindung desselben Sitzes (Neuladen) erfährt es und verlässt die Gruppe (Review #47)
        Assert.Equal(id, await removed.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Empty((await anna.InvokeAsync<JsonElement>("ListLobbies")).EnumerateArray());
    }

    [Fact]
    public async Task ARemovedSeatLeavesTheGroupAndSeesNoFurtherChanges()
    {
        await using var anna = await _factory.ConnectAsync("hubs/lobby");
        await using var ben = await _factory.ConnectAsync("hubs/lobby");
        var (lobby, annaToken, _) = await OkAsync(Create(anna));
        var id = lobby.GetProperty("id").GetGuid();
        var (joined, _, seat) = await OkAsync(ben.InvokeAsync<JsonElement>("JoinLobby", lobby.GetProperty("code").GetString(), "Ben"));
        var benSeatId = joined.GetProperty("seats")[seat].GetProperty("id").GetString();
        var removed = new TaskCompletionSource<Guid>();
        var benSaw = 0;
        ben.On<Guid>(LobbyHub.LobbyRemoved, x => removed.TrySetResult(x));
        ben.On<JsonElement>(LobbyHub.LobbyChanged, _ => Interlocked.Increment(ref benSaw));
        var annaSaw = new TaskCompletionSource<JsonElement>();
        anna.On<JsonElement>(LobbyHub.LobbyChanged, l =>
        {
            if (l.GetProperty("seats").GetArrayLength() == 2 && l.GetProperty("seats")[1].GetProperty("kind").GetString() == "ai")
            {
                annaSaw.TrySetResult(l);
            }
        });

        Assert.True((await anna.InvokeAsync<JsonElement>("RemoveSeat", id, annaToken, benSeatId)).GetProperty("ok").GetBoolean());
        Assert.Equal(id, await removed.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        var before = Volatile.Read(ref benSaw);
        Assert.True((await anna.InvokeAsync<JsonElement>("AddAi", id, annaToken)).GetProperty("ok").GetBoolean());
        var after = await annaSaw.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.True(after.GetProperty("version").GetInt64() > lobby.GetProperty("version").GetInt64());
        Assert.Equal(before, Volatile.Read(ref benSaw)); // Ben bekommt keine Lobbydaten mehr
    }

    [Fact]
    public async Task AFixedSeedNeedsTheDevelopmentSwitch()
    {
        await using var production = new ConquerFactory(ConquerFactory.NewDatabasePath(), allowFixedSeed: false);
        await using var c = await production.ConnectAsync("hubs/lobby");
        var (lobby, token, _) = await OkAsync(Create(c));

        var r = await c.InvokeAsync<JsonElement>("StartLobby", lobby.GetProperty("id").GetGuid(), token, (ulong?)1);

        Assert.Equal("game.fixedSeedNotAllowed", r.GetProperty("errorCode").GetString());
        await production.DisposeAsync();
        GameHubTests.TryDelete(production.DatabasePath);
    }
}
