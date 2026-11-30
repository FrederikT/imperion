using System.Text.Json;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conquer.Server.Tests;

/// <summary>Chat in Lobby und Partie (F-10).</summary>
public sealed class ChatTests : IAsyncDisposable
{
    private readonly ConquerFactory _factory = new(ConquerFactory.NewDatabasePath(),
        settings: new Dictionary<string, string?> { ["Conquer:ChatMessagesPer10Seconds"] = "3" });

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        GameHubTests.TryDelete(_factory.DatabasePath);
    }

    private static TaskCompletionSource<JsonElement> Expect(HubConnection c)
    {
        var tcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        c.On<JsonElement>("ChatMessage", m => tcs.TrySetResult(m));
        return tcs;
    }

    [Fact]
    public async Task LobbyMembersChatWithNameAndLimits()
    {
        await using var anna = await _factory.ConnectAsync("hubs/lobby");
        await using var ben = await _factory.ConnectAsync("hubs/lobby");
        var created = await anna.InvokeAsync<JsonElement>("CreateLobby", new { name = "Anna", colorId = 1, @public = false });
        var id = created.GetProperty("lobby").GetProperty("id").GetGuid();
        var annaToken = created.GetProperty("token").GetString();
        await ben.InvokeAsync<JsonElement>("JoinLobby", created.GetProperty("lobby").GetProperty("code").GetString(), "Ben");
        var received = Expect(ben);

        var ok = await anna.InvokeAsync<JsonElement>("SendChat", id, annaToken, "  Hallo\nBen  ");

        Assert.True(ok.GetProperty("ok").GetBoolean());
        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("Anna", message.GetProperty("name").GetString());
        Assert.Equal("Hallo Ben", message.GetProperty("text").GetString());
        Assert.Equal("lobby", message.GetProperty("scope").GetString());

        var stranger = await ben.InvokeAsync<JsonElement>("SendChat", id, "falsch", "Hallo");
        Assert.Equal("lobby.notMember", stranger.GetProperty("errorCode").GetString());
        var tooLong = await anna.InvokeAsync<JsonElement>("SendChat", id, annaToken, new string('x', 201));
        Assert.Equal("chat.tooLong", tooLong.GetProperty("errorCode").GetString());

        // Kontingent 3 je 10 s (Testeinstellung): eine schon gesendet, zwei weitere gehen, dann ist Schluss
        for (var i = 0; i < 2; i++)
        {
            Assert.True((await anna.InvokeAsync<JsonElement>("SendChat", id, annaToken, $"n{i}")).GetProperty("ok").GetBoolean());
        }

        var limited = await anna.InvokeAsync<JsonElement>("SendChat", id, annaToken, "zu viel");
        Assert.Equal(ChatLimiter.Limited, limited.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task ARemovedSeatAndOtherLobbiesReceiveNothing()
    {
        await using var anna = await _factory.ConnectAsync("hubs/lobby");
        await using var ben = await _factory.ConnectAsync("hubs/lobby");
        await using var other = await _factory.ConnectAsync("hubs/lobby");
        var created = await anna.InvokeAsync<JsonElement>("CreateLobby", new { name = "Anna", colorId = 1, @public = false });
        var id = created.GetProperty("lobby").GetProperty("id").GetGuid();
        var annaToken = created.GetProperty("token").GetString();
        var joined = await ben.InvokeAsync<JsonElement>("JoinLobby", created.GetProperty("lobby").GetProperty("code").GetString(), "Ben");
        var benSeat = joined.GetProperty("lobby").GetProperty("seats")[1].GetProperty("id").GetString();
        await other.InvokeAsync<JsonElement>("CreateLobby", new { name = "Cem", colorId = 1, @public = false });
        var removed = new TaskCompletionSource();
        ben.On<Guid>(LobbyHub.LobbyRemoved, _ => removed.TrySetResult());
        await anna.InvokeAsync<JsonElement>("RemoveSeat", id, annaToken, benSeat);
        await removed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var benGot = 0;
        var otherGot = 0;
        ben.On<JsonElement>("ChatMessage", _ => Interlocked.Increment(ref benGot));
        other.On<JsonElement>("ChatMessage", _ => Interlocked.Increment(ref otherGot));
        var annaGets = Expect(anna);

        await anna.InvokeAsync<JsonElement>("SendChat", id, annaToken, "nur für mich");

        await annaGets.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Task.Delay(200); // anderen Verbindungen Zeit geben, eine (falsche) Zustellung zu empfangen
        Assert.Equal(0, Volatile.Read(ref benGot));
        Assert.Equal(0, Volatile.Read(ref otherGot));
    }

    [Fact]
    public async Task GameChatReachesEveryAttachedDeviceWithTheSendersSeatName()
    {
        await using var lobbyAnna = await _factory.ConnectAsync("hubs/lobby");
        await using var lobbyBen = await _factory.ConnectAsync("hubs/lobby");
        var created = await lobbyAnna.InvokeAsync<JsonElement>("CreateLobby", new { name = "Anna", colorId = 1, @public = false });
        var id = created.GetProperty("lobby").GetProperty("id").GetGuid();
        var annaToken = created.GetProperty("token").GetString()!;
        var joined = await lobbyBen.InvokeAsync<JsonElement>("JoinLobby", created.GetProperty("lobby").GetProperty("code").GetString(), "Ben");
        var benToken = joined.GetProperty("token").GetString()!;
        var started = new TaskCompletionSource<Guid>();
        lobbyBen.On<JsonElement>(LobbyHub.LobbyChanged, l =>
        {
            if (l.GetProperty("gameId").ValueKind == JsonValueKind.String)
            {
                started.TrySetResult(l.GetProperty("gameId").GetGuid());
            }
        });
        await lobbyBen.InvokeAsync<JsonElement>("SetReady", id, benToken, true);
        await lobbyAnna.InvokeAsync<JsonElement>("StartLobby", id, annaToken, (ulong?)4);
        var gameId = await started.Task.WaitAsync(TimeSpan.FromSeconds(10));

        await using var anna = await _factory.ConnectAsync();
        await using var ben = await _factory.ConnectAsync();
        await Hub.AttachAsync(anna, gameId, annaToken);
        await Hub.AttachAsync(ben, gameId, benToken);
        var annaGets = Expect(anna);
        var benGets = Expect(ben);

        Assert.True((await ben.InvokeAsync<JsonElement>("SendChat", gameId, "Viel Glück")).GetProperty("ok").GetBoolean());

        foreach (var got in new[] { annaGets, benGets })
        {
            var m = await got.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal("Ben", m.GetProperty("name").GetString());
            Assert.Equal("1", m.GetProperty("sender").GetString());
        }

        await using var outsider = await _factory.ConnectAsync();
        var rejected = await outsider.InvokeAsync<JsonElement>("SendChat", gameId, "Hallo");
        Assert.False(rejected.GetProperty("ok").GetBoolean());
    }
}
