using System.Collections.Concurrent;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conquer.Server.Tests;

/// <summary>Issue #60: Ausgangswarteschlange je Verbindung im <see cref="GameBroadcaster"/>.</summary>
public sealed class OutboxTests
{
    /// <summary>Hub-Kontext, dessen Clients Sendungen protokollieren; „slow“ wartet, bis der Test ihn freigibt.</summary>
    private sealed class FakeHubContext : IHubContext<GameHub>, IHubClients
    {
        public readonly ConcurrentQueue<(string Connection, object? Message)> Sent = new();
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int FlakyCalls;
        public int BrokenCalls;

        public IHubClients Clients => this;
        public IGroupManager Groups => throw new NotSupportedException();

        IClientProxy IHubClients<IClientProxy>.Client(string connectionId) => new Proxy(this, connectionId);

        IClientProxy IHubClients<IClientProxy>.All => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Group(string groupName) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.User(string userId) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();

        private sealed class Proxy(FakeHubContext owner, string connectionId) : IClientProxy
        {
            public async Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            {
                if (connectionId == "slow")
                {
                    await owner.Release.Task.WaitAsync(cancellationToken);
                }

                if (connectionId == "broken")
                {
                    Interlocked.Increment(ref owner.BrokenCalls);
                    throw new IOException("Verbindung weg (Test)");
                }

                if (connectionId == "flaky" && Interlocked.Increment(ref owner.FlakyCalls) == 1)
                {
                    throw new IOException("Verbindung gestört (Test)");
                }

                owner.Sent.Enqueue((connectionId, method == GameHub.Resync ? "resync" : args[0]));
            }
        }
    }

    /// <summary>Broadcaster mit angemeldeten Verbindungen (nur angemeldete bekommen eine Schlange).</summary>
    private static GameBroadcaster Create(FakeHubContext hub, Guid game, params string[] ids)
    {
        var registry = new ConnectionRegistry();
        foreach (var id in ids)
        {
            registry.Attach(id, game, [], [0]);
        }

        return new GameBroadcaster(hub, registry, NullLogger<GameBroadcaster>.Instance);
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 250 && !condition(); i++)
        {
            await Task.Delay(20);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task ASlowReceiverDelaysNeitherTheCallerNorOthersAndKeepsItsOrder()
    {
        var hub = new FakeHubContext();
        var game = Guid.NewGuid();
        var broadcaster = Create(hub, game, "slow", "fast");

        var started = DateTime.UtcNow;
        for (var v = 1; v <= 3; v++)
        {
            broadcaster.Enqueue("slow", game, v, "m", v);
            broadcaster.Enqueue("fast", game, v, "m", v);
        }

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(3)); // Einreihen wartet nicht auf Zustellung
        await UntilAsync(() => hub.Sent.Count(s => s.Connection == "fast") == 3);
        Assert.DoesNotContain(hub.Sent, s => s.Connection == "slow");

        hub.Release.SetResult();
        await UntilAsync(() => hub.Sent.Count(s => s.Connection == "slow") == 3);
        Assert.Equal([1, 2, 3], hub.Sent.Where(s => s.Connection == "slow").Select(s => (int)s.Message!));
        Assert.Equal([1, 2, 3], hub.Sent.Where(s => s.Connection == "fast").Select(s => (int)s.Message!));
    }

    [Fact]
    public async Task AFullQueueDropsAndAsksForAResyncWhenDrained()
    {
        var hub = new FakeHubContext();
        var game = Guid.NewGuid();
        var broadcaster = Create(hub, game, "slow");

        for (var v = 1; v <= GameBroadcaster.MaxPending + 5; v++)
        {
            broadcaster.Enqueue("slow", game, v, "m", v);
        }

        hub.Release.SetResult();
        await UntilAsync(() => hub.Sent.Count == GameBroadcaster.MaxPending + 1);
        Assert.Equal("resync", hub.Sent.Last().Message); // die verworfenen (neuesten) Versionen holt der Snapshot nach
        Assert.Equal(GameBroadcaster.MaxPending, hub.Sent.Count(s => s.Message is int));
    }

    [Fact]
    public async Task AFailedSendKeepsTheChainAndAsksForAResync()
    {
        var hub = new FakeHubContext();
        var game = Guid.NewGuid();
        var broadcaster = Create(hub, game, "flaky");

        broadcaster.Enqueue("flaky", game, 1, "m", 1); // scheitert
        broadcaster.Enqueue("flaky", game, 2, "m", 2);

        await UntilAsync(() => hub.Sent.Count == 2);
        // Reihenfolge offen: Ist die Warteschlange nach dem Fehler kurz leer, geht das Resync vor Nachricht 2 hinaus
        Assert.Equal(new HashSet<object?> { 2, "resync" }, hub.Sent.Select(s => s.Message).ToHashSet());
        await Task.Delay(100);
        Assert.Equal(2, hub.Sent.Count); // genau ein Resync, nichts doppelt
    }

    [Fact]
    public async Task AFailedResyncIsNotRepeatedForever()
    {
        var hub = new FakeHubContext();
        var game = Guid.NewGuid();
        var broadcaster = Create(hub, game, "broken");

        broadcaster.Enqueue("broken", game, 1, "m", 1); // jede Sendung scheitert, auch das Resync

        await Task.Delay(300);
        Assert.Equal(2, hub.BrokenCalls); // Nachricht und genau ein Resync
    }

    [Fact]
    public void ADetachedConnectionGetsNoQueue()
    {
        var hub = new FakeHubContext();
        var broadcaster = Create(hub, Guid.NewGuid());

        broadcaster.Enqueue("gone", Guid.NewGuid(), 1, "m", 1);

        Assert.Empty(hub.Sent);
    }
}
