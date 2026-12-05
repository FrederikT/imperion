using System.Collections.Concurrent;
using Conquer.Application.Games;
using Conquer.Application.Views;
using Conquer.Engine.State;
using Microsoft.AspNetCore.SignalR;

namespace Conquer.Server.Hubs;

/// <summary>Push <see cref="GameHub.Resync"/>: Nachrichten gingen verloren, bitte den Snapshot neu laden (Issue #60).</summary>
public sealed record ResyncMessage(Guid GameId);

/// <summary>
/// Verteilt angenommene Aktionen je Verbindung mit gefilterter Sicht (ADR-0002). Genutzt vom Hub für Aktionen der
/// Clients und vom KI-Treiber für KI-Züge, damit beide gleich verteilen.
/// <para>
/// Ausgangswarteschlange je Verbindung (Issue #60): Nachrichten werden unter der Sitzungssperre in Versionsreihenfolge
/// eingereiht, gesendet wird danach. Ein langsamer Empfänger hält so weder die Partie noch andere Empfänger auf. Staut sich
/// eine Verbindung, verwirft die Schlange weitere Nachrichten; ist sie wieder leer, bekommt die Verbindung
/// <see cref="GameHub.Resync"/> und lädt den Snapshot nach. Das gilt auch nach einem Sendefehler – so geht auch eine
/// verlorene letzte Nachricht nicht unbemerkt verloren (Review #76).
/// </para>
/// </summary>
internal sealed partial class GameBroadcaster(IHubContext<GameHub> hub, ConnectionRegistry connections, ILogger<GameBroadcaster> logger)
{
    /// <summary>Nach jeder verteilten Aktion (Mensch oder KI), z. B. für die Abwesenheitsprüfung (F-55).</summary>
    public event Action<Guid>? Changed;

    /// <summary>Höchste Wartezeit je Empfänger und Nachricht.</summary>
    internal static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Höchstens so viele Nachrichten warten je Verbindung; darüber wird verworfen.</summary>
    internal const int MaxPending = 64;

    private sealed class Outbox
    {
        public Task Tail = Task.CompletedTask;
        public int Pending;

        /// <summary>Es ging etwas verloren (verworfen oder Sendefehler): nach dem Leeren <see cref="GameHub.Resync"/>.</summary>
        public bool Dirty;
    }

    private readonly ConcurrentDictionary<string, Outbox> _outboxes = new();

    /// <summary>
    /// Läuft innerhalb der Sitzungssperre (Versionsreihenfolge je Partie) mit genau dem Folgezustand der Aktion: Sicht je
    /// Empfänger bauen und einreihen, nicht auf die Zustellung warten.
    /// </summary>
    public Task BroadcastAsync(GameSession session, SubmitResult result, GameState state)
    {
        foreach (var (connectionId, seats) in connections.ForGame(session.Id))
        {
            var viewer = GameHub.ViewerFor(state, seats);
            var message = new StateChangedMessage(result.Version, ViewFactory.EventsFor(result.Events, viewer),
                ViewFactory.Create(session.Id, session.Map, state, session.Names, viewer, session.Dice, session.Patterns));
            Enqueue(connectionId, session.Id, result.Version, GameHub.StateChanged, message);
        }

        Changed?.Invoke(session.Id);
        return Task.CompletedTask;
    }

    /// <summary>Sendet eine Nachricht an alle Verbindungen der Partie (z. B. Pause-Anfragen, ADR-0008).</summary>
    public Task SendAsync(Guid gameId, string method, object message)
    {
        foreach (var (connectionId, _) in connections.ForGame(gameId))
        {
            Enqueue(connectionId, gameId, -1, method, message);
        }

        return Task.CompletedTask;
    }

    /// <summary>Sendet <see cref="GameHub.SeatSubstituted"/> an alle Verbindungen der Partie (F-55).</summary>
    public Task SeatSubstitutedAsync(Guid gameId, SeatSubstitutedMessage message) => SendAsync(gameId, GameHub.SeatSubstituted, message);

    /// <summary>Sendet <see cref="GameHub.AiStalled"/> an alle Verbindungen der Partie (Issue #34).</summary>
    public Task AiStalledAsync(Guid gameId, AiStalledMessage message) => SendAsync(gameId, GameHub.AiStalled, message);

    /// <summary>Getrennte Verbindung: ihre Schlange vergessen (noch laufende Sendungen laufen ins Leere).</summary>
    public void Forget(string connectionId) => _outboxes.TryRemove(connectionId, out _);

    /// <summary>Reiht eine Nachricht für eine Verbindung ein; je Verbindung in Reihenfolge, über Verbindungen hinweg parallel.</summary>
    internal void Enqueue(string connectionId, Guid gameId, long version, string method, object message)
    {
        // Getrennte Verbindung: keine neue Schlange anlegen, die niemand mehr entfernt (Review #76)
        if (connections.Get(connectionId) is null)
        {
            return;
        }

        var box = _outboxes.GetOrAdd(connectionId, _ => new Outbox());
        lock (box)
        {
            if (box.Pending >= MaxPending)
            {
                box.Dirty = true;
                LogDropped(logger, gameId, version, connectionId);
                return;
            }

            Append(box, connectionId, gameId, version, method, message);
        }
    }

    /// <summary>Hängt eine Sendung an die Kette (unter <c>lock (box)</c>).</summary>
    private void Append(Outbox box, string connectionId, Guid gameId, long version, string method, object message)
    {
        box.Pending++;
        box.Tail = box.Tail.ContinueWith(_ => SendOneAsync(box, connectionId, gameId, version, method, message),
            CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Die Aktion ist bereits gespeichert; ein Fehler bei einem Empfänger darf weder andere Empfänger noch die Schlange treffen.")]
    private async Task SendOneAsync(Outbox box, string connectionId, Guid gameId, long version, string method, object message)
    {
        using var timeout = new CancellationTokenSource(SendTimeout);
        try
        {
            await hub.Clients.Client(connectionId).SendAsync(method, message, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogSendFailed(logger, ex, method, gameId, version);
            if (method != GameHub.Resync) // ein gescheitertes Resync nicht wiederholen, sonst Endlosschleife (Review #76)
            {
                lock (box)
                {
                    box.Dirty = true;
                }
            }
        }
        finally
        {
            lock (box)
            {
                box.Pending--;
                if (box.Pending == 0 && box.Dirty)
                {
                    // Schlange leer, aber etwas fehlt: Client lädt den Snapshot nach (ADR-0002)
                    box.Dirty = false;
                    Append(box, connectionId, gameId, -1, GameHub.Resync, new ResyncMessage(gameId));
                }
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Method} für Partie {GameId}, Version {Version} konnte nicht zugestellt werden")]
    private static partial void LogSendFailed(ILogger logger, Exception exception, string method, Guid gameId, long version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ausgangswarteschlange voll: Nachricht für Partie {GameId}, Version {Version} an {ConnectionId} verworfen")]
    private static partial void LogDropped(ILogger logger, Guid gameId, long version, string connectionId);
}
