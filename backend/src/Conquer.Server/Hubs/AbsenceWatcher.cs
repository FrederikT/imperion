using System.Collections.Concurrent;
using Conquer.Application.Games;
using Conquer.Engine.State;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Hubs;

/// <summary>
/// Push zur Sitzübernahme (F-55): <paramref name="Active"/> = die KI spielt den Zug <paramref name="Turn"/> des abwesenden
/// Menschen auf <paramref name="Seat"/>; <c>false</c> = die Vertretung ist beendet (der Mensch ist zurück).
/// </summary>
public sealed record SeatSubstitutedMessage(Guid GameId, long Version, int Seat, int Turn, bool Active = true);

/// <summary>
/// Sitzübernahme bei Abwesenheit (F-55, MULTIPLAYER §4): Ist ein Mensch am Zug, ohne dass eine Verbindung seinen Sitz
/// hält, während andere verbunden sind und warten, spielt nach <c>Conquer:AbsentTurnSeconds</c> die KI diesen einen Zug.
/// Je Partie läuft höchstens eine Wartezeit, und zwar immer für den aktuellen (Sitz, Zug): Wechselt der Zug oder kehrt
/// der Mensch zurück, wird sie abgebrochen; trennt er sich erneut, beginnt sie neu (Review #51). Im Hotseat hält ein
/// Gerät alle Sitze: Fehlt es, ist niemand verbunden, und es wird nichts übernommen.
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

    private readonly object _gate = new();
    private readonly Dictionary<Guid, Wait> _waits = [];

    /// <summary>
    /// Je Partie läuft die Bewertung nacheinander (Review #51): Eine Prüfung mit älterem Zustand darf die Wartezeit einer
    /// neueren nicht abbrechen. Die Wartezeit selbst läuft außerhalb dieser Sperre.
    /// </summary>
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _serial = new();

    /// <summary>Laufende Wartezeit für (Sitz, Zug) einer Partie.</summary>
    private sealed record Wait(int Seat, int Turn, CancellationTokenSource Cancel);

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
        ai.SubstitutionFailed += (gameId, seat, turn) => _ = Task.Run(() => FailedAsync(gameId, seat, turn));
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

    /// <summary>
    /// Beendet eine Vertretung für die nun wieder gehaltenen Sitze sofort (Anbinden, synchron vor der nächsten
    /// KI-Aktion) und teilt es allen mit.
    /// </summary>
    public async Task ReturnedAsync(Guid gameId, IEnumerable<int> seats)
    {
        foreach (var seat in seats)
        {
            if (_ai.EndSubstitute(gameId, seat, out var turn))
            {
                var version = (await _games.GetAsync(gameId).ConfigureAwait(false))?.State.Version ?? 0;
                await _broadcaster.SeatSubstitutedAsync(gameId, new SeatSubstitutedMessage(gameId, version, seat, turn, Active: false)).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Vertretung gescheitert: allen das Ende melden (kein falscher Hinweis „KI spielt“) und neu bewerten.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt.")]
    private async Task FailedAsync(Guid gameId, int seat, int turn)
    {
        try
        {
            LogSubstitutionFailed(_logger, gameId, seat, turn);
            var version = (await _games.GetAsync(gameId).ConfigureAwait(false))?.State.Version ?? 0;
            await _broadcaster.SeatSubstitutedAsync(gameId, new SeatSubstitutedMessage(gameId, version, seat, turn, Active: false)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, gameId);
        }

        Watch(gameId);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt, die Partie bleibt spielbar.")]
    private async Task CheckAsync(Guid gameId)
    {
        var stopping = _lifetime.ApplicationStopping;
        var serial = _serial.GetOrAdd(gameId, _ => new SemaphoreSlim(1, 1));
        Wait wait;
        int seat;
        int turn;
        try
        {
            await serial.WaitAsync(stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            var state = (await _games.GetAsync(gameId, stopping).ConfigureAwait(false))?.State;
            if (state is null || state.Phase == GamePhase.GameOver || state.Players[state.CurrentPlayer].Kind != SeatKind.Human)
            {
                CancelWait(gameId);
                return;
            }

            // GR-P-02: Pause beendet eine laufende Vertretung und bricht die Wartezeit ab; nach dem Weiter beginnt sie neu
            if (state.Pause is not null)
            {
                CancelWait(gameId);
                await ReturnedAsync(gameId, [state.CurrentPlayer]).ConfigureAwait(false);
                return;
            }

            seat = state.CurrentPlayer;
            turn = state.Turn;
            if (!Absent(gameId, seat))
            {
                CancelWait(gameId);
                await ReturnedAsync(gameId, [seat]).ConfigureAwait(false);
                return;
            }

            if (_ai.IsSubstituted(gameId, seat, turn))
            {
                CancelWait(gameId);
                return; // die KI spielt schon
            }

            lock (_gate)
            {
                if (_waits.TryGetValue(gameId, out var running) && running.Seat == seat && running.Turn == turn)
                {
                    return; // läuft schon für genau diesen Zug
                }

                running?.Cancel.Cancel(); // veraltete Wartezeit (anderer Sitz oder Zug) ersetzen
                running?.Cancel.Dispose();
                wait = new Wait(seat, turn, CancellationTokenSource.CreateLinkedTokenSource(stopping));
                _waits[gameId] = wait;
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            LogFailed(_logger, ex, gameId);
            return;
        }
        finally
        {
            serial.Release();
        }

        try
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(_options.Value.AbsentTurnSeconds), _clock, wait.Cancel.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return; // Rückkehr, Zugwechsel, neue Wartezeit oder Herunterfahren
            }

            lock (_gate)
            {
                if (!_waits.TryGetValue(gameId, out var current) || !ReferenceEquals(current, wait))
                {
                    return;
                }

                _waits.Remove(gameId);
                wait.Cancel.Dispose();
            }

            var now = (await _games.GetAsync(gameId, stopping).ConfigureAwait(false))?.State;
            if (now is null || now.Phase == GamePhase.GameOver || now.CurrentPlayer != seat || now.Turn != turn || now.Pause is not null)
            {
                Watch(gameId); // Lage hat sich geändert: neu bewerten statt aufzugeben (Review #51)
                return;
            }

            // Erst vormerken, dann erneut prüfen: Wer sich gerade anbindet, beendet die Vertretung (Review #51)
            _ai.MarkSubstitute(gameId, seat, turn);
            if (!Absent(gameId, seat))
            {
                await ReturnedAsync(gameId, [seat]).ConfigureAwait(false);
                return;
            }

            LogSubstituted(_logger, gameId, seat, turn);
            await _broadcaster.SeatSubstitutedAsync(gameId, new SeatSubstitutedMessage(gameId, now.Version, seat, turn)).ConfigureAwait(false);
            if (_ai.IsSubstituted(gameId, seat, turn))
            {
                _ai.Kick(gameId);
            }
            else
            {
                // Während der Meldung zurückgekehrt: richtigstellen
                await _broadcaster.SeatSubstitutedAsync(gameId, new SeatSubstitutedMessage(gameId, now.Version, seat, turn, Active: false)).ConfigureAwait(false);
            }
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

    private void CancelWait(Guid gameId)
    {
        lock (_gate)
        {
            if (_waits.Remove(gameId, out var wait))
            {
                wait.Cancel.Cancel();
                wait.Cancel.Dispose();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Partie {GameId}: Sitz {Seat} ist abwesend, die KI spielt Zug {Turn}")]
    private static partial void LogSubstituted(ILogger logger, Guid gameId, int seat, int turn);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Partie {GameId}: Vertretung von Sitz {Seat} in Zug {Turn} gescheitert, wird neu bewertet")]
    private static partial void LogSubstitutionFailed(ILogger logger, Guid gameId, int seat, int turn);

    [LoggerMessage(Level = LogLevel.Error, Message = "Abwesenheitsprüfung für Partie {GameId} fehlgeschlagen")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid gameId);
}
