using System.Collections.Immutable;
using Conquer.Application.Games;
using Conquer.Engine.Actions;
using Conquer.Engine.State;

namespace Conquer.Server.Hubs;

/// <summary>Antwort auf Pause-Anfragen (GR-P, ADR-0008).</summary>
public sealed record PauseResponse(bool Ok, string? ErrorCode);

/// <summary>
/// Push <see cref="GameHub.PauseRequested"/>: offene Anfrage mit noch fehlenden Zusagen (<paramref name="Pending"/>).
/// </summary>
public sealed record PauseRequestedMessage(Guid GameId, Guid RequestId, int Seat, int Minutes, DateTimeOffset ExpiresAt, ImmutableArray<int> Pending);

/// <summary>Push <see cref="GameHub.PauseRequestEnded"/>: <c>started</c>, <c>rejected</c>, <c>expired</c> oder <c>failed</c>.</summary>
public sealed record PauseRequestEndedMessage(Guid GameId, Guid RequestId, string Reason);

/// <summary>Fehlercodes der Pause (Hub).</summary>
public static class PauseErrors
{
    public const string InvalidDuration = "pause.invalidDuration";
    public const string RequestPending = "pause.requestPending";
    public const string NoRequest = "pause.noRequest";
    public const string Cooldown = "pause.cooldown";
    public const string Hotseat = "pause.hotseat";
    public const string NotVoter = "pause.notVoter";
}

/// <summary>
/// Anfrage und Zustimmung zur Pause (GR-P-01, E-32, ADR-0008). Die Zustimmung lebt nur im Speicher: Sie ist kurzlebig
/// (30 s), ein Neustart verwirft eine offene Anfrage. Erst mit allen Zusagen reicht der Server <see cref="PauseGame"/> ein;
/// „Weiter“ nach Ablauf ist <see cref="ResumeGame"/> mit der Serverzeit. Ein Zeitgeber beendet die Pause nie (E-32).
/// </summary>
internal sealed partial class PauseCoordinator(
    GameService games,
    ConnectionRegistry connections,
    GameBroadcaster broadcaster,
    AiDriver ai,
    TimeProvider clock,
    IHostApplicationLifetime lifetime,
    ILogger<PauseCoordinator> logger)
{
    /// <summary>GR-P-01: wählbare Dauern in Minuten.</summary>
    public static readonly ImmutableArray<int> Durations = [5, 15, 30, 60];

    public static readonly TimeSpan RequestLifetime = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(5);

    /// <summary>Wiederholungen, wenn zwischen Lesen und Einreichen eine andere Aktion die Version erhöht hat.</summary>
    private const int StaleRetries = 3;

    private sealed record Request(Guid Id, int Seat, int Minutes, DateTimeOffset ExpiresAt, ImmutableHashSet<int> Needed, ImmutableHashSet<int> Accepted);

    private readonly object _gate = new();
    private readonly Dictionary<Guid, Request> _requests = [];
    private readonly Dictionary<(Guid GameId, int Seat), DateTimeOffset> _cooldowns = [];

    /// <summary>Offene Anfragen (Tests warten darauf statt auf feste Zeiten).</summary>
    internal int OpenRequests
    {
        get
        {
            lock (_gate)
            {
                return _requests.Count;
            }
        }
    }

    public async Task<PauseResponse> RequestAsync(Guid gameId, ImmutableArray<int> connectionSeats, int minutes)
    {
        if (!Durations.Contains(minutes))
        {
            return new PauseResponse(false, PauseErrors.InvalidDuration);
        }

        var (state, seat, error) = await VoterAsync(gameId, connectionSeats).ConfigureAwait(false);
        if (error is not null)
        {
            return new PauseResponse(false, error);
        }

        if (state!.Pause is not null)
        {
            return new PauseResponse(false, Conquer.Engine.ActionErrors.AlreadyPaused);
        }

        var now = clock.GetUtcNow();
        Request request;
        lock (_gate)
        {
            if (_requests.ContainsKey(gameId))
            {
                return new PauseResponse(false, PauseErrors.RequestPending);
            }

            // Abgelaufene Sperren entfernen, damit der Speicher nicht wächst (Review #72)
            foreach (var key in _cooldowns.Where(kv => kv.Value <= now).Select(kv => kv.Key).ToList())
            {
                _cooldowns.Remove(key);
            }

            if (_cooldowns.TryGetValue((gameId, seat), out var until) && now < until)
            {
                return new PauseResponse(false, PauseErrors.Cooldown);
            }

            // GR-P-01: alle beim Antrag verbundenen aktiven Menschen; der Antragsteller stimmt zu. Hotseat-Geräte (mehr als
            // ein Menschensitz) können nicht abstimmen (GR-P-06) und zählen nicht mit (Review #72).
            var needed = connections.ForGame(gameId)
                .Where(c => c.Seats.Count(s => s >= 0 && s < state.Players.Length && state.Players[s].Kind == SeatKind.Human) == 1)
                .SelectMany(c => c.Seats)
                .Where(s => IsVoter(state, s))
                .Append(seat)
                .ToImmutableHashSet();
            request = new Request(Guid.NewGuid(), seat, minutes, now + RequestLifetime, needed, [seat]);
            _requests[gameId] = request;
        }

        if (request.Needed.IsSubsetOf(request.Accepted))
        {
            return await StartAsync(gameId, request).ConfigureAwait(false);
        }

        // Verfall zuerst planen: Scheitert der Push, bleibt keine Anfrage ohne Ablauf hängen (Review #72)
        _ = Task.Run(() => ExpireAsync(gameId, request.Id));
        await PushRequestedAsync(gameId, request).ConfigureAwait(false);
        return new PauseResponse(true, null);
    }

    public async Task<PauseResponse> AnswerAsync(Guid gameId, Guid requestId, ImmutableArray<int> connectionSeats, bool accept)
    {
        var (_, seat, error) = await VoterAsync(gameId, connectionSeats).ConfigureAwait(false);
        if (error is not null)
        {
            return new PauseResponse(false, error);
        }

        Request request;
        lock (_gate)
        {
            if (!_requests.TryGetValue(gameId, out var open) || open.Id != requestId || !open.Needed.Contains(seat))
            {
                return new PauseResponse(false, PauseErrors.NoRequest);
            }

            if (!accept)
            {
                _requests.Remove(gameId);
                _cooldowns[(gameId, open.Seat)] = clock.GetUtcNow() + Cooldown;
                request = open;
            }
            else
            {
                request = open with { Accepted = open.Accepted.Add(seat) };
                _requests[gameId] = request;
            }
        }

        if (!accept)
        {
            await PushEndedAsync(gameId, request.Id, "rejected").ConfigureAwait(false);
            return new PauseResponse(true, null);
        }

        if (request.Needed.IsSubsetOf(request.Accepted))
        {
            return await StartAsync(gameId, request).ConfigureAwait(false);
        }

        await PushRequestedAsync(gameId, request).ConfigureAwait(false);
        return new PauseResponse(true, null);
    }

    /// <summary>GR-P-04: „Weiter“ nach Ablauf durch einen aktiven Menschen.</summary>
    public async Task<PauseResponse> ResumeAsync(Guid gameId, ImmutableArray<int> connectionSeats)
    {
        var (_, _, error) = await VoterAsync(gameId, connectionSeats).ConfigureAwait(false);
        if (error is not null)
        {
            return new PauseResponse(false, error);
        }

        var result = await SubmitSystemAsync(gameId, () => new ResumeGame(clock.GetUtcNow())).ConfigureAwait(false);
        if (result.Accepted)
        {
            ai.Kick(gameId); // ein KI-Sitz am Zug spielt weiter; Abwesenheit und Verteidigung starten über den Broadcast neu
        }

        return new PauseResponse(result.Accepted, result.ErrorCode);
    }

    private async Task<PauseResponse> StartAsync(Guid gameId, Request request)
    {
        lock (_gate)
        {
            if (!_requests.TryGetValue(gameId, out var open) || open.Id != request.Id)
            {
                return new PauseResponse(false, PauseErrors.NoRequest);
            }

            _requests.Remove(gameId);
        }

        var result = await SubmitSystemAsync(gameId, () => new PauseGame(clock.GetUtcNow().AddMinutes(request.Minutes), request.Seat)).ConfigureAwait(false);
        await PushEndedAsync(gameId, request.Id, result.Accepted ? "started" : "failed").ConfigureAwait(false);
        if (result.Accepted)
        {
            LogPaused(logger, gameId, request.Minutes);
        }

        return new PauseResponse(result.Accepted, result.ErrorCode);
    }

    private async Task<SubmitResult> SubmitSystemAsync(Guid gameId, Func<SystemAction> action)
    {
        SubmitResult result = SubmitResult.Fail(-1, SessionErrors.UnknownGame, "Partie unbekannt.");
        for (var i = 0; i < StaleRetries; i++)
        {
            var session = await games.GetAsync(gameId).ConfigureAwait(false);
            if (session is null)
            {
                return result;
            }

            result = await session.SubmitSystemAsync(session.State.Version, action(),
                (accepted, next) => broadcaster.BroadcastAsync(session, accepted, next)).ConfigureAwait(false);
            if (result.ErrorCode != SessionErrors.StaleVersion)
            {
                return result;
            }
        }

        return result;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Läuft in einem nicht beobachteten Task; Fehler werden geloggt.")]
    private async Task ExpireAsync(Guid gameId, Guid requestId)
    {
        try
        {
            await Task.Delay(RequestLifetime, clock, lifetime.ApplicationStopping).ConfigureAwait(false);
            lock (_gate)
            {
                if (!_requests.TryGetValue(gameId, out var open) || open.Id != requestId)
                {
                    return;
                }

                _requests.Remove(gameId);
            }

            await PushEndedAsync(gameId, requestId, "expired").ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Server fährt herunter
        }
        catch (Exception ex)
        {
            LogFailed(logger, ex, gameId);
        }
    }

    /// <summary>
    /// Sitz der Verbindung, der beantragen und abstimmen darf (GR-P-01). Hält die Verbindung mehr als einen Menschensitz,
    /// ist es ein Hotseat-Gerät: dort gibt es keine Pause (GR-P-06).
    /// </summary>
    private async Task<(GameState? State, int Seat, string? Error)> VoterAsync(Guid gameId, ImmutableArray<int> connectionSeats)
    {
        var state = (await games.GetAsync(gameId).ConfigureAwait(false))?.State;
        if (state is null)
        {
            return (null, -1, SessionErrors.UnknownGame);
        }

        if (state.Phase == GamePhase.GameOver)
        {
            return (state, -1, Conquer.Engine.ActionErrors.GameOver);
        }

        var humans = connectionSeats.Where(s => s >= 0 && s < state.Players.Length && state.Players[s].Kind == SeatKind.Human).ToList();
        if (humans.Count > 1)
        {
            return (state, -1, PauseErrors.Hotseat);
        }

        return humans.Count == 1 && IsVoter(state, humans[0]) ? (state, humans[0], null) : (state, -1, PauseErrors.NotVoter);
    }

    private static bool IsVoter(GameState state, int seat) =>
        seat >= 0 && seat < state.Players.Length && state.Players[seat] is { Kind: SeatKind.Human, Eliminated: false, Resigned: false };

    private Task PushRequestedAsync(Guid gameId, Request request) =>
        broadcaster.SendAsync(gameId, GameHub.PauseRequested, new PauseRequestedMessage(gameId, request.Id, request.Seat, request.Minutes, request.ExpiresAt,
            [.. request.Needed.Except(request.Accepted).Order()]));

    private Task PushEndedAsync(Guid gameId, Guid requestId, string reason) =>
        broadcaster.SendAsync(gameId, GameHub.PauseRequestEnded, new PauseRequestEndedMessage(gameId, requestId, reason));

    [LoggerMessage(Level = LogLevel.Information, Message = "Partie {GameId} für {Minutes} Minuten pausiert")]
    private static partial void LogPaused(ILogger logger, Guid gameId, int minutes);

    [LoggerMessage(Level = LogLevel.Error, Message = "Pause-Anfrage für Partie {GameId} fehlgeschlagen")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid gameId);
}
