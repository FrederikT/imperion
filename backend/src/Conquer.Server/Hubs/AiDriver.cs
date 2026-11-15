using System.Collections.Concurrent;
using System.Security.Cryptography;
using Conquer.Application.Ai;
using Conquer.Application.Games;
using Conquer.Application.Views;
using Conquer.Engine.State;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Hubs;

/// <summary>
/// Führt KI-Züge auf dem Server aus (E-17): Ist ein KI-Sitz am Zug, spielt der Treiber dessen Aktionen nacheinander,
/// mit einer kurzen Pause je Aktion (E-18, <c>Conquer:AiActionDelayMs</c>), bis wieder ein Mensch am Zug ist oder die
/// Partie endet. Je Partie läuft höchstens ein Durchlauf. Die KI sieht nur die Sicht ihres Sitzes; jede Aktion prüft
/// die Engine. Der Zufall der KI wird je Entscheidung aus Partie, Sitz und Version abgeleitet: zustandslos und auch
/// nach einem Neustart reproduzierbar (Review #32).
/// </summary>
internal sealed partial class AiDriver(
    GameService games,
    GameBroadcaster broadcaster,
    IOptions<ConquerOptions> options,
    TimeProvider clock,
    IHostApplicationLifetime lifetime,
    ILogger<AiDriver> logger)
{
    private readonly ConcurrentDictionary<Guid, Task> _running = new();

    /// <summary>Startet einen Durchlauf, falls ein KI-Sitz am Zug ist und noch keiner läuft.</summary>
    public void Kick(Guid gameId)
    {
        var started = new TaskCompletionSource();
        if (!_running.TryAdd(gameId, started.Task))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await RunAsync(gameId, lifetime.ApplicationStopping).ConfigureAwait(false);
            }
            finally
            {
                _running.TryRemove(gameId, out _);
                started.SetResult();
            }

            // Ein Mensch kann während des Endes dieses Durchlaufs gehandelt haben; dann erneut prüfen.
            if (!lifetime.ApplicationStopping.IsCancellationRequested && await AiToMoveAsync(gameId).ConfigureAwait(false))
            {
                Kick(gameId);
            }
        });
    }

    /// <summary>Wartet auf einen laufenden Durchlauf (Tests).</summary>
    public Task WhenIdleAsync(Guid gameId) => _running.TryGetValue(gameId, out var task) ? task : Task.CompletedTask;

    private async Task<bool> AiToMoveAsync(Guid gameId)
    {
        var session = await games.GetAsync(gameId).ConfigureAwait(false);
        return session is not null && IsAiTurn(session.State);
    }

    private static bool IsAiTurn(GameState state) =>
        state.Phase != GamePhase.GameOver && state.Players[state.CurrentPlayer].Kind == SeatKind.Ai;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Ein Fehler im KI-Durchlauf darf den Server nicht beenden; er wird geloggt, die Partie bleibt beim nächsten Anstoß spielbar.")]
    private async Task RunAsync(Guid gameId, CancellationToken stopping)
    {
        var o = options.Value;
        try
        {
            for (var i = 0; i < o.AiMaxActionsPerRun; i++)
            {
                var session = await games.GetAsync(gameId, stopping).ConfigureAwait(false);
                if (session is null || !IsAiTurn(session.State))
                {
                    return;
                }

                if (o.AiActionDelayMs > 0)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(o.AiActionDelayMs), clock, stopping).ConfigureAwait(false);
                }

                var state = session.State;
                var seat = state.CurrentPlayer;
                var view = ViewFactory.Create(session.Id, session.Map, state, session.Names, seat);
                var action = new SimpleAi(Seed(gameId, seat, state.Version)).NextAction(session.Map, view);
                var result = await session.SubmitAsync(seat, Guid.NewGuid(), state.Version, action,
                    (accepted, next) => broadcaster.BroadcastAsync(session, accepted, next), stopping).ConfigureAwait(false);
                if (!result.Accepted && result.ErrorCode != SessionErrors.StaleVersion)
                {
                    LogRejected(logger, gameId, seat, result.ErrorCode ?? "?");
                    return;
                }
            }

            LogLimit(logger, gameId, o.AiMaxActionsPerRun);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Server fährt herunter; nach dem Neustart stößt das nächste Attach die KI wieder an.
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, gameId);
        }
    }

    /// <summary>Seed je Entscheidung aus Partie, Sitz und Version (deterministisch, ohne gespeicherten KI-Zustand).</summary>
    internal static ulong Seed(Guid gameId, int seat, long version)
    {
        Span<byte> input = stackalloc byte[16 + sizeof(int) + sizeof(long)];
        gameId.TryWriteBytes(input);
        BitConverter.TryWriteBytes(input[16..], seat);
        BitConverter.TryWriteBytes(input[(16 + sizeof(int))..], version);
        return BitConverter.ToUInt64(SHA256.HashData(input));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "KI-Aktion in Partie {GameId} für Sitz {Seat} abgelehnt: {ErrorCode}")]
    private static partial void LogRejected(ILogger logger, Guid gameId, int seat, string errorCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "KI-Durchlauf in Partie {GameId} nach {Limit} Aktionen beendet (Schutzgrenze)")]
    private static partial void LogLimit(ILogger logger, Guid gameId, int limit);

    [LoggerMessage(Level = LogLevel.Error, Message = "KI-Durchlauf in Partie {GameId} fehlgeschlagen")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid gameId);
}
