using System.Collections.Concurrent;
using System.Security.Cryptography;
using Conquer.Application.Ai;
using Conquer.Application.Games;
using Conquer.Application.Views;
using Conquer.Engine.Actions;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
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
    /// <summary>KI je Entscheidung (Seed → Spieler); austauschbar für Tests.</summary>
    public Func<ulong, IAiPlayer> CreateAi { get; set; } = seed => new SimpleAi(seed);

    private readonly ConcurrentDictionary<Guid, Task> _running = new();

    /// <summary>F-55: Menschensitz, für den die KI in genau diesem Zug spielt (Abwesenheit).</summary>
    private readonly ConcurrentDictionary<Guid, (int Seat, int Turn)> _substitutes = new();

    /// <summary>
    /// Vertretung gescheitert (KI kam nicht weiter): Partie, Sitz, Zug. Die Abwesenheitsprüfung meldet das Ende und bewertet
    /// neu (Review #51).
    /// </summary>
    public event Action<Guid, int, int>? SubstitutionFailed;

    /// <summary>
    /// Merkt vor, dass die KI den Zug <paramref name="turn"/> für den abwesenden Sitz spielt (F-55); gestartet wird mit
    /// <see cref="Kick"/>, nachdem die Abwesenheit erneut bestätigt ist.
    /// </summary>
    public void MarkSubstitute(Guid gameId, int seat, int turn) => _substitutes[gameId] = (seat, turn);

    /// <summary>Beendet die Vertretung (der Mensch ist zurück); der laufende Durchlauf stoppt vor der nächsten Aktion.</summary>
    public bool EndSubstitute(Guid gameId, int seat, out int turn)
    {
        turn = -1;
        if (_substitutes.TryGetValue(gameId, out var s) && s.Seat == seat
            && _substitutes.TryRemove(new KeyValuePair<Guid, (int, int)>(gameId, s)))
        {
            turn = s.Turn;
            return true;
        }

        return false;
    }

    public bool IsSubstituted(Guid gameId, int seat, int turn) =>
        _substitutes.TryGetValue(gameId, out var s) && s.Seat == seat && s.Turn == turn;

    /// <summary>Wie ein Durchlauf endete; alles außer <see cref="Normal"/> und <see cref="Stopped"/> hält die Partie an.</summary>
    private enum RunEnd
    {
        /// <summary>Mensch am Zug, Spielende oder Partie unbekannt.</summary>
        Normal,

        /// <summary>Der Server fährt herunter.</summary>
        Stopped,

        /// <summary>KI-Aktion und Ersatzaktion abgelehnt.</summary>
        Rejected,

        /// <summary>Schutzgrenze <c>Conquer:AiMaxActionsPerRun</c> erreicht.</summary>
        Limit,

        /// <summary>Ausnahme in KI oder Treiber.</summary>
        Failed,
    }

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
            var end = RunEnd.Stopped;
            try
            {
                end = await RunAsync(gameId, lifetime.ApplicationStopping).ConfigureAwait(false);
            }
            finally
            {
                _running.TryRemove(gameId, out _);
                started.SetResult();
            }

            if (lifetime.ApplicationStopping.IsCancellationRequested || end == RunEnd.Stopped)
            {
                return;
            }

            // Nur nach einem normalen Ende (Mensch am Zug): Zwischen Prüfung und Entfernen kann ein Mensch gehandelt
            // haben. Nach Fehler, Ablehnung oder Schutzgrenze nicht neu starten, sonst entstünde eine Endlosschleife
            // (Review #33); das nächste Attach oder die nächste Aktion stößt wieder an. Die Clients erfahren, dass die
            // Partie steht (Issue #34).
            // Vertretung eines Menschen gescheitert: kein „KI hängt“ für einen Menschensitz, sondern Ende melden und neu
            // bewerten. Nur wenn der vertretene Sitz beim Abbruch am Zug war; sonst (KI-Sitz in Zug 0) wie bisher melden.
            if (end != RunEnd.Normal && await SubstitutedSeatToMoveAsync(gameId).ConfigureAwait(false) is { } failed
                && _substitutes.TryRemove(new KeyValuePair<Guid, (int, int)>(gameId, failed)))
            {
                SubstitutionFailed?.Invoke(gameId, failed.Seat, failed.Turn);
                return;
            }

            if (end == RunEnd.Normal)
            {
                if (await AiToMoveAsync(gameId).ConfigureAwait(false))
                {
                    Kick(gameId);
                }
            }
            else if (await ForceEndTurnAsync(gameId, end).ConfigureAwait(false))
            {
                // GR-S-11: Zug des hängenden KI-Sitzes beendet; der Nächste (ggf. wieder eine KI) ist dran. Endet sicher:
                // jeder Sitz gibt beim 4. Zwangszugende in Folge auf (GR-S-12), mindestens ein Mensch bleibt (E-20).
                Kick(gameId);
            }
            else
            {
                await NotifyStalledAsync(gameId, end).ConfigureAwait(false);
            }
        });
    }

    /// <summary>
    /// Wartet auf einen laufenden Durchlauf (Tests). Die Meldung <see cref="GameHub.AiStalled"/> kann danach noch unterwegs
    /// sein, sie wird erst nach dem Ende des Durchlaufs versandt.
    /// </summary>
    public Task WhenIdleAsync(Guid gameId) => _running.TryGetValue(gameId, out var task) ? task : Task.CompletedTask;

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt statt verloren zu gehen.")]
    private async Task<bool> AiToMoveAsync(Guid gameId)
    {
        try
        {
            var session = await games.GetAsync(gameId).ConfigureAwait(false);
            return session is not null && IsDriven(gameId, session.State);
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, gameId);
            return false;
        }
    }

    /// <summary>Die Vertretung, deren Sitz gerade am Zug ist, oder <c>null</c>.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt.")]
    private async Task<(int Seat, int Turn)?> SubstitutedSeatToMoveAsync(Guid gameId)
    {
        try
        {
            var state = (await games.GetAsync(gameId).ConfigureAwait(false))?.State;
            return state is not null && _substitutes.TryGetValue(gameId, out var s) && s.Seat == state.CurrentPlayer && s.Turn == state.Turn
                ? s
                : null;
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, gameId);
            return null;
        }
    }

    /// <summary>
    /// GR-S-11 (E-25, ADR-0007): Beendet den Zug des hängenden KI-Sitzes per Systemaktion. <c>false</c>, wenn kein KI-Sitz
    /// am Zug ist oder die Systemaktion scheitert; dann bleibt nur die Meldung <see cref="GameHub.AiStalled"/>.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt und als AiStalled gemeldet.")]
    private async Task<bool> ForceEndTurnAsync(Guid gameId, RunEnd end)
    {
        try
        {
            var session = await games.GetAsync(gameId).ConfigureAwait(false);
            if (session is null || session.State.Phase == GamePhase.GameOver
                || session.State.Players[session.State.CurrentPlayer].Kind != SeatKind.Ai)
            {
                return false;
            }

            var seat = session.State.CurrentPlayer;
            var result = await session.SubmitSystemAsync(session.State.Version, new ForceEndTurn(),
                (accepted, next) => broadcaster.BroadcastAsync(session, accepted, next)).ConfigureAwait(false);
            if (result.Accepted)
            {
                LogForced(logger, gameId, seat, end.ToString());
            }

            return result.Accepted;
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, gameId);
            return false;
        }
    }

    /// <summary>Meldet allen Verbindungen der Partie, dass die KI am Zug ist, aber nicht weiterkommt (Issue #34).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt statt verloren zu gehen.")]
    private async Task NotifyStalledAsync(Guid gameId, RunEnd end)
    {
        try
        {
            var session = await games.GetAsync(gameId).ConfigureAwait(false);
            if (session is null || !IsDriven(gameId, session.State))
            {
                return; // z. B. Schutzgrenze genau beim Zugwechsel zu einem Menschen: nichts hängt
            }

            var reason = end switch
            {
                RunEnd.Rejected => AiStalledReasons.Rejected,
                RunEnd.Limit => AiStalledReasons.Limit,
                _ => AiStalledReasons.Failed,
            };
            await broadcaster.AiStalledAsync(gameId, new AiStalledMessage(gameId, session.State.Version, session.State.CurrentPlayer, reason)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, gameId);
        }
    }

    /// <summary>Ob der Treiber spielt: ein KI-Sitz ist am Zug oder ein abwesender Mensch in seinem übernommenen Zug (F-55).</summary>
    private bool IsDriven(Guid gameId, GameState state)
    {
        // GR-A-08: Während der Verteidigerwahl handelt nur der Verteidiger (oder das Zeitlimit), nie die KI des Angreifers.
        // GR-P-02: Während einer Pause zieht keine KI (sonst Ablehnung → falsches Zwangszugende).
        if (state.Phase is GamePhase.GameOver or GamePhase.AwaitDefense || state.Pause is not null)
        {
            return false;
        }

        if (state.Players[state.CurrentPlayer].Kind == SeatKind.Ai)
        {
            return true;
        }

        if (_substitutes.TryGetValue(gameId, out var s))
        {
            if (s.Turn == state.Turn)
            {
                // In der Startaufstellung (Zug 0) wechseln die Sitze ohne neuen Zug: Die Vertretung gilt für jede Setzrunde
                // des abwesenden Sitzes, bis er zurückkehrt (Review #51)
                return s.Seat == state.CurrentPlayer;
            }

            _substitutes.TryRemove(new KeyValuePair<Guid, (int, int)>(gameId, s)); // übernommener Zug ist vorbei
        }

        return false;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Ein Fehler im KI-Durchlauf darf den Server nicht beenden; er wird geloggt, die Partie bleibt beim nächsten Anstoß spielbar.")]
    /// <summary>Spielt KI-Züge, bis ein Mensch am Zug ist, die Partie endet oder die KI nicht weiterkommt.</summary>
    private async Task<RunEnd> RunAsync(Guid gameId, CancellationToken stopping)
    {
        var o = options.Value;
        try
        {
            for (var i = 0; i < o.AiMaxActionsPerRun; i++)
            {
                var session = await games.GetAsync(gameId, stopping).ConfigureAwait(false);
                if (session is null || !IsDriven(gameId, session.State))
                {
                    return RunEnd.Normal;
                }

                // E-53: im Kampf länger, damit der letzte Wurf zu Ende rollt, bevor der nächste kommt
                var delay = o.AiActionDelayMs + session.State.Phase switch
                {
                    GamePhase.Attack or GamePhase.Occupy => o.AiBattleDelayMs,
                    GamePhase.InitialPlacement or GamePhase.Reinforce => o.AiPlaceDelayMs, // E-54
                    _ => 0,
                };
                if (delay > 0)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(delay), clock, stopping).ConfigureAwait(false);

                    // Während der Pause kann ein vertretener Mensch zurückgekehrt sein (Review #51)
                    if (!IsDriven(gameId, session.State))
                    {
                        return RunEnd.Normal;
                    }
                }

                var state = session.State;
                var seat = state.CurrentPlayer;
                var view = ViewFactory.Create(session.Id, session.Map, state, session.Names, seat, session.Dice, session.Patterns);
                var action = CreateAi(Seed(gameId, seat, state.Version)).NextAction(session.Map, view);
                var result = await Submit(session, seat, state.Version, action, stopping).ConfigureAwait(false);
                if (!result.Accepted && result.ErrorCode != SessionErrors.StaleVersion)
                {
                    // Abgelehnte KI-Aktion: einmal die sichere Ersatzaktion der Phase versuchen (von der Engine geprüft),
                    // damit die Partie nicht an einem KI-Fehler hängen bleibt (Review #33).
                    LogRejected(logger, gameId, seat, result.ErrorCode ?? "?");
                    var fallback = FallbackAction(session.Map, state);
                    if (fallback is null || !(await Submit(session, seat, state.Version, fallback, stopping).ConfigureAwait(false)).Accepted)
                    {
                        return RunEnd.Rejected;
                    }
                }
            }

            LogLimit(logger, gameId, o.AiMaxActionsPerRun);
            return RunEnd.Limit;
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // Server fährt herunter; nach dem Neustart stößt das nächste Attach die KI wieder an.
            return RunEnd.Stopped;
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, gameId);
            return RunEnd.Failed;
        }
    }

    private Task<SubmitResult> Submit(GameSession session, int seat, long version, Conquer.Engine.Actions.GameAction action, CancellationToken stopping) =>
        session.SubmitAsync(seat, Guid.NewGuid(), version, action, (accepted, next) => broadcaster.BroadcastAsync(session, accepted, next), stopping);

    /// <summary>
    /// Sichere Ersatzaktion je Phase (Review #33): Phase beenden, mit Minimum nachrücken, bei Tauschpflicht den ersten
    /// gültigen Satz tauschen (ab 5 Karten gibt es immer einen), sonst das Kontingent auf das erste eigene Land setzen.
    /// </summary>
    internal static Conquer.Engine.Actions.GameAction? FallbackAction(MapDefinition map, GameState state)
    {
        // GR-V-03/GR-K-05: ab dieser Handgröße muss vor dem Setzen getauscht werden
        const int MandatoryTradeHandSize = 5;
        var me = state.CurrentPlayer;
        var hand = state.Hands[me];
        var first = state.Territories.FirstOrDefault(t => t.Value.Owner == me).Key;
        var placing = state.Phase is GamePhase.InitialPlacement or GamePhase.Reinforce or GamePhase.ForcedTrade;
        var tradeNeeded = state.Phase is GamePhase.Reinforce or GamePhase.ForcedTrade
                          && (hand.Length >= MandatoryTradeHandSize || state.PlacementQuota == 0);

        if (tradeNeeded)
        {
            return FirstSet(map, hand) is { } set ? new Conquer.Engine.Actions.TradeCards(set[0], set[1], set[2]) : null;
        }

        return state.Phase switch
        {
            GamePhase.Attack => new Conquer.Engine.Actions.EndAttack(),
            GamePhase.Fortify => new Conquer.Engine.Actions.EndTurn(),
            GamePhase.Occupy when state.Occupation is { } o => new Conquer.Engine.Actions.Occupy(o.MinArmies),
            _ when placing && first is not null && state.PlacementQuota > 0 => new Conquer.Engine.Actions.PlaceArmies(first, state.PlacementQuota),
            _ => null,
        };
    }

    private static string[]? FirstSet(MapDefinition map, IReadOnlyList<string> hand)
    {
        for (var a = 0; a < hand.Count; a++)
        {
            for (var b = a + 1; b < hand.Count; b++)
            {
                for (var c = b + 1; c < hand.Count; c++)
                {
                    if (CardSets.IsValid([CardDeck.SymbolOf(map, hand[a]), CardDeck.SymbolOf(map, hand[b]), CardDeck.SymbolOf(map, hand[c])]))
                    {
                        return [hand[a], hand[b], hand[c]];
                    }
                }
            }
        }

        return null;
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "KI-Sitz {Seat} in Partie {GameId} hängt ({Reason}); Zug zwangsweise beendet")]
    private static partial void LogForced(ILogger logger, Guid gameId, int seat, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "KI-Aktion in Partie {GameId} für Sitz {Seat} abgelehnt: {ErrorCode}")]
    private static partial void LogRejected(ILogger logger, Guid gameId, int seat, string errorCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "KI-Durchlauf in Partie {GameId} nach {Limit} Aktionen beendet (Schutzgrenze)")]
    private static partial void LogLimit(ILogger logger, Guid gameId, int limit);

    [LoggerMessage(Level = LogLevel.Error, Message = "KI-Durchlauf in Partie {GameId} fehlgeschlagen")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid gameId);
}
