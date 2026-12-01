using System.Collections.Concurrent;
using Conquer.Application.Games;
using Conquer.Engine.Actions;
using Conquer.Engine.State;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Hubs;

/// <summary>
/// Zeitlimit der manuellen Verteidigerwahl (GR-A-08, E-28, ADR-0007): Steht eine Partie in
/// <see cref="GamePhase.AwaitDefense"/>, reicht der Zeitgeber nach <c>Conquer:DefenseTimeoutSeconds</c> die Systemaktion
/// <see cref="ResolveDefense"/> für genau diese Version ein. Hat der Verteidiger vorher gewählt, ist die Version veraltet
/// und nichts geschieht. Die Wartezeit lebt nur im Speicher; nach einem Neustart beginnt sie beim nächsten Anbinden von vorn
/// (E-28). Sie läuft auch, wenn der Verteidiger nicht verbunden ist (E-28).
/// </summary>
internal sealed partial class DefenseTimer
{
    private readonly GameService _games;
    private readonly GameBroadcaster _broadcaster;
    private readonly AiDriver _ai;
    private readonly IOptions<ConquerOptions> _options;
    private readonly TimeProvider _clock;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<DefenseTimer> _logger;

    /// <summary>(Partie, Version), für die eine Wartezeit läuft.</summary>
    private readonly ConcurrentDictionary<(Guid GameId, long Version), byte> _waiting = new();

    public DefenseTimer(GameService games, GameBroadcaster broadcaster, AiDriver ai, IOptions<ConquerOptions> options, TimeProvider clock,
        IHostApplicationLifetime lifetime, ILogger<DefenseTimer> logger)
    {
        _games = games;
        _broadcaster = broadcaster;
        _ai = ai;
        _options = options;
        _clock = clock;
        _lifetime = lifetime;
        _logger = logger;
        broadcaster.Changed += Watch; // nach jeder verteilten Aktion
    }

    /// <summary>Anzahl laufender Wartezeiten (Tests warten darauf, statt auf feste Zeiten).</summary>
    internal int Waiting => _waiting.Count;

    /// <summary>Startet die Wartezeit, wenn die Partie auf eine Verteidigerwahl wartet und noch keine dafür läuft.</summary>
    public void Watch(Guid gameId) => _ = Task.Run(() => WatchAsync(gameId));

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt.")]
    private async Task WatchAsync(Guid gameId)
    {
        var stopping = _lifetime.ApplicationStopping;
        try
        {
            var session = await _games.GetAsync(gameId, stopping).ConfigureAwait(false);
            // GR-P-02: Während der Pause ruht das Zeitlimit; nach dem Weiter startet es über den Broadcast neu
            if (session?.State is not { Phase: GamePhase.AwaitDefense, Pause: null } state)
            {
                return;
            }

            var version = state.Version;
            if (!_waiting.TryAdd((gameId, version), 0))
            {
                return; // läuft schon für diese Version
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(_options.Value.DefenseTimeoutSeconds), _clock, stopping).ConfigureAwait(false);
                var current = await _games.GetAsync(gameId, stopping).ConfigureAwait(false);
                if (current is null)
                {
                    return;
                }

                var result = await current.SubmitSystemAsync(version, new ResolveDefense(),
                    (accepted, next) => _broadcaster.BroadcastAsync(current, accepted, next), stopping).ConfigureAwait(false);
                if (result.Accepted)
                {
                    LogResolved(_logger, gameId, version);
                    _ai.Kick(gameId); // ein KI-Angreifer setzt seinen Zug fort
                }
            }
            finally
            {
                _waiting.TryRemove((gameId, version), out _);
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Server fährt herunter; nach dem Neustart beginnt die Wartezeit beim Anbinden neu (E-28).
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, gameId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Verteidigung in Partie {GameId} (Version {Version}) nach Zeitlimit automatisch entschieden")]
    private static partial void LogResolved(ILogger logger, Guid gameId, long version);

    [LoggerMessage(Level = LogLevel.Error, Message = "Zeitlimit der Verteidigung für Partie {GameId} fehlgeschlagen")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid gameId);
}
