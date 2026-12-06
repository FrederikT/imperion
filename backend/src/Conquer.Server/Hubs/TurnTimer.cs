using Conquer.Application.Games;
using Conquer.Engine;
using Conquer.Engine.Actions;
using Conquer.Engine.State;

namespace Conquer.Server.Hubs;

/// <summary>Push <see cref="GameHub.TurnDeadline"/>: Restzeit des laufenden Zugs (GR-S-14); der Client zählt ab Empfang.</summary>
public sealed record TurnDeadlineMessage(Guid GameId, int Seat, int Turn, int RemainingSeconds);

/// <summary>
/// Zug-Timer (F-60, E-33, GR-S-14, ADR-0007): Hat die Partie ein Zeitlimit und ist ein Mensch am Zug, reicht der Zeitgeber
/// nach Ablauf <see cref="TurnTimeout"/> ein. Je Partie läuft höchstens eine Wartezeit für (Sitz, Zug, Setzschritt); ein
/// neuer Zug oder Setzschritt ersetzt sie, eine Pause bricht sie ab, danach beginnt sie neu (GR-P-05). Während einer
/// offenen Verteidigerwahl läuft sie weiter; ist sie dann abgelaufen, folgt das Zugende nach der Wahl. Die Wartezeit lebt
/// nur im Speicher; nach einem Neustart beginnt sie beim nächsten Anbinden neu.
/// </summary>
internal sealed partial class TurnTimer : IDisposable
{
    private readonly GameService _games;
    private readonly GameBroadcaster _broadcaster;
    private readonly AiDriver _ai;
    private readonly TimeProvider _clock;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<TurnTimer> _logger;

    /// <summary>Wiederholungen, wenn zwischen Lesen und Einreichen eine andere Aktion die Version erhöht hat.</summary>
    private const int StaleRetries = 3;

    private sealed record Key(int Seat, int Turn, int Step);

    private sealed record Wait(Key Key, DateTimeOffset Deadline, CancellationTokenSource Cancel);

    private readonly object _gate = new();

    // shortcut: ein Lock für alle Partien, damit sich Bewertungen nicht überholen; je Partie sperren, wenn es eng wird
    private readonly SemaphoreSlim _order = new(1, 1);
    private readonly Dictionary<Guid, Wait> _waits = [];

    public TurnTimer(GameService games, GameBroadcaster broadcaster, AiDriver ai, TimeProvider clock, IHostApplicationLifetime lifetime,
        ILogger<TurnTimer> logger)
    {
        _games = games;
        _broadcaster = broadcaster;
        _ai = ai;
        _clock = clock;
        _lifetime = lifetime;
        _logger = logger;
        broadcaster.Changed += Watch; // nach jeder verteilten Aktion
    }

    public void Dispose() => _order.Dispose();

    /// <summary>Laufende Wartezeiten (Tests warten darauf statt auf feste Zeiten).</summary>
    internal int Waiting
    {
        get
        {
            lock (_gate)
            {
                return _waits.Count;
            }
        }
    }

    /// <summary>Bewertet die Partie neu: Wartezeit starten, behalten, ersetzen, abbrechen oder sofort einreichen.</summary>
    public void Watch(Guid gameId) => _ = Task.Run(() => WatchAsync(gameId, announce: false));

    /// <summary>Wie <see cref="Watch"/>, sendet aber die Restzeit auch bei unveränderter Wartezeit (Anbinden, Neustart).</summary>
    public void Announce(Guid gameId) => _ = Task.Run(() => WatchAsync(gameId, announce: true));

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt.")]
    private async Task WatchAsync(Guid gameId, bool announce)
    {
        Wait? fire = null;
        await _order.WaitAsync(_lifetime.ApplicationStopping).ConfigureAwait(false);
        try
        {
            // Lesen und Entscheiden in fester Reihenfolge: eine ältere Bewertung kann eine neuere nicht überschreiben
            var state = (await _games.GetAsync(gameId, _lifetime.ApplicationStopping).ConfigureAwait(false))?.State;
            var key = state is null ? null : KeyOf(state);
            Wait? wait;
            var fireNow = false;
            lock (_gate)
            {
                _waits.TryGetValue(gameId, out var running);
                if (key is null)
                {
                    // Kein Limit, Spielende, Pause oder KI am Zug: nichts zu messen
                    Cancel(gameId, running);
                    return;
                }

                if (running is not null && running.Key == key)
                {
                    // Gleicher Zug: Wartezeit bleibt. Abgelaufen (z. B. nach der Verteidigerwahl): jetzt einreichen.
                    fireNow = _clock.GetUtcNow() >= running.Deadline && state!.Phase != GamePhase.AwaitDefense;
                    wait = running;
                }
                else
                {
                    Cancel(gameId, running);
                    wait = new Wait(key, _clock.GetUtcNow().AddMinutes(state!.Rules.TurnTimeLimitMinutes),
                        CancellationTokenSource.CreateLinkedTokenSource(_lifetime.ApplicationStopping));
                    _waits[gameId] = wait;
                    announce = true;
                    var token = wait.Cancel.Token; // vor einem späteren Dispose lesen
                    var started = wait;
                    _ = Task.Run(() => DelayAsync(gameId, started, token));
                }
            }

            if (announce)
            {
                var remaining = (int)Math.Ceiling(Math.Max(0, (wait.Deadline - _clock.GetUtcNow()).TotalSeconds));
                await _broadcaster.SendAsync(gameId, GameHub.TurnDeadline, new TurnDeadlineMessage(gameId, key.Seat, key.Turn, remaining)).ConfigureAwait(false);
            }

            if (fireNow)
            {
                fire = wait;
            }
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, gameId);
        }
        finally
        {
            _order.Release();
        }

        if (fire is not null)
        {
            await FireAsync(gameId, fire).ConfigureAwait(false); // außerhalb: das Einreichen löst selbst eine Bewertung aus
        }
    }

    private async Task DelayAsync(Guid gameId, Wait wait, CancellationToken token)
    {
        try
        {
            var due = wait.Deadline - _clock.GetUtcNow();
            await Task.Delay(due > TimeSpan.Zero ? due : TimeSpan.Zero, _clock, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return; // neuer Zug, Pause oder Herunterfahren
        }

        await FireAsync(gameId, wait).ConfigureAwait(false);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt.")]
    private async Task FireAsync(Guid gameId, Wait wait)
    {
        try
        {
            for (var i = 0; i < StaleRetries; i++)
            {
                var session = await _games.GetAsync(gameId, _lifetime.ApplicationStopping).ConfigureAwait(false);
                if (session is null || KeyOf(session.State) != wait.Key || session.State.Phase == GamePhase.AwaitDefense)
                {
                    return; // anderer Zug, Pause – oder Verteidigerwahl: Zugende folgt beim nächsten Watch
                }

                var result = await session.SubmitSystemAsync(session.State.Version, new TurnTimeout(),
                    (accepted, next) => _broadcaster.BroadcastAsync(session, accepted, next), _lifetime.ApplicationStopping).ConfigureAwait(false);
                if (result.Accepted)
                {
                    LogTimedOut(_logger, gameId, wait.Key.Seat, wait.Key.Turn);
                    _ai.Kick(gameId); // als Nächstes kann eine KI am Zug sein
                    return;
                }

                if (result.ErrorCode != SessionErrors.StaleVersion)
                {
                    return;
                }
            }
        }
        catch (OperationCanceledException) when (_lifetime.ApplicationStopping.IsCancellationRequested)
        {
            // Server fährt herunter
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, gameId);
        }
    }

    /// <summary>Schlüssel des Zugs, der gemessen wird, oder <c>null</c> (kein Limit, Spielende, Pause, kein Mensch am Zug).</summary>
    private static Key? KeyOf(GameState state)
    {
        if (state.Rules.TurnTimeLimitMinutes <= 0 || state.Phase == GamePhase.GameOver || state.Pause is not null)
        {
            return null;
        }

        var seat = state.CurrentPlayer;
        if (state.Players[seat].Kind != SeatKind.Human)
        {
            return null;
        }

        // In der Startaufstellung ist jeder Setzschritt ein eigener Zug (E-33). Rest minus Schrittquote bleibt beim
        // Teilsetzen gleich (beide sinken) und sinkt erst mit dem nächsten Schritt; Teilsetzen startet die Uhr nicht neu (E-57)
        return new Key(seat, state.Turn,
            state.Phase == GamePhase.InitialPlacement ? state.Players[seat].ArmiesToPlace - state.PlacementQuota : 0);
    }

    /// <summary>Unter <c>_gate</c>: laufende Wartezeit abbrechen und entfernen.</summary>
    private void Cancel(Guid gameId, Wait? running)
    {
        if (running is null)
        {
            return;
        }

        running.Cancel.Cancel();
        running.Cancel.Dispose();
        _waits.Remove(gameId);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Zeit abgelaufen: Zug {Turn} von Sitz {Seat} in Partie {GameId} beendet")]
    private static partial void LogTimedOut(ILogger logger, Guid gameId, int seat, int turn);

    [LoggerMessage(Level = LogLevel.Error, Message = "Zug-Timer für Partie {GameId} fehlgeschlagen")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid gameId);
}
