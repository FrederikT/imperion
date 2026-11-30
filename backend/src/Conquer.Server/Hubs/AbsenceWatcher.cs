using System.Collections.Concurrent;
using Conquer.Application.Games;
using Conquer.Engine.State;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Hubs;

/// <summary>Push, wenn die KI für einen abwesenden Menschen dessen Zug spielt (F-55).</summary>
public sealed record SeatSubstitutedMessage(Guid GameId, long Version, int Seat, int Turn);

/// <summary>
/// Sitzübernahme bei Abwesenheit (F-55, MULTIPLAYER §4): Ist ein Mensch am Zug, ohne dass eine Verbindung seinen Sitz
/// hält, während andere verbunden sind und warten, spielt nach <c>Conquer:AbsentTurnSeconds</c> die KI diesen einen Zug.
/// Kehrt der Mensch zurück, endet die Stellvertretung sofort; im nächsten eigenen Zug spielt er ohnehin selbst. Im Hotseat
/// hält ein Gerät alle Sitze: Fehlt es, ist niemand verbunden, und es wird nichts übernommen.
/// </summary>
internal sealed partial class AbsenceWatcher
{
    private readonly GameService _games;
    private readonly ConnectionRegistry _connections;
    private readonly AiDriver _ai;
    private readonly GameBroadcaster _broadcaster;
    private readonly IOptions<ConquerOptions> _options;
    private readonly TimeProvider _clock;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<AbsenceWatcher> _logger;

    /// <summary>Laufende Wartezeit je Partie (Sitz und Zug, für den sie läuft).</summary>
    private readonly ConcurrentDictionary<Guid, (int Seat, int Turn)> _pending = new();

    public AbsenceWatcher(GameService games, ConnectionRegistry connections, AiDriver ai, GameBroadcaster broadcaster,
        IOptions<ConquerOptions> options, TimeProvider clock, IHostApplicationLifetime lifetime, ILogger<AbsenceWatcher> logger)
    {
        _games = games;
        _connections = connections;
        _ai = ai;
        _broadcaster = broadcaster;
        _options = options;
        _clock = clock;
        _lifetime = lifetime;
        _logger = logger;
        broadcaster.Changed += Watch; // nach jeder verteilten Aktion (Mensch oder KI)
    }

    /// <summary>Prüft die Partie (nach Aktionen, Anbinden und Trennen); startet bei Abwesenheit die Wartezeit.</summary>
    public void Watch(Guid gameId)
    {
        if (_options.Value.AbsentTurnSeconds > 0)
        {
            _ = Task.Run(() => CheckAsync(gameId));
        }
    }

    /// <summary>Ob der Sitz abwesend ist: Andere Verbindungen der Partie bestehen, keine hält diesen Sitz.</summary>
    internal bool Absent(Guid gameId, int seat)
    {
        var connections = _connections.ForGame(gameId).ToList();
        return connections.Count > 0 && !connections.Any(c => c.Seats.Contains(seat));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt, die Partie bleibt spielbar.")]
    private async Task CheckAsync(Guid gameId)
    {
        var stopping = _lifetime.ApplicationStopping;
        try
        {
            var state = (await _games.GetAsync(gameId, stopping).ConfigureAwait(false))?.State;
            if (state is null || state.Phase == GamePhase.GameOver || state.Players[state.CurrentPlayer].Kind != SeatKind.Human)
            {
                return;
            }

            var seat = state.CurrentPlayer;
            if (!Absent(gameId, seat))
            {
                _ai.EndSubstitute(gameId, seat); // zurückgekehrt: ab sofort wieder selbst
                return;
            }

            var key = (seat, state.Turn);
            if (_ai.IsSubstituted(gameId, seat, state.Turn) || !_pending.TryAdd(gameId, key))
            {
                return; // übernimmt schon, oder die Wartezeit läuft bereits
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(_options.Value.AbsentTurnSeconds), _clock, stopping).ConfigureAwait(false);
            }
            finally
            {
                _pending.TryRemove(new KeyValuePair<Guid, (int, int)>(gameId, key));
            }

            var now = (await _games.GetAsync(gameId, stopping).ConfigureAwait(false))?.State;
            if (now is null || now.Phase == GamePhase.GameOver || now.CurrentPlayer != seat || now.Turn != key.Turn || !Absent(gameId, seat))
            {
                return; // inzwischen gezogen, Zug vorbei oder zurückgekehrt
            }

            LogSubstituted(_logger, gameId, seat, now.Turn);
            await _broadcaster.SeatSubstitutedAsync(gameId, new SeatSubstitutedMessage(gameId, now.Version, seat, now.Turn)).ConfigureAwait(false);
            _ai.Substitute(gameId, seat, now.Turn);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Server fährt herunter
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, gameId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Partie {GameId}: Sitz {Seat} ist abwesend, die KI spielt Zug {Turn}")]
    private static partial void LogSubstituted(ILogger logger, Guid gameId, int seat, int turn);

    [LoggerMessage(Level = LogLevel.Error, Message = "Abwesenheitsprüfung für Partie {GameId} fehlgeschlagen")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid gameId);
}
