using System.Collections.Immutable;
using Conquer.Engine;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.State;

namespace Conquer.Application.Games;

/// <summary>Sitz einer Partie: Anzeigename und Hash des Sitzungstokens (MULTIPLAYER §1).</summary>
public sealed record SeatInfo(int Seat, string Name, SeatKind Kind, int ColorId, string TokenHash);

/// <summary>Ergebnis einer eingereichten Aktion (ADR-0002).</summary>
public sealed record SubmitResult(bool Accepted, long Version, string? ErrorCode, string? Message, ImmutableArray<GameEvent> Events)
{
    public static SubmitResult Ok(long version, ImmutableArray<GameEvent> events) => new(true, version, null, null, events);

    public static SubmitResult Fail(long version, string code, string message) => new(false, version, code, message, []);
}

/// <summary>Stabile Fehlercodes der Sitzung (zusätzlich zu den Engine-Codes <c>action.*</c>).</summary>
public static class SessionErrors
{
    public const string StaleVersion = "session.staleVersion";
    public const string UnknownSeat = "session.unknownSeat";
    public const string NotAuthorized = "session.notAuthorized";
    public const string InvalidAction = "session.invalidAction";
    public const string UnknownGame = "session.unknownGame";
}

/// <summary>
/// Eine laufende Partie (ARCHITECTURE §2.2): serialisiert Aktionen (ein Schreiber), prüft Version und
/// Idempotenzschlüssel (ADR-0002) und persistiert jede angenommene Aktion vor der Rückmeldung.
/// </summary>
public sealed class GameSession : IDisposable
{
    /// <summary>Wie viele Idempotenzschlüssel je Partie aufbewahrt werden (ADR-0002).</summary>
    public const int ProcessedActionCapacity = 256;

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<Guid, SubmitResult> _processed = [];
    private readonly Queue<Guid> _processedOrder = new();
    private readonly IGameRepository _repository;

    public GameSession(Guid id, MapDefinition map, GameState state, ImmutableArray<SeatInfo> seats, IGameRepository repository)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(repository);
        if (seats.Length != state.Players.Length)
        {
            throw new ArgumentException("Anzahl der Sitze passt nicht zum Spielzustand.", nameof(seats));
        }

        Id = id;
        Map = map;
        State = state;
        Seats = seats;
        _repository = repository;
    }

    public Guid Id { get; }

    public MapDefinition Map { get; }

    public ImmutableArray<SeatInfo> Seats { get; }

    /// <summary>Aktueller Zustand (nur lesen; Änderungen ausschließlich über <see cref="SubmitAsync"/>).</summary>
    public GameState State { get; private set; }

    public IReadOnlyList<string> Names => [.. Seats.Select(s => s.Name)];

    public async Task<SubmitResult> SubmitAsync(int seat, Guid actionId, long expectedVersion, GameAction action, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // ADR-0002: bereits verarbeitete Aktion → gespeichertes Ergebnis, keine erneute Anwendung
            if (_processed.TryGetValue(actionId, out var previous))
            {
                return previous;
            }

            SubmitResult result;
            if (seat < 0 || seat >= Seats.Length)
            {
                result = SubmitResult.Fail(State.Version, SessionErrors.UnknownSeat, $"Unbekannter Sitz {seat}.");
            }
            else if (expectedVersion != State.Version)
            {
                result = SubmitResult.Fail(State.Version, SessionErrors.StaleVersion,
                    $"Erwartete Version {expectedVersion}, aktuell {State.Version}.");
            }
            else
            {
                var applied = GameRules.Apply(Map, State, seat, action);
                if (applied.IsSuccess)
                {
                    var next = applied.Value;
                    await _repository.SaveAsync(Id, next.State, next.Events, actionId, cancellationToken).ConfigureAwait(false);
                    State = next.State;
                    result = SubmitResult.Ok(next.State.Version, next.Events);
                }
                else
                {
                    result = SubmitResult.Fail(State.Version, applied.Error!.Code, applied.Error.Message);
                }
            }

            Remember(actionId, result);
            return result;
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose() => _lock.Dispose();

    private void Remember(Guid actionId, SubmitResult result)
    {
        _processed[actionId] = result;
        _processedOrder.Enqueue(actionId);
        while (_processedOrder.Count > ProcessedActionCapacity)
        {
            _processed.Remove(_processedOrder.Dequeue());
        }
    }
}
