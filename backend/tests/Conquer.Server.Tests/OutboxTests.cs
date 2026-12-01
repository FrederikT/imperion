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

                owner.Sent.Enqueue((connectionId, args[0]));
            }
        }
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        for (var i = 0; i < 100 && !condition(); i++)
        {
            await Task.Delay(20);
        }

        Assert.True(condition());
    }

    [Fact]
    public async Task ASlowReceiverDelaysNeitherTheCallerNorOthersAndKeepsItsOrder()
    {
        var hub = new FakeHubContext();
        var broadcaster = new GameBroadcaster(hub, new ConnectionRegistry(), NullLogger<GameBroadcaster>.Instance);
        var game = Guid.NewGuid();

        var started = DateTime.UtcNow;
        for (var v = 1; v <= 3; v++)
        {
            broadcaster.Enqueue("slow", game, v, "m", v);
            broadcaster.Enqueue("fast", game, v, "m", v);
        }

        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(1)); // Einreihen wartet nicht auf Zustellung
        await UntilAsync(() => hub.Sent.Count(s => s.Connection == "fast") == 3);
        Assert.DoesNotContain(hub.Sent, s => s.Connection == "slow");

        hub.Release.SetResult();
        await UntilAsync(() => hub.Sent.Count(s => s.Connection == "slow") == 3);
        Assert.Equal([1, 2, 3], hub.Sent.Where(s => s.Connection == "slow").Select(s => (int)s.Message!));
        Assert.Equal([1, 2, 3], hub.Sent.Where(s => s.Connection == "fast").Select(s => (int)s.Message!));
    }

    [Fact]
    public async Task AFullQueueDropsFurtherMessages()
    {
        var hub = new FakeHubContext();
        var broadcaster = new GameBroadcaster(hub, new ConnectionRegistry(), NullLogger<GameBroadcaster>.Instance);
        var game = Guid.NewGuid();

        for (var v = 1; v <= GameBroadcaster.MaxPending + 5; v++)
        {
            broadcaster.Enqueue("slow", game, v, "m", v);
        }

        hub.Release.SetResult();
        await UntilAsync(() => hub.Sent.Count == GameBroadcaster.MaxPending);
        await Task.Delay(100);
        Assert.Equal(GameBroadcaster.MaxPending, hub.Sent.Count); // der Client lädt bei der Lücke den Snapshot (ADR-0002)
    }
}
