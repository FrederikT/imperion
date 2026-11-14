using System.Collections.Concurrent;
using System.Text.Json;
using Conquer.Engine.Maps;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conquer.Server.Tests;

/// <summary>Verteilung je Verbindung (ADR-0002 Nachtrag): Reihenfolge, Konsistenz, eigene Sicht, Schwärzung.</summary>
public sealed class BroadcastTests : IAsyncDisposable
{
    private static readonly MapDefinition Map =
        MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "classic", "map.json")));

    private readonly ConquerFactory _factory = new(ConquerFactory.NewDatabasePath());

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    private static ConcurrentQueue<JsonElement> Record(HubConnection c)
    {
        var queue = new ConcurrentQueue<JsonElement>();
        c.On<JsonElement>(GameHub.StateChanged, m => queue.Enqueue(m));
        return queue;
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "Nachricht kam nicht an");
            await Task.Delay(20);
        }
    }

    [Fact]
    public async Task EveryConnectionGetsEachVersionOnceInOrderWithOwnViewer()
    {
        await using var hotseat = await _factory.ConnectAsync();
        await using var observer = await _factory.ConnectAsync();
        var hot = Record(hotseat);
        var obs = Record(observer);
        var (gameId, tokens) = await Hub.CreateAsync(hotseat);
        var view = (await Hub.AttachAsync(hotseat, gameId, tokens)).GetProperty("view");
        var observerSeat = view.GetProperty("turnOrder")[1].GetInt32();
        Assert.True((await Hub.AttachAsync(observer, gameId, tokens[observerSeat])).GetProperty("ok").GetBoolean());

        const int actions = 15;
        for (var i = 0; i < actions; i++)
        {
            var (seat, action) = Hub.PlaceFirst(view);
            Assert.True((await Hub.SubmitAsync(hotseat, gameId, seat, view.GetProperty("version").GetInt64(), action)).GetProperty("accepted").GetBoolean());
            view = await hotseat.InvokeAsync<JsonElement>("GetSnapshot", gameId);
        }

        await WaitForAsync(() => hot.Count >= actions && obs.Count >= actions);
        foreach (var (queue, ownSeat) in new[] { (hot, (int?)null), (obs, (int?)observerSeat) })
        {
            var messages = queue.ToArray();
            Assert.Equal(Enumerable.Range(1, actions).Select(v => (long)v), messages.Select(m => m.GetProperty("version").GetInt64()));
            Assert.All(messages, m => Assert.Equal(m.GetProperty("version").GetInt64(), m.GetProperty("view").GetProperty("version").GetInt64()));
            Assert.All(messages, m =>
            {
                var viewer = m.GetProperty("view").GetProperty("viewer").GetInt32();
                Assert.Equal(ownSeat ?? m.GetProperty("view").GetProperty("currentPlayer").GetInt32(), viewer);
            });
        }
    }

    [Fact]
    public async Task ReplayedActionIsNotBroadcastAgain()
    {
        await using var c = await _factory.ConnectAsync();
        var messages = Record(c);
        var (gameId, tokens) = await Hub.CreateAsync(c);
        var view = (await Hub.AttachAsync(c, gameId, tokens)).GetProperty("view");
        var (seat, action) = Hub.PlaceFirst(view);
        var id = Guid.NewGuid();

        await Hub.SubmitAsync(c, gameId, seat, 0, action, id);
        var replay = await Hub.SubmitAsync(c, gameId, seat, 0, action, id);
        await WaitForAsync(() => !messages.IsEmpty);
        await c.InvokeAsync<JsonElement>("GetSnapshot", gameId); // Rundreise: spätere Pushes wären jetzt angekommen
        await Task.Delay(200);

        Assert.True(replay.GetProperty("accepted").GetBoolean());
        Assert.Single(messages);
    }

    [Fact]
    public async Task ConcurrentSubmissionsFromTwoConnectionsProduceOneConsistentBroadcast()
    {
        await using var a = await _factory.ConnectAsync();
        await using var b = await _factory.ConnectAsync();
        await using var watcher = await _factory.ConnectAsync();
        var seen = Record(watcher);
        var (gameId, tokens) = await Hub.CreateAsync(a);
        var view = (await Hub.AttachAsync(a, gameId, tokens)).GetProperty("view");
        await Hub.AttachAsync(b, gameId, tokens);
        await Hub.AttachAsync(watcher, gameId, tokens[0]);
        var (seat, action) = Hub.PlaceFirst(view);

        var results = await Task.WhenAll(Hub.SubmitAsync(a, gameId, seat, 0, action), Hub.SubmitAsync(b, gameId, seat, 0, action));
        await WaitForAsync(() => !seen.IsEmpty);
        await Task.Delay(200);

        Assert.Single(results, r => r.GetProperty("accepted").GetBoolean());
        var message = Assert.Single(seen);
        Assert.Equal(1, message.GetProperty("version").GetInt64());
        Assert.Equal(1, message.GetProperty("view").GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task DrawnCardIsRedactedForOtherConnections()
    {
        await using var hotseat = await _factory.ConnectAsync();
        await using var observer = await _factory.ConnectAsync();
        var obs = Record(observer);
        var (gameId, tokens) = await Hub.CreateAsync(hotseat);
        var view = (await Hub.AttachAsync(hotseat, gameId, tokens)).GetProperty("view");
        var first = view.GetProperty("turnOrder")[0].GetInt32();
        var observerSeat = view.GetProperty("turnOrder")[1].GetInt32();
        await Hub.AttachAsync(observer, gameId, tokens[observerSeat]);

        // Partie spielen, bis der erste Spieler am Ende seines Zuges eine Karte zieht.
        var guard = 0;
        while (!obs.Any(m => m.GetRawText().Contains("cardDrawn", StringComparison.Ordinal)))
        {
            Assert.True(guard++ < 400, "keine Karte gezogen");
            var (seat, action) = NextAction(view, first);
            var r = await Hub.SubmitAsync(hotseat, gameId, seat, view.GetProperty("version").GetInt64(), action);
            Assert.True(r.GetProperty("accepted").GetBoolean(), r.ToString());
            view = await hotseat.InvokeAsync<JsonElement>("GetSnapshot", gameId);
            await WaitForAsync(() => obs.Count >= view.GetProperty("version").GetInt64());
        }

        var drawMessage = obs.First(m => m.GetRawText().Contains("cardDrawn", StringComparison.Ordinal));
        var drawEvent = drawMessage.GetProperty("events").EnumerateArray().Single(e => e.GetProperty("type").GetString()!.StartsWith("cardDrawn", StringComparison.Ordinal));
        Assert.Equal("cardDrawnRedacted", drawEvent.GetProperty("type").GetString());
        Assert.False(drawEvent.TryGetProperty("cardId", out _));
        Assert.Equal(first, drawEvent.GetProperty("playerId").GetInt32());
        Assert.Empty(drawMessage.GetProperty("view").GetProperty("hand").EnumerateArray());
        var drawerCards = drawMessage.GetProperty("view").GetProperty("players").EnumerateArray().Single(p => p.GetProperty("id").GetInt32() == first).GetProperty("cards").GetInt32();
        Assert.Equal(1, drawerCards);

        // Der Ziehende selbst (Hotseat-Snapshot im eigenen Zug wäre der Nächste) sieht die Karte über seine Sicht, sobald er am Zug ist.
        var ownView = (await Hub.AttachAsync(observer, gameId, tokens[first])).GetProperty("view");
        Assert.Single(ownView.GetProperty("hand").EnumerateArray());
    }

    /// <summary>Einfacher Ablauf: setzen, in Zug 1 des ersten Spielers erobern, sonst Phasen beenden.</summary>
    private static (int Seat, object Action) NextAction(JsonElement view, int attacker)
    {
        var current = view.GetProperty("currentPlayer").GetInt32();
        var phase = view.GetProperty("phase").GetString();
        var territories = view.GetProperty("territories").EnumerateArray()
            .ToDictionary(t => t.GetProperty("id").GetString()!, t => (Owner: t.GetProperty("owner").GetInt32(), Armies: t.GetProperty("armies").GetInt32()));
        switch (phase)
        {
            case "initialPlacement":
            case "reinforce":
                var front = territories.Where(t => t.Value.Owner == current && Map.NeighborsOf(t.Key).Any(n => territories[n].Owner != current))
                    .OrderByDescending(t => t.Value.Armies).ThenBy(t => t.Key, StringComparer.Ordinal).First().Key;
                return (current, new { type = "placeArmies", territoryId = front, count = view.GetProperty("placementQuota").GetInt32() });
            case "attack" when current == attacker && !view.GetProperty("conqueredThisTurn").GetBoolean():
                var options = territories.Where(t => t.Value.Owner == current && t.Value.Armies >= 2)
                    .SelectMany(t => Map.NeighborsOf(t.Key).Where(n => territories[n].Owner != current).Select(n => (From: t.Key, To: n)))
                    .OrderByDescending(o => territories[o.From].Armies - territories[o.To].Armies)
                    .ThenBy(o => o.From, StringComparer.Ordinal).ThenBy(o => o.To, StringComparer.Ordinal).ToList();
                if (options.Count > 0)
                {
                    var (from, to) = options[0];
                    return (current, new { type = "attack", from, to, dice = Math.Min(3, territories[from].Armies - 1) });
                }

                return (current, new { type = "endAttack" });
            case "attack":
                return (current, new { type = "endAttack" });
            case "occupy":
                return (current, new { type = "occupy", armies = view.GetProperty("occupation").GetProperty("minArmies").GetInt32() });
            case "fortify":
                return (current, new { type = "endTurn" });
            default:
                throw new InvalidOperationException(phase);
        }
    }
}
