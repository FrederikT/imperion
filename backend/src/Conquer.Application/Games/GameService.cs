using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Conquer.Engine.Actions;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;

namespace Conquer.Application.Games;

/// <summary>Persistenz von Partien (ADR-0004); umgesetzt im Server (EF Core/SQLite) und für Tests im Speicher.</summary>
public interface IGameRepository
{
    Task CreateAsync(Guid gameId, GameState state, ImmutableArray<SeatInfo> seats, CancellationToken cancellationToken);

    /// <summary>Speichert Folgezustand, Ereignisse und Idempotenzschlüssel in einer Transaktion.</summary>
    Task SaveAsync(Guid gameId, GameState state, IReadOnlyList<Conquer.Engine.Events.GameEvent> events, Guid actionId, CancellationToken cancellationToken);

    /// <summary>Lädt Zustand und Sitze einer Partie oder <c>null</c>.</summary>
    Task<(GameState State, ImmutableArray<SeatInfo> Seats)?> LoadAsync(Guid gameId, CancellationToken cancellationToken);

    /// <summary>
    /// NF-15: löscht beendete Partien, die zuletzt vor <paramref name="cutoff"/> geändert wurden, samt Sitzen, Ereignissen
    /// und Idempotenzschlüsseln. Liefert die gelöschten IDs.
    /// </summary>
    Task<IReadOnlyList<Guid>> DeleteFinishedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken);
}

/// <summary>Sitzwunsch beim Anlegen einer Partie.</summary>
public sealed record SeatRequest(string Name, SeatKind Kind, int ColorId, string? Dice = null, string? Pattern = null);

/// <summary>Neu angelegte Partie mit den Klartext-Tokens je Sitz (nur einmal an den Ersteller ausgegeben).</summary>
public sealed record CreatedGame(Guid GameId, ImmutableArray<string> Tokens);

/// <summary>
/// Verwaltung der Partien eines Servers (ARCHITECTURE §2.2): Anlegen (lokale Hotseat-Partie = gleicher Code-Pfad wie
/// online), Sitzungstokens, Autorisierung, Laden nach Neustart.
/// </summary>
public sealed class GameService
{
    public const int MaxNameLength = 15;

    /// <summary>Fehlercode für eine unbekannte Karten-ID (ADR-0009).</summary>
    public const string UnknownMap = "game.unknownMap";

    private readonly IGameRepository repository;
    private readonly Dictionary<string, MapDefinition> _maps;

    /// <summary>Dienst mit einer einzigen Karte (Tests).</summary>
    public GameService(MapDefinition map, IGameRepository repository, TimeProvider? clock = null)
        : this([map ?? throw new ArgumentNullException(nameof(map))], repository, clock)
    {
    }

    /// <summary>Dienst mit allen wählbaren Karten (ADR-0009); die erste ist der Standard.</summary>
    public GameService(IReadOnlyList<MapDefinition> maps, IGameRepository repository, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(maps);
        if (maps.Count == 0)
        {
            throw new ArgumentException("Mindestens eine Karte ist nötig.", nameof(maps));
        }

        this.repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _maps = maps.ToDictionary(m => m.Id, StringComparer.Ordinal);
        Map = maps[0];
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Anzeigename des neutralen Sitzes (GR-G-07).</summary>
    public const string NeutralName = "Neutral";

    private readonly ConcurrentDictionary<Guid, GameSession> _sessions = new();
    private readonly TimeProvider _clock;

    /// <summary>Anzahl der Sitzungen im Speicher (Diagnose, Tests).</summary>
    public int CachedSessions => _sessions.Count;

    /// <summary>
    /// Issue #19: entlässt Sitzungen, die länger als <paramref name="idle"/> nicht benutzt wurden und gerade nicht
    /// schreiben. Sie werden beim nächsten Zugriff aus der Persistenz geladen. Liefert die Anzahl.
    /// </summary>
    public int EvictIdle(TimeSpan idle)
    {
        var cutoff = _clock.GetUtcNow() - idle;
        var evicted = 0;
        foreach (var (id, session) in _sessions)
        {
            // Erst unter der Sitzungssperre als verdrängt markieren (schreibt dann nie wieder), dann entfernen. Nicht
            // verwerfen (Dispose): ein Aufrufer könnte die Referenz noch halten und erhält dann staleVersion (Review #31).
            if (session.LastUsed < cutoff && session.TryMarkEvicted())
            {
                _sessions.TryRemove(new KeyValuePair<Guid, GameSession>(id, session));
                evicted++;
            }
        }

        return evicted;
    }

    /// <summary>Entfernt eine (gelöschte) Partie aus dem Speicher.</summary>
    public void Forget(Guid gameId) => _sessions.TryRemove(gameId, out _);

    /// <summary>Standardkarte (ohne Kartenwahl).</summary>
    public MapDefinition Map { get; }

    /// <summary>Ob eine Karte mit dieser ID wählbar ist.</summary>
    public bool HasMap(string? mapId) => mapId is not null && _maps.ContainsKey(mapId);

    /// <summary>
    /// Legt eine Partie an. Ohne <paramref name="seed"/> wird ein kryptografisch zufälliger Seed gewählt. Mit
    /// <paramref name="tokenHashes"/> (Online-Lobby, ADR-0006) behalten menschliche Sitze die Hashes der Tokens, die ihre
    /// Clients schon halten; für sie wird kein neues Token ausgegeben.
    /// </summary>
    public async Task<Conquer.Engine.EngineResult<CreatedGame>> CreateGameAsync(
        IReadOnlyList<SeatRequest> seats, RuleSet? rules = null, ulong? seed = null, IReadOnlyList<string>? tokenHashes = null,
        string? mapId = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(seats);

        var map = Map;
        if (mapId is not null && !_maps.TryGetValue(mapId, out map))
        {
            return Conquer.Engine.EngineResult<CreatedGame>.Failure(UnknownMap, $"Unbekannte Karte '{mapId}'.");
        }

        if (seats.Any(s => s is null || string.IsNullOrWhiteSpace(s.Name) || s.Name.Trim().Length > MaxNameLength))
        {
            return Conquer.Engine.EngineResult<CreatedGame>.Failure("game.invalidName", $"Namen sind Pflicht und höchstens {MaxNameLength} Zeichen lang (F-06).");
        }

        if (seats.Any(s => !DiceStyle.IsValid(s.Dice)))
        {
            return Conquer.Engine.EngineResult<CreatedGame>.Failure(DiceStyle.Invalid, "Unbekannter Würfelstil.");
        }

        if (seats.Any(s => !MapPattern.IsValid(s.Pattern)))
        {
            return Conquer.Engine.EngineResult<CreatedGame>.Failure(MapPattern.Invalid, "Unbekanntes Muster.");
        }

        // ADR-0006: ein eigener Token-Hash je Mensch (Mitgliedstoken der Lobby), keine doppelten
        if (tokenHashes is not null && !ValidTokenHashes(seats, tokenHashes))
        {
            return Conquer.Engine.EngineResult<CreatedGame>.Failure("game.invalidTokens", "Für jeden menschlichen Sitz ist ein eigener Token-Hash nötig.");
        }

        // E-20: mindestens ein Mensch; reine KI-Partien gibt es nicht (niemand würde sie bedienen)
        if (!seats.Any(s => s.Kind == SeatKind.Human))
        {
            return Conquer.Engine.EngineResult<CreatedGame>.Failure("game.noHuman", "Mindestens ein Sitz muss ein Mensch sein.");
        }

        var setup = GameSetup.Create(map, [.. seats.Select(s => new SeatDefinition(s.Kind, s.ColorId))], rules ?? RuleSet.Classic,
            seed ?? BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)));
        if (!setup.IsSuccess)
        {
            return Conquer.Engine.EngineResult<CreatedGame>.Failure(setup.Error!.Code, setup.Error.Message);
        }

        // KI-Sitze spielt der Server (E-17): Sie bekommen kein ausgegebenes Token. Gespeichert wird der Hash eines
        // nie herausgegebenen Tokens, damit niemand mit ihnen eine Sicht (Hand, Mission) erhält (Review #33).
        var tokens = seats.Select(s => s.Kind == SeatKind.Ai || tokenHashes is not null ? string.Empty : NewToken()).ToImmutableArray();
        var seatInfos = seats.Select((s, i) => new SeatInfo(i, s.Name.Trim(), s.Kind, s.ColorId,
            s.Kind == SeatKind.Ai ? HashToken(NewToken()) : tokenHashes?[i] ?? HashToken(tokens[i]), s.Dice, s.Pattern)).ToImmutableArray();

        // GR-G-07: Die Engine legt bei neutraler Armee einen zusätzlichen Sitz an; er bekommt einen Namen, aber nie ein Token.
        seatInfos = seatInfos.AddRange(setup.Value.State.Players.Skip(seats.Count)
            .Select(p => new SeatInfo(p.Id, NeutralName, p.Kind, p.ColorId, HashToken(NewToken()))));
        var gameId = Guid.NewGuid();
        await repository.CreateAsync(gameId, setup.Value.State, seatInfos, cancellationToken).ConfigureAwait(false);
        _sessions[gameId] = new GameSession(gameId, map, setup.Value.State, seatInfos, repository) { LastUsed = _clock.GetUtcNow() };
        return Conquer.Engine.EngineResult<CreatedGame>.Success(new CreatedGame(gameId, tokens));
    }

    private static bool ValidTokenHashes(IReadOnlyList<SeatRequest> seats, IReadOnlyList<string> hashes)
    {
        if (hashes.Count != seats.Count)
        {
            return false;
        }

        var human = seats.Select((s, i) => (s, i)).Where(x => x.s.Kind == SeatKind.Human).Select(x => hashes[x.i]).ToList();
        return human.All(h => !string.IsNullOrEmpty(h)) && human.Distinct(StringComparer.Ordinal).Count() == human.Count;
    }

    /// <summary>Sitzung aus dem Speicher oder aus der Persistenz (Wiederaufnahme nach Neustart).</summary>
    public async Task<GameSession?> GetAsync(Guid gameId, CancellationToken cancellationToken = default)
    {
        if (_sessions.TryGetValue(gameId, out var session) && !session.Evicted)
        {
            if (!session.Faulted)
            {
                session.LastUsed = _clock.GetUtcNow();
                return session;
            }

            // Nach einem Persistenzfehler neu aus der Datenbank laden (Speicher und Datenbank stimmen dann überein).
            // Nicht verwerfen: ein Aufrufer könnte die Sitzung noch halten (Sperre freigeben muss möglich bleiben, Review #31).
            _sessions.TryRemove(new KeyValuePair<Guid, GameSession>(gameId, session));
        }

        var loaded = await repository.LoadAsync(gameId, cancellationToken).ConfigureAwait(false);
        if (loaded is not { } l)
        {
            return null;
        }

        // Die Partie behält ihre Karte (GameState.MapId); fehlt sie im Server, lässt sie sich nicht fortsetzen.
        if (!_maps.TryGetValue(l.State.MapId, out var map))
        {
            throw new InvalidOperationException($"Partie {gameId} nutzt die unbekannte Karte '{l.State.MapId}'.");
        }

        var restored = new GameSession(gameId, map, l.State, l.Seats, repository) { LastUsed = _clock.GetUtcNow() };
        var winner = _sessions.GetOrAdd(gameId, restored);
        if (winner.Evicted || winner.Faulted)
        {
            // Zwischen Markieren und Entfernen gefunden: durch die frisch geladene Sitzung ersetzen (Review #31)
            winner = _sessions.TryUpdate(gameId, restored, winner) ? restored : _sessions.GetOrAdd(gameId, restored);
        }

        if (!ReferenceEquals(winner, restored))
        {
            restored.Dispose(); // nie herausgegeben, daher gefahrlos
        }

        return winner;
    }

    /// <summary>Sitze, deren Token in <paramref name="tokens"/> enthalten ist.</summary>
    public static ImmutableArray<int> AuthorizedSeats(GameSession session, IEnumerable<string> tokens)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(tokens);
        var hashes = tokens.Where(t => !string.IsNullOrEmpty(t)).Select(HashToken).ToHashSet(StringComparer.Ordinal);
        return [.. session.Seats.Where(s => hashes.Contains(s.TokenHash)).Select(s => s.Seat)];
    }

    /// <summary>Reicht eine Aktion für einen Sitz ein, sofern das Token ihn berechtigt (MULTIPLAYER §1).</summary>
    public static Task<SubmitResult> SubmitAsync(GameSession session, IEnumerable<string> tokens, int seat, Guid actionId, long expectedVersion,
        GameAction action, AcceptedCallback? onAccepted = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!AuthorizedSeats(session, tokens).Contains(seat))
        {
            return Task.FromResult(SubmitResult.Fail(session.State.Version, SessionErrors.NotAuthorized, $"Kein Token für Sitz {seat}."));
        }

        // E-17: KI-Sitze spielt nur der Server; Clients dürfen für sie keine Aktionen senden
        return seat >= 0 && seat < session.State.Players.Length && session.State.Players[seat].Kind == SeatKind.Ai
            ? Task.FromResult(SubmitResult.Fail(session.State.Version, SessionErrors.AiSeat, $"Sitz {seat} wird von der KI gespielt."))
            : session.SubmitAsync(seat, actionId, expectedVersion, action, onAccepted, cancellationToken);
    }

    /// <summary>Sitzungstoken: 256 Bit aus dem CSPRNG (nie über die Spiel-Zufallsquelle), Base64url.</summary>
    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Gespeichert wird nur der SHA-256 des Tokens.</summary>
    public static string HashToken(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}

/// <summary>Speicher-Implementierung für Tests und Entwicklung.</summary>
public sealed class InMemoryGameRepository : IGameRepository
{
    private readonly ConcurrentDictionary<Guid, (string Snapshot, ImmutableArray<SeatInfo> Seats, DateTimeOffset UpdatedAt, bool Finished)> _games = new();

    public int SaveCount { get; private set; }

    /// <summary>Uhr für Zeitstempel (Tests setzen eine eigene).</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    public Task CreateAsync(Guid gameId, GameState state, ImmutableArray<SeatInfo> seats, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        _games[gameId] = (Protocol.GameJson.SerializeSnapshot(state), seats, Clock.GetUtcNow(), state.Phase == GamePhase.GameOver);
        return Task.CompletedTask;
    }

    public Task SaveAsync(Guid gameId, GameState state, IReadOnlyList<Conquer.Engine.Events.GameEvent> events, Guid actionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        _games[gameId] = (Protocol.GameJson.SerializeSnapshot(state), _games[gameId].Seats, Clock.GetUtcNow(), state.Phase == GamePhase.GameOver);
        SaveCount++;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Guid>> DeleteFinishedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        var ids = _games.Where(g => g.Value.Finished && g.Value.UpdatedAt < cutoff).Select(g => g.Key).ToList();
        foreach (var id in ids)
        {
            _games.TryRemove(id, out _);
        }

        return Task.FromResult<IReadOnlyList<Guid>>(ids);
    }

    public Task<(GameState State, ImmutableArray<SeatInfo> Seats)?> LoadAsync(Guid gameId, CancellationToken cancellationToken) =>
        Task.FromResult<(GameState, ImmutableArray<SeatInfo>)?>(
            _games.TryGetValue(gameId, out var g) ? (Protocol.GameJson.DeserializeSnapshot(g.Snapshot), g.Seats) : null);
}
