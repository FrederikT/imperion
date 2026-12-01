using Conquer.Application.Games;
using Conquer.Application.Views;
using Conquer.Engine.State;
using Microsoft.AspNetCore.SignalR;

namespace Conquer.Server.Hubs;

/// <summary>
/// Verteilt angenommene Aktionen je Verbindung mit gefilterter Sicht (ADR-0002). Genutzt vom Hub für Aktionen der
/// Clients und vom KI-Treiber für KI-Züge, damit beide gleich verteilen.
/// </summary>
internal sealed partial class GameBroadcaster(IHubContext<GameHub> hub, ConnectionRegistry connections, ILogger<GameBroadcaster> logger)
{
    /// <summary>Nach jeder verteilten Aktion (Mensch oder KI), z. B. für die Abwesenheitsprüfung (F-55).</summary>
    public event Action<Guid>? Changed;

    /// <summary>Höchste Wartezeit je Empfänger beim Verteilen.</summary>
    internal static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Läuft innerhalb der Sitzungssperre (Versionsreihenfolge je Partie) mit genau dem Folgezustand der Aktion.
    /// Gesendet wird ohne Abbruch durch den Einreicher; ein Fehler bei einem Empfänger hält die anderen nicht auf.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Die Aktion ist bereits gespeichert; ein Fehler bei einem Empfänger darf weder andere Empfänger noch den Einreicher treffen.")]
    public async Task BroadcastAsync(GameSession session, SubmitResult result, GameState state)
    {
        foreach (var (connectionId, seats) in connections.ForGame(session.Id))
        {
            // Zeitgrenze je Empfänger: ein Client, der nicht liest, darf die Partie (Sitzungssperre) nicht blockieren.
            // Wer eine Version verpasst, erkennt die Lücke an der Versionsnummer und lädt den Snapshot (ADR-0002).
            using var timeout = new CancellationTokenSource(SendTimeout);
            try
            {
                var viewer = GameHub.ViewerFor(state, seats);
                var message = new StateChangedMessage(result.Version, ViewFactory.EventsFor(result.Events, viewer),
                    ViewFactory.Create(session.Id, session.Map, state, session.Names, viewer));
                await hub.Clients.Client(connectionId).SendAsync(GameHub.StateChanged, message, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogSendFailed(logger, ex, session.Id, result.Version);
            }
        }

        Changed?.Invoke(session.Id);
    }

    /// <summary>Sendet eine Nachricht an alle Verbindungen der Partie (z. B. Pause-Anfragen, ADR-0008); ohne Sitzungssperre.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Ein Fehler bei einem Empfänger darf die anderen nicht aufhalten.")]
    public async Task SendAsync(Guid gameId, string method, object message)
    {
        foreach (var (connectionId, _) in connections.ForGame(gameId))
        {
            using var timeout = new CancellationTokenSource(SendTimeout);
            try
            {
                await hub.Clients.Client(connectionId).SendAsync(method, message, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogSendFailed(logger, ex, gameId, -1);
            }
        }
    }

    /// <summary>Sendet <see cref="GameHub.SeatSubstituted"/> an alle Verbindungen der Partie (F-55).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Ein Fehler bei einem Empfänger darf die anderen nicht aufhalten.")]
    public async Task SeatSubstitutedAsync(Guid gameId, SeatSubstitutedMessage message)
    {
        foreach (var (connectionId, _) in connections.ForGame(gameId))
        {
            using var timeout = new CancellationTokenSource(SendTimeout);
            try
            {
                await hub.Clients.Client(connectionId).SendAsync(GameHub.SeatSubstituted, message, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogSendFailed(logger, ex, gameId, message.Version);
            }
        }
    }

    /// <summary>Sendet <see cref="GameHub.AiStalled"/> an alle Verbindungen der Partie (Issue #34); ohne Sitzungssperre.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Ein Fehler bei einem Empfänger darf die anderen nicht aufhalten.")]
    public async Task AiStalledAsync(Guid gameId, AiStalledMessage message)
    {
        foreach (var (connectionId, _) in connections.ForGame(gameId))
        {
            using var timeout = new CancellationTokenSource(SendTimeout);
            try
            {
                await hub.Clients.Client(connectionId).SendAsync(GameHub.AiStalled, message, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogStalledSendFailed(logger, ex, gameId, message.Version);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "StateChanged für Partie {GameId}, Version {Version} konnte nicht zugestellt werden")]
    private static partial void LogSendFailed(ILogger logger, Exception exception, Guid gameId, long version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "AiStalled für Partie {GameId}, Version {Version} konnte nicht zugestellt werden")]
    private static partial void LogStalledSendFailed(ILogger logger, Exception exception, Guid gameId, long version);
}
