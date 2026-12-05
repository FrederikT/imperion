using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Text.Json;
using Conquer.Application.Games;
using Conquer.Application.Protocol;
using Conquer.Application.Views;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Conquer.Server.Hubs;

/// <summary>Serveroptionen (Abschnitt <c>Conquer</c> der Konfiguration).</summary>
public sealed class ConquerOptions
{
    /// <summary>Erlaubt einen festen Seed beim Anlegen (nur Entwicklung/E2E-Tests, nie produktiv).</summary>
    public bool AllowFixedSeed { get; set; }

    /// <summary>E-18: Pause vor jeder KI-Aktion, damit Menschen die Züge verfolgen können (Tests: 0).</summary>
    [System.ComponentModel.DataAnnotations.Range(0, 5000)]
    public int AiActionDelayMs { get; set; } = 400;

    /// <summary>
    /// E-53: zusätzliche Pause vor KI-Aktionen im Angriff und beim Nachrücken, damit Mitspielende jeden Wurf als 3D-Würfel
    /// sehen (Tests: 0).
    /// </summary>
    [System.ComponentModel.DataAnnotations.Range(0, 10000)]
    public int AiBattleDelayMs { get; set; } = 2600;

    /// <summary>E-54: zusätzliche Pause vor KI-Setzaktionen (Startaufstellung, Verstärken), damit man sieht, wohin die KI setzt (Tests: 0).</summary>
    [System.ComponentModel.DataAnnotations.Range(0, 10000)]
    public int AiPlaceDelayMs { get; set; } = 600;

    /// <summary>Schutzgrenze: höchstens so viele KI-Aktionen je Durchlauf (verhindert Endlosschleifen, Review #32).</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 1_000_000)]
    public int AiMaxActionsPerRun { get; set; } = 20_000;

    /// <summary>Issue #19: neue Partien je IP-Adresse und Minute.</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 100_000)]
    public int CreateGamesPerMinute { get; set; } = 10;

    /// <summary>ROADMAP 11.4: neue Hub-Verbindungen je Adresse (IPv6: /64) und Minute, mit und ohne Aushandlung.</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 100_000)]
    public int ConnectionsPerMinute { get; set; } = 60;

    /// <summary>Issue #19: Hub-Aufrufe je Verbindung und Sekunde (kurzer Stoß bis zum Doppelten erlaubt).</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 100_000)]
    public int CallsPerSecond { get; set; } = 20;

    /// <summary>Issue #19: Sitzungen ohne Zugriff so lange im Speicher halten.</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 10_080)]
    public int SessionIdleMinutes { get; set; } = 30;

    /// <summary>NF-15: beendete Partien samt Ereignissen so lange aufbewahren.</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 3650)]
    public int FinishedGameRetentionDays { get; set; } = 30;

    /// <summary>ROADMAP M4: offene Lobbys ohne Änderung nach so vielen Stunden entfernen (verwaist).</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 720)]
    public int LobbyIdleHours { get; set; } = 24;

    /// <summary>F-10: Chatnachrichten je Absender in 10 Sekunden.</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 1000)]
    public int ChatMessagesPer10Seconds { get; set; } = 5;

    /// <summary>Gestartete Lobbys (nur noch zum Neuladen) nach so vielen Minuten entfernen (Review #47).</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 1440)]
    public int StartedLobbyMinutes { get; set; } = 60;

    /// <summary>Beitrittsversuche je IP-Adresse und Minute (Codes nicht durchprobieren, Review #47).</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 100_000)]
    public int JoinLobbiesPerMinute { get; set; } = 60;

    /// <summary>GR-A-08 (E-28): Sekunden, bis eine offene Verteidigerwahl automatisch mit dem Maximum entschieden wird.</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 3600)]
    public int DefenseTimeoutSeconds { get; set; } = 30;

    /// <summary>F-55: Sekunden, bis die KI den Zug eines abwesenden Menschen übernimmt (0 = aus).</summary>
    [System.ComponentModel.DataAnnotations.Range(0, 3600)]
    public int AbsentTurnSeconds { get; set; } = 90;

    /// <summary>Abstand der Wartungsdurchläufe.</summary>
    [System.ComponentModel.DataAnnotations.Range(1, 1440)]
    public int MaintenanceIntervalMinutes { get; set; } = 60;
}

public sealed record SeatRequestDto(string Name, SeatKind Kind, int ColorId, string? Dice = null, string? Pattern = null);

/// <summary>
/// Im Setup wählbare Regeloptionen (E-12, E-21, E-3): Siegbedingung, Kartenwerte, Joker, neutrale Armee bei 2 Spielern,
/// Bewegungsregel.
/// Alle übrigen Optionen bleiben beim Classic-Standard, bis sie implementiert sind.
/// </summary>
public sealed record GameOptionsDto(
    VictoryRule Victory = VictoryRule.Missions,
    CardValueRule CardValues = CardValueRule.Escalating,
    JokerRule Jokers = JokerRule.None,
    TwoPlayerRule TwoPlayer = TwoPlayerRule.NoNeutral,
    FortifyRule Fortify = FortifyRule.ConnectedOnce,
    int InitialPlacementPerTurn = 1,
    string Map = "classic")
{
    public RuleSet ToRuleSet() => RuleSet.Classic with
    {
        Victory = Victory,
        CardValues = CardValues,
        Jokers = Jokers,
        TwoPlayer = TwoPlayer,
        Fortify = Fortify,
        InitialPlacementPerTurn = InitialPlacementPerTurn, // E-46
        DefenderDice = DefenderDiceRule.Manual, // E-50: auch am gemeinsamen Gerät wählt der Verteidiger (GR-A-08)
    };
}

public sealed record CreateGameRequest(ImmutableArray<SeatRequestDto> Seats, ulong? Seed = null, GameOptionsDto? Options = null);

public sealed record CreateGameResponse(bool Ok, Guid GameId, ImmutableArray<string> Tokens, string? ErrorCode, string? Message);

public sealed record AttachResponse(bool Ok, ImmutableArray<int> Seats, PlayerView? View, string? ErrorCode);

public sealed record SubmitResponse(bool Accepted, long Version, string? ErrorCode, string? Message);

/// <summary>Nachricht an einen Client nach jeder Zustandsänderung (ADR-0002), je Empfänger gefiltert.</summary>
public sealed record StateChangedMessage(long Version, ImmutableArray<GameEvent> Events, PlayerView View);

/// <summary>
/// Nachricht an alle Verbindungen der Partie <paramref name="GameId"/>, wenn ein KI-Durchlauf abbricht und sie in Version
/// <paramref name="Version"/>
/// mit dem KI-Sitz <paramref name="Seat"/> am Zug steht (Issue #34). Das nächste Attach oder Neuladen versucht es erneut.
/// </summary>
public sealed record AiStalledMessage(Guid GameId, long Version, int Seat, string Reason);

/// <summary>Gründe in <see cref="AiStalledMessage.Reason"/>.</summary>
public static class AiStalledReasons
{
    /// <summary>Die KI-Aktion und die sichere Ersatzaktion wurden abgelehnt.</summary>
    public const string Rejected = "ai.rejected";

    /// <summary>Die Schutzgrenze <c>Conquer:AiMaxActionsPerRun</c> wurde erreicht.</summary>
    public const string Limit = "ai.limit";

    /// <summary>Die KI oder der Treiber hat eine Ausnahme geworfen.</summary>
    public const string Failed = "ai.failed";
}

/// <summary>Welche Verbindung welche Sitze einer Partie hält.</summary>
public sealed class ConnectionRegistry
{
    private readonly ConcurrentDictionary<string, (Guid GameId, ImmutableArray<string> Tokens, ImmutableArray<int> Seats)> _connections = new();

    public void Attach(string connectionId, Guid gameId, ImmutableArray<string> tokens, ImmutableArray<int> seats) =>
        _connections[connectionId] = (gameId, tokens, seats);

    public void Detach(string connectionId) => _connections.TryRemove(connectionId, out _);

    public (Guid GameId, ImmutableArray<string> Tokens, ImmutableArray<int> Seats)? Get(string connectionId) =>
        _connections.TryGetValue(connectionId, out var c) ? c : null;

    public IEnumerable<(string ConnectionId, ImmutableArray<int> Seats)> ForGame(Guid gameId) =>
        _connections.Where(kv => kv.Value.GameId == gameId).Select(kv => (kv.Key, kv.Value.Seats));
}

/// <summary>
/// SignalR-Hub (MULTIPLAYER §3, ADR-0002). Clients senden nur Absichten; der Server validiert über die Engine und
/// verteilt je Verbindung gefilterte Sichten. Hotseat: Hält eine Verbindung mehrere Sitze, sieht sie die Sicht des
/// aktiven Sitzes (MULTIPLAYER §5).
/// </summary>
internal sealed class GameHub(GameService games, ConnectionRegistry connections, GameBroadcaster broadcaster, AiDriver ai,
    ChatLimiter chat, TimeProvider clock, AbsenceWatcher absence, DefenseTimer defense, PauseCoordinator pause, TurnTimer turnTimer,
    IOptions<ConquerOptions> options) : Hub
{
    /// <summary>Push, wenn die KI den Zug eines abwesenden Menschen spielt (F-55).</summary>
    public const string SeatSubstituted = "SeatSubstituted";

    /// <summary>Chatnachricht an alle Verbindungen der Partie (F-10).</summary>
    public const string ChatMessage = "ChatMessage";
    public const string StateChanged = "StateChanged";

    /// <summary>Push: Restzeit des laufenden Zugs (GR-S-14, F-60).</summary>
    public const string TurnDeadline = "TurnDeadline";

    /// <summary>Push: offene Pause-Anfrage (GR-P-01, ADR-0008).</summary>
    public const string PauseRequested = "PauseRequested";

    /// <summary>Push: Pause-Anfrage beendet (gestartet, abgelehnt, verfallen, fehlgeschlagen).</summary>
    public const string PauseRequestEnded = "PauseRequestEnded";

    /// <summary>Push: Nachrichten an diese Verbindung gingen verloren; Snapshot neu laden (Issue #60).</summary>
    public const string Resync = "Resync";

    /// <summary>Push, wenn die KI nicht weiterkommt (Issue #34).</summary>
    public const string AiStalled = "AiStalled";

    /// <summary>Verbindungstest: liefert die übergebene Nachricht zurück.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "SignalR ruft nur Instanzmethoden des Hubs auf.")]
    public string Ping(string message) => message;

    public async Task<CreateGameResponse> CreateGame(CreateGameRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Seed is not null && !options.Value.AllowFixedSeed)
        {
            return new CreateGameResponse(false, Guid.Empty, [], "game.fixedSeedNotAllowed", "Fester Seed ist nur in Entwicklung erlaubt.");
        }

        var seats = request.Seats.IsDefault ? [] : request.Seats;
        var gameOptions = request.Options ?? new GameOptionsDto();
        var created = await games.CreateGameAsync([.. seats.Select(s => new SeatRequest(s.Name, s.Kind, s.ColorId, s.Dice, s.Pattern))],
            rules: gameOptions.ToRuleSet(), seed: request.Seed, mapId: gameOptions.Map ?? string.Empty, cancellationToken: Context.ConnectionAborted).ConfigureAwait(false);
        if (!created.IsSuccess)
        {
            return new CreateGameResponse(false, Guid.Empty, [], created.Error!.Code, created.Error.Message);
        }

        ai.Kick(created.Value.GameId); // beginnt ein KI-Sitz die Setzrunde, spielt er sofort (E-17)
        return new CreateGameResponse(true, created.Value.GameId, created.Value.Tokens, null, null);
    }

    /// <summary>Bindet die Verbindung an die Sitze, deren Tokens sie vorlegt (Reconnect: erneut aufrufen).</summary>
    public async Task<AttachResponse> Attach(Guid gameId, ImmutableArray<string> tokens)
    {
        var session = await games.GetAsync(gameId, Context.ConnectionAborted).ConfigureAwait(false);
        if (session is null)
        {
            return new AttachResponse(false, [], null, SessionErrors.UnknownGame);
        }

        var safeTokens = tokens.IsDefault ? [] : tokens;
        var seats = GameService.AuthorizedSeats(session, safeTokens);
        if (seats.IsEmpty)
        {
            return new AttachResponse(false, [], null, SessionErrors.NotAuthorized);
        }

        // Verteilt wird über die Registry je Verbindung (eigene Sicht), nicht über SignalR-Gruppen (ADR-0002, Nachtrag 7.7b).
        connections.Attach(Context.ConnectionId, gameId, safeTokens, seats);
        await absence.ReturnedAsync(gameId, seats).ConfigureAwait(false); // Rückkehr beendet eine Vertretung sofort (F-55)
        ai.Kick(gameId); // z. B. nach einem Neustart, wenn ein KI-Sitz am Zug war
        absence.Watch(gameId); // wer jetzt fehlt, wird erkannt
        defense.Watch(gameId); // nach einem Neustart beginnt das Zeitlimit einer offenen Verteidigung von vorn (E-28)
        turnTimer.Announce(gameId); // Zug-Timer (F-60): Restzeit an alle, nach einem Neustart beginnt er von vorn
        return new AttachResponse(true, seats, View(session, seats), null);
    }

    public async Task<PlayerView?> GetSnapshot(Guid gameId)
    {
        var (session, seats) = await Attached(gameId).ConfigureAwait(false);
        return session is null ? null : View(session, seats);
    }

    public async Task<SubmitResponse> SubmitAction(Guid gameId, int seat, Guid actionId, long expectedVersion, JsonElement action)
    {
        var (session, _) = await Attached(gameId).ConfigureAwait(false);
        if (session is null)
        {
            return new SubmitResponse(false, -1, SessionErrors.NotAuthorized, "Verbindung ist nicht an diese Partie gebunden.");
        }

        var parsed = GameJson.ParseAction(action, out var error);
        if (parsed is null)
        {
            return new SubmitResponse(false, session.State.Version, SessionErrors.InvalidAction, error);
        }

        var tokens = connections.Get(Context.ConnectionId)!.Value.Tokens;
        var result = await GameService.SubmitAsync(session, tokens, seat, actionId, expectedVersion, parsed,
            (accepted, state) => broadcaster.BroadcastAsync(session, accepted, state), Context.ConnectionAborted).ConfigureAwait(false);
        if (result.Accepted)
        {
            ai.Kick(gameId); // nach einem Zugende kann ein KI-Sitz an der Reihe sein (E-17)
        }

        return new SubmitResponse(result.Accepted, result.Version, result.ErrorCode, result.Message);
    }

    /// <summary>GR-P-01: Pause von <paramref name="minutes"/> (5, 15, 30, 60) beantragen.</summary>
    public async Task<PauseResponse> RequestPause(Guid gameId, int minutes)
    {
        var (session, seats) = await Attached(gameId).ConfigureAwait(false);
        return session is null
            ? new PauseResponse(false, SessionErrors.NotAuthorized)
            : await pause.RequestAsync(gameId, seats, minutes).ConfigureAwait(false);
    }

    /// <summary>GR-P-01: Pause-Anfrage annehmen oder ablehnen.</summary>
    public async Task<PauseResponse> AnswerPause(Guid gameId, Guid requestId, bool accept)
    {
        var (session, seats) = await Attached(gameId).ConfigureAwait(false);
        return session is null
            ? new PauseResponse(false, SessionErrors.NotAuthorized)
            : await pause.AnswerAsync(gameId, requestId, seats, accept).ConfigureAwait(false);
    }

    /// <summary>GR-P-04: „Weiter“ nach Ablauf der Pause.</summary>
    public async Task<PauseResponse> ResumeGame(Guid gameId)
    {
        var (session, seats) = await Attached(gameId).ConfigureAwait(false);
        return session is null
            ? new PauseResponse(false, SessionErrors.NotAuthorized)
            : await pause.ResumeAsync(gameId, seats).ConfigureAwait(false);
    }

    /// <summary>
    /// Chat in der Partie (F-10). Absender ist der eigene Sitz (online) bzw. der aktive Sitz (Hotseat, ein Gerät);
    /// ohne passenden Sitz wird abgelehnt. Kein Verlauf: Es erhalten nur die gerade verbundenen Geräte die Nachricht.
    /// </summary>
    public async Task<ChatResponse> SendChat(Guid gameId, string text)
    {
        var (session, seats) = await Attached(gameId).ConfigureAwait(false);
        var seat = session is null ? null : ViewerFor(session.State, seats);
        if (session is null || seat is null)
        {
            return new ChatResponse(false, SessionErrors.NotAuthorized);
        }

        var clean = Conquer.Application.Chat.ChatRules.Normalize(text);
        if (!clean.IsSuccess)
        {
            return new ChatResponse(false, clean.Error!.Code);
        }

        if (!chat.TryAcquire($"game:{gameId:N}:{seat}"))
        {
            return new ChatResponse(false, ChatLimiter.Limited);
        }

        var message = new Conquer.Application.Chat.ChatMessage("game", gameId, seat.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            session.Names[seat.Value], clean.Value, clock.GetUtcNow());
        var receivers = connections.ForGame(gameId).Select(c => c.ConnectionId).ToList();
        await Clients.Clients(receivers).SendAsync(ChatMessage, message, CancellationToken.None).ConfigureAwait(false);
        return new ChatResponse(true, null);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        var attached = connections.Get(Context.ConnectionId);
        connections.Detach(Context.ConnectionId);
        broadcaster.Forget(Context.ConnectionId); // Ausgangswarteschlange freigeben (Issue #60)
        if (attached is { } a)
        {
            absence.Watch(a.GameId); // wer am Zug ist und geht, wird nach der Wartezeit vertreten (F-55)
        }

        return base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Betrachter einer Verbindung: der aktive Sitz, falls gehalten (Hotseat); hält sie genau einen Sitz, dieser (online).
    /// Hält sie mehrere Sitze und ist keiner davon am Zug (z. B. eine KI zieht im Hotseat), gibt es die Zuschauersicht:
    /// Am geteilten Gerät darf keine Hand und keine Mission eines Menschen sichtbar sein, der gerade nicht dran ist
    /// (Review #35, MULTIPLAYER §5).
    /// </summary>
    internal static int? ViewerFor(GameState state, ImmutableArray<int> seats) =>
        seats.Contains(state.CurrentPlayer) ? state.CurrentPlayer : seats.Length == 1 ? seats[0] : null;

    private static PlayerView View(GameSession session, ImmutableArray<int> seats) =>
        ViewFactory.Create(session.Id, session.Map, session.State, session.Names, ViewerFor(session.State, seats), session.Dice, session.Patterns);

    private async Task<(GameSession? Session, ImmutableArray<int> Seats)> Attached(Guid gameId)
    {
        var attached = connections.Get(Context.ConnectionId);
        if (attached is not { } a || a.GameId != gameId)
        {
            return (null, []);
        }

        return (await games.GetAsync(gameId, Context.ConnectionAborted).ConfigureAwait(false), a.Seats);
    }
}
