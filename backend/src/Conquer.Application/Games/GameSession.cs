using System.Collections.Immutable;
using Conquer.Engine;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.State;

namespace Conquer.Application.Games;

/// <summary>Sitz einer Partie: Anzeigename und Hash des Sitzungstokens (MULTIPLAYER §1). Nie an Clients serialisieren.</summary>
public sealed record SeatInfo(int Seat, string Name, SeatKind Kind, int ColorId, string TokenHash, string? Dice = null, string? Pattern = null);

/// <summary>Ergebnis einer eingereichten Aktion (ADR-0002).</summary>
/// <param name="Events">
/// <b>Ungefilterte</b> Ereignisse der Engine (inklusive privater Kartenidentitäten). Dürfen die Anwendung nur über
/// <see cref="Views.ViewFactory.EventsFor"/> verlassen.
/// </param>
/// <param name="Replayed">Gespeichertes Ergebnis einer wiederholten <c>actionId</c>; wird nicht erneut verteilt.</param>
public sealed record SubmitResult(bool Accepted, long Version, string? ErrorCode, string? Message, ImmutableArray<GameEvent> Events, bool Replayed = false)
{
    public static SubmitResult Ok(long version, ImmutableArray<GameEvent> events) => new(true, version, null, null, events);

    public static SubmitResult Fail(long version, string code, string message) => new(false, version, code, message, []);
}

/// <summary>
/// Wird bei einer angenommenen Aktion <b>innerhalb</b> der Sitzungssperre mit genau dem Folgezustand aufgerufen.
/// So passen Version, Ereignisse und Sicht zusammen und Verteilungen erfolgen je Partie in Versionsreihenfolge (ADR-0002).
/// </summary>
public delegate Task AcceptedCallback(SubmitResult result, GameState state);

/// <summary>Stabile Fehlercodes der Sitzung (zusätzlich zu den Engine-Codes <c>action.*</c>).</summary>
public static class SessionErrors
{
    public const string StaleVersion = "session.staleVersion";
    public const string UnknownSeat = "session.unknownSeat";
    public const string NotAuthorized = "session.notAuthorized";
    public const string InvalidAction = "session.invalidAction";
    public const string UnknownGame = "session.unknownGame";
    public const string ActionIdReused = "session.actionIdReused";

    /// <summary>E-17: Aktion für einen KI-Sitz von einem Client.</summary>
    public const string AiSeat = "session.aiSeat";
}

/// <summary>
/// Eine laufende Partie (ARCHITECTURE §2.2): serialisiert Aktionen (ein Schreiber), prüft Version und
/// Idempotenzschlüssel (ADR-0002) und persistiert jede angenommene Aktion vor der Rückmeldung.
/// <para>
/// Idempotenz (ADR-0002, Nachtrag 7.7a): gemerkt werden nur <b>angenommene</b> Aktionen, gebunden an Sitz und Aktion.
/// Eine Ablehnung wird nicht gemerkt; nach einer Ablehnung schickt der Client eine neue <c>actionId</c> (eine Wiederholung
/// derselben wird erneut geprüft). Dieselbe <c>actionId</c> mit anderem Sitz oder anderer Aktion → <c>session.actionIdReused</c>.
/// </para>
/// <para>
/// Persistenzfehler: Der Zustand wird nur nach erfolgreichem Speichern übernommen. Speichern läuft ohne Abbruch durch den
/// Client. Wirft das Speichern, gilt die Sitzung als <see cref="Faulted"/> und wird vom <see cref="GameService"/> aus der
/// Persistenz neu geladen, damit Speicher und Datenbank nicht auseinanderlaufen.
/// </para>
/// </summary>
public sealed class GameSession : IDisposable
{
    /// <summary>Wie viele Idempotenzschlüssel je Partie aufbewahrt werden (ADR-0002).</summary>
    public const int ProcessedActionCapacity = 256;

    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<Guid, (int Seat, GameAction Action, SubmitResult Result)> _processed = [];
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

    /// <summary>Aktueller Zustand (nur lesen; enthält verdeckte Daten, Clients erhalten nur Sichten).</summary>
    public GameState State { get; private set; }

    /// <summary>Speichern ist fehlgeschlagen; die Sitzung darf nicht weiterverwendet werden.</summary>
    public bool Faulted { get; private set; }

    private long _lastUsedTicks;
    private volatile bool _evicted;

    /// <summary>
    /// Letzter Zugriff über den <see cref="GameService"/> (für die Verdrängung inaktiver Sitzungen, Issue #19). Als Ticks
    /// mit <see cref="Interlocked"/> gespeichert, damit Hub-Threads und Wartungsdienst keinen zerrissenen Wert sehen.
    /// </summary>
    public DateTimeOffset LastUsed
    {
        get => new(Interlocked.Read(ref _lastUsedTicks), TimeSpan.Zero);
        set => Interlocked.Exchange(ref _lastUsedTicks, value.UtcTicks);
    }

    /// <summary>
    /// Aus dem Speicher verdrängt (Issue #19). Eine verdrängte Sitzung schreibt nie wieder; Aufrufer, die sie noch halten,
    /// erhalten <c>session.staleVersion</c> und laden den Snapshot über eine neu geladene Sitzung nach (ADR-0002).
    /// </summary>
    public bool Evicted => _evicted;

    /// <summary>
    /// Markiert die Sitzung als verdrängt, aber nur, wenn gerade keine Aktion läuft (Sperre sofort verfügbar). Danach
    /// gibt es nie zwei schreibende Sitzungsobjekte für dieselbe Partie.
    /// </summary>
    public bool TryMarkEvicted()
    {
        if (Faulted || !_lock.Wait(0))
        {
            return false;
        }

        try
        {
            _evicted = true;
            return true;
        }
        finally
        {
            _lock.Release();
        }
    }

    public IReadOnlyList<string> Names => [.. Seats.Select(s => s.Name)];

    public IReadOnlyList<string?> Dice => [.. Seats.Select(s => s.Dice)];

    public IReadOnlyList<string?> Patterns => [.. Seats.Select(s => s.Pattern)];

    public async Task<SubmitResult> SubmitAsync(int seat, Guid actionId, long expectedVersion, GameAction action,
        AcceptedCallback? onAccepted = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        // Abbruch nur beim Warten auf die Sperre; danach wird die Aktion vollständig verarbeitet.
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(Faulted, this);
            if (_evicted)
            {
                return SubmitResult.Fail(State.Version, SessionErrors.StaleVersion, "Sitzung wurde neu geladen; bitte den Spielstand neu abrufen.");
            }

            if (_processed.TryGetValue(actionId, out var previous))
            {
                return previous.Seat == seat && Equals(previous.Action, action)
                    ? previous.Result with { Replayed = true }
                    : SubmitResult.Fail(State.Version, SessionErrors.ActionIdReused, "Diese actionId wurde bereits für eine andere Aktion verwendet.");
            }

            if (seat < 0 || seat >= Seats.Length)
            {
                return SubmitResult.Fail(State.Version, SessionErrors.UnknownSeat, $"Unbekannter Sitz {seat}.");
            }

            if (expectedVersion != State.Version)
            {
                return SubmitResult.Fail(State.Version, SessionErrors.StaleVersion, $"Erwartete Version {expectedVersion}, aktuell {State.Version}.");
            }

            var applied = GameRules.Apply(Map, State, seat, action);
            if (!applied.IsSuccess)
            {
                return SubmitResult.Fail(State.Version, applied.Error!.Code, applied.Error.Message);
            }

            var result = await CommitAsync(applied.Value, actionId, onAccepted).ConfigureAwait(false);
            Remember(actionId, seat, action, result);
            return result;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Systemaktion des Servers (ADR-0007), z. B. Zwangszugende eines hängenden KI-Sitzes. Nur angewendet, wenn die Partie
    /// noch in <paramref name="expectedVersion"/> steht; sonst <c>session.staleVersion</c> und keine Wirkung.
    /// </summary>
    public async Task<SubmitResult> SubmitSystemAsync(long expectedVersion, SystemAction action,
        AcceptedCallback? onAccepted = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(Faulted, this);
            if (_evicted || expectedVersion != State.Version)
            {
                return SubmitResult.Fail(State.Version, SessionErrors.StaleVersion, $"Erwartete Version {expectedVersion}, aktuell {State.Version}.");
            }

            var applied = GameRules.ApplySystem(Map, State, action);
            if (!applied.IsSuccess)
            {
                return SubmitResult.Fail(State.Version, applied.Error!.Code, applied.Error.Message);
            }

            // Eindeutige, nachvollziehbare ID im Ereignisprotokoll: Partie, Version und Art (ADR-0007)
            var actionId = SystemActionId(Id, State.Version, action);
            return await CommitAsync(applied.Value, actionId, onAccepted).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    private static Guid SystemActionId(Guid gameId, long version, SystemAction action) =>
        new(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(FormattableString.Invariant($"{gameId}/{version}/{action.GetType().Name}")))[..16]);

    /// <summary>Speichert den Folgezustand (unter der Sperre) und verteilt ihn.</summary>
    private async Task<SubmitResult> CommitAsync(ActionOutcome next, Guid actionId, AcceptedCallback? onAccepted)
    {
        try
        {
            await _repository.SaveAsync(Id, next.State, next.Events, actionId, CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            Faulted = true;
            throw;
        }

        State = next.State;
        var result = SubmitResult.Ok(next.State.Version, next.Events);
        if (onAccepted is not null)
        {
            // Fehler beim Verteilen ändern nichts am gespeicherten Ergebnis; der Aufrufer behandelt sie je Empfänger.
            await onAccepted(result, next.State).ConfigureAwait(false);
        }

        return result;
    }

    public void Dispose() => _lock.Dispose();

    private void Remember(Guid actionId, int seat, GameAction action, SubmitResult result)
    {
        _processed[actionId] = (seat, action, result);
        _processedOrder.Enqueue(actionId);
        while (_processedOrder.Count > ProcessedActionCapacity)
        {
            _processed.Remove(_processedOrder.Dequeue());
        }
    }
}
