using System.Collections.Immutable;
using System.Security.Cryptography;
using Conquer.Application.Games;
using Conquer.Engine;
using Conquer.Engine.Rules;
using Conquer.Engine.State;

namespace Conquer.Application.Lobbies;

/// <summary>Regeloptionen einer Lobby (wie im Setup, E-12, E-21).</summary>
public sealed record LobbyOptions(
    VictoryRule Victory = VictoryRule.Missions,
    CardValueRule CardValues = CardValueRule.Escalating,
    JokerRule Jokers = JokerRule.None,
    TwoPlayerRule TwoPlayer = TwoPlayerRule.NoNeutral,
    FortifyRule Fortify = FortifyRule.ConnectedOnce,
    int InitialPlacementPerTurn = 1,
    int TurnTimeLimitMinutes = 0,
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
        DefenderDice = DefenderDiceRule.Manual, // E-28: online wählt der Verteidiger immer selbst (GR-A-08)
        TurnTimeLimitMinutes = TurnTimeLimitMinutes, // F-60, E-33: Zug-Timer nur online
    };
}

/// <summary>
/// Sitz einer Lobby, wie ihn alle Mitglieder sehen (ohne Token). <paramref name="Id"/> ist eine stabile, nicht geheime
/// Kennung: Der Index verschiebt sich, wenn ein Sitz geht; an der Kennung erkennt ein Client seinen eigenen Sitz.
/// </summary>
public sealed record LobbySeatView(int Index, string Id, string Name, SeatKind Kind, int ColorId, bool Ready, bool Leader, string? Dice = null, string? Pattern = null);

/// <summary>
/// Öffentliche Sicht einer Lobby. <paramref name="Version"/> steigt mit jeder Änderung (Clients verwerfen ältere Stände,
/// die Verteilung kann sich überholen); <paramref name="GameId"/> ist gesetzt, sobald die Partie gestartet ist.
/// </summary>
public sealed record LobbyView(Guid Id, string Code, bool Public, LobbyOptions Options, ImmutableArray<LobbySeatView> Seats, Guid? GameId,
    long Version);

/// <summary>Ergebnis von <see cref="LobbyService.Leave"/>: neue Sicht (<c>null</c> = aufgelöst) und die Kennung des gegangenen Sitzes.</summary>
public sealed record LobbyLeft(LobbyView? Lobby, string SeatId);

/// <summary>Eintrag der Liste offener Lobbys (F-04).</summary>
public sealed record LobbySummary(Guid Id, string Code, string Leader, int Seats, LobbyOptions Options);

/// <summary>Ergebnis für ein Mitglied: Sicht, eigener Sitz und (nur beim Anlegen/Beitreten) das geheime Token.</summary>
public sealed record LobbyMembership(LobbyView Lobby, int Seat, string? Token);

/// <summary>Fehlercodes der Lobby (Protokoll).</summary>
public static class LobbyErrors
{
    public const string NotFound = "lobby.notFound";
    public const string Full = "lobby.full";
    public const string Started = "lobby.started";
    public const string InvalidName = "lobby.invalidName";
    public const string ColorTaken = "lobby.colorTaken";
    public const string InvalidColor = "lobby.invalidColor";
    public const string NotMember = "lobby.notMember";
    public const string NotLeader = "lobby.notLeader";
    public const string TooFew = "lobby.tooFew";
    public const string NotReady = "lobby.notReady";
    public const string UnknownSeat = "lobby.unknownSeat";
    public const string TooMany = "lobby.tooMany";
    public const string InvalidOptions = "lobby.invalidOptions";
}

/// <summary>
/// Lobbys für Online-Partien (MULTIPLAYER §2, ADR-0006): im Speicher, nicht persistent. Beitritt per Einladungscode oder
/// aus der Liste offener Lobbys, Farbwahl atomar, Leiter mit Sonderrechten, Start erst wenn alle Menschen bereit sind.
/// Jedes Mitglied erhält ein geheimes Token (gespeichert wird nur der Hash); beim Start wird es zum Sitzungstoken seines
/// Sitzes in der Partie, der Client bindet sich danach ohne weiteren Austausch an die Partie.
/// </summary>
public sealed class LobbyService(GameService games, TimeProvider? clock = null)
{
    public const int MaxSeats = 6;

    /// <summary>Höchstzahl gleichzeitiger offener Lobbys je Server (Missbrauchsschutz).</summary>
    public const int MaxLobbies = 500;

    /// <summary>
    /// Höchstzahl gestarteter Lobbys im Speicher; darüber fallen die ältesten weg (sie dienen nur dem Neuladen). Gestartete
    /// zählen nicht gegen <see cref="MaxLobbies"/>, damit niemand durch Anlegen und Starten alle Plätze sperrt (Review #47).
    /// </summary>
    public const int MaxStartedLobbies = 2000;

    /// <summary>Höchstzahl offener (nicht gestarteter) Lobbys je Anleger-Adresse (Review #47: kein Auffüllen aller Plätze).</summary>
    public const int MaxOpenLobbiesPerOwner = 5;

    /// <summary>Zeichen des Einladungscodes ohne verwechselbare (0/O, 1/I/L).</summary>
    public const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    public const int CodeLength = 6;

    private static readonly int[] Colors = [1, 2, 3, 4, 5, 6];

    private readonly object _gate = new();
    private readonly Dictionary<Guid, Lobby> _lobbies = [];
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <summary>Anzahl der Lobbys im Speicher (Diagnose, Tests).</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _lobbies.Count;
            }
        }
    }

    /// <param name="owner">Kennung des Anlegers für die Grenze je Adresse (Server: IP-Adresse); <c>null</c> = ohne Grenze.</param>
    public EngineResult<LobbyMembership> Create(string name, int colorId, bool isPublic, LobbyOptions? options = null, string? owner = null)
    {
        if (!ValidName(name))
        {
            return Fail(LobbyErrors.InvalidName, $"Namen sind Pflicht und höchstens {GameService.MaxNameLength} Zeichen lang (F-06).");
        }

        if (!Colors.Contains(colorId))
        {
            return Fail(LobbyErrors.InvalidColor, "Unbekannte Farbe.");
        }

        if (!ValidOptions(options ?? new LobbyOptions()))
        {
            return Fail(LobbyErrors.InvalidOptions, "Unbekannte Regeloption.");
        }

        lock (_gate)
        {
            if (_lobbies.Values.Count(l => l.GameId is null) >= MaxLobbies
                || (owner is not null && _lobbies.Values.Count(l => l.Owner == owner && l.GameId is null) >= MaxOpenLobbiesPerOwner))
            {
                return Fail(LobbyErrors.TooMany, "Zu viele offene Lobbys, bitte später erneut versuchen.");
            }

            var token = GameService.NewToken();
            var lobby = new Lobby(Guid.NewGuid(), NewCode(), isPublic, options ?? new LobbyOptions(), _clock.GetUtcNow()) { Owner = owner };
            lobby.Seats.Add(new Seat(name.Trim(), SeatKind.Human, colorId, GameService.HashToken(token)) { Ready = true });
            lobby.LeaderHash = lobby.Seats[0].TokenHash;
            _lobbies[lobby.Id] = lobby;
            return EngineResult<LobbyMembership>.Success(new LobbyMembership(View(lobby), 0, token));
        }
    }

    /// <summary>Beitritt per Einladungscode (Groß-/Kleinschreibung egal); die erste freie Farbe wird vergeben.</summary>
    public EngineResult<LobbyMembership> Join(string code, string name)
    {
        if (!ValidName(name))
        {
            return Fail(LobbyErrors.InvalidName, $"Namen sind Pflicht und höchstens {GameService.MaxNameLength} Zeichen lang (F-06).");
        }

        lock (_gate)
        {
            var lobby = _lobbies.Values.FirstOrDefault(l => string.Equals(l.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (lobby is null)
            {
                return Fail(LobbyErrors.NotFound, "Keine Lobby mit diesem Code.");
            }

            // Auch während des Starts nicht: Der Sitz fehlte sonst in der Partie (Review #47)
            if (lobby.GameId is not null || lobby.Starting)
            {
                return Fail(LobbyErrors.Started, "Die Partie hat schon begonnen.");
            }

            if (lobby.Seats.Count >= MaxSeats)
            {
                return Fail(LobbyErrors.Full, "Die Lobby ist voll.");
            }

            var token = GameService.NewToken();
            lobby.Seats.Add(new Seat(name.Trim(), SeatKind.Human, FreeColor(lobby), GameService.HashToken(token)));
            Touch(lobby);
            return EngineResult<LobbyMembership>.Success(new LobbyMembership(View(lobby), lobby.Seats.Count - 1, token));
        }
    }

    /// <summary>Sicht und eigener Sitz für ein vorhandenes Token (z. B. nach dem Neuladen).</summary>
    public EngineResult<LobbyMembership> Member(Guid lobbyId, string token) =>
        WithMember(lobbyId, token, (lobby, seat) => Ok(lobby, seat), mutates: false);

    /// <summary>Offene, öffentliche Lobbys, die noch Platz haben (F-04).</summary>
    public ImmutableArray<LobbySummary> ListOpen()
    {
        lock (_gate)
        {
            return [.. _lobbies.Values
                .Where(l => l.Public && l.GameId is null && l.Seats.Count < MaxSeats)
                .OrderBy(l => l.CreatedAt)
                .Select(l => new LobbySummary(l.Id, l.Code, Leader(l).Name, l.Seats.Count, l.Options))];
        }
    }

    public EngineResult<LobbyMembership> SetReady(Guid lobbyId, string token, bool ready) =>
        WithMember(lobbyId, token, (lobby, seat) =>
        {
            lobby.Seats[seat].Ready = ready || IsLeader(lobby, seat);
            return Ok(lobby, seat);
        });

    /// <summary>Farbwahl atomar (MULTIPLAYER §2): eine Farbe gehört höchstens einem Sitz.</summary>
    public EngineResult<LobbyMembership> SetColor(Guid lobbyId, string token, int colorId) =>
        WithMember(lobbyId, token, (lobby, seat) =>
        {
            if (!Colors.Contains(colorId))
            {
                return Fail(LobbyErrors.InvalidColor, "Unbekannte Farbe.");
            }

            if (lobby.Seats.Where((_, i) => i != seat).Any(s => s.ColorId == colorId))
            {
                return Fail(LobbyErrors.ColorTaken, "Die Farbe ist schon vergeben.");
            }

            lobby.Seats[seat].ColorId = colorId;
            return Ok(lobby, seat);
        });

    /// <summary>Eigener Würfelstil (F-67); <c>null</c> setzt ihn auf Spielerfarbe und Kartenmuster zurück.</summary>
    public EngineResult<LobbyMembership> SetDice(Guid lobbyId, string token, string? dice) =>
        WithMember(lobbyId, token, (lobby, seat) =>
        {
            if (!DiceStyle.IsValid(dice))
            {
                return Fail(DiceStyle.Invalid, "Unbekannter Würfelstil.");
            }

            lobby.Seats[seat].Dice = dice;
            return Ok(lobby, seat);
        });

    /// <summary>Eigenes Kartenmuster (F-70); <c>null</c> setzt es auf das Standardmuster des Sitzes zurück.</summary>
    public EngineResult<LobbyMembership> SetPattern(Guid lobbyId, string token, string? pattern) =>
        WithMember(lobbyId, token, (lobby, seat) =>
        {
            if (!MapPattern.IsValid(pattern))
            {
                return Fail(MapPattern.Invalid, "Unbekanntes Muster.");
            }

            lobby.Seats[seat].Pattern = pattern;
            return Ok(lobby, seat);
        });

    /// <summary>Nur der Leiter; jede Änderung nimmt die Bereitschaft der übrigen Menschen zurück.</summary>
    public EngineResult<LobbyMembership> SetOptions(Guid lobbyId, string token, LobbyOptions options) =>
        WithLeader(lobbyId, token, (lobby, seat) =>
        {
            if (!ValidOptions(options ?? new LobbyOptions()))
            {
                return Fail(LobbyErrors.InvalidOptions, "Unbekannte Regeloption.");
            }

            lobby.Options = options ?? new LobbyOptions();
            foreach (var s in lobby.Seats.Where((_, i) => i != seat && lobby.Seats[i].Kind == SeatKind.Human))
            {
                s.Ready = false;
            }

            return Ok(lobby, seat);
        });

    /// <summary>Nur der Leiter: fügt einen KI-Sitz mit der ersten freien Farbe hinzu (E-20).</summary>
    public EngineResult<LobbyMembership> AddAi(Guid lobbyId, string token) =>
        WithLeader(lobbyId, token, (lobby, seat) =>
        {
            if (lobby.Seats.Count >= MaxSeats)
            {
                return Fail(LobbyErrors.Full, "Die Lobby ist voll.");
            }

            // Kleinste freie Nummer (nach dem Entfernen von „KI 1“ entsteht kein zweites „KI 2“)
            var number = Enumerable.Range(1, MaxSeats).First(n => lobby.Seats.All(s => s.Name != $"KI {n}"));
            lobby.Seats.Add(new Seat($"KI {number}", SeatKind.Ai, FreeColor(lobby), string.Empty) { Ready = true });
            return Ok(lobby, seat);
        });

    /// <summary>
    /// Nur der Leiter, nur vor dem Start (F-08); den eigenen Sitz verlässt er über <see cref="Leave"/>. Der Sitz wird über
    /// seine stabile Kennung bestimmt, nicht über den Index (der verschiebt sich, wenn jemand geht, Review #47).
    /// </summary>
    public EngineResult<LobbyMembership> RemoveSeat(Guid lobbyId, string token, string seatId) =>
        WithLeader(lobbyId, token, (lobby, seat) =>
        {
            var index = lobby.Seats.FindIndex(s => s.Id == seatId);
            if (index < 0 || index == seat)
            {
                return Fail(LobbyErrors.UnknownSeat, "Diesen Sitz gibt es nicht.");
            }

            lobby.Seats.RemoveAt(index);
            return Ok(lobby, lobby.Seats.FindIndex(s => s.TokenHash == lobby.LeaderHash));
        });

    /// <summary>
    /// Verlassen vor dem Start (F-09). Geht der Leiter, übernimmt der nächste Mensch; ohne Menschen wird die Lobby
    /// aufgelöst. Liefert die neue Sicht oder <c>null</c>, wenn die Lobby nicht mehr besteht.
    /// </summary>
    public EngineResult<LobbyLeft> Leave(Guid lobbyId, string token)
    {
        lock (_gate)
        {
            if (!_lobbies.TryGetValue(lobbyId, out var lobby))
            {
                return EngineResult<LobbyLeft>.Failure(LobbyErrors.NotFound, "Lobby nicht gefunden.");
            }

            var seat = SeatOf(lobby, token);
            if (seat < 0)
            {
                return EngineResult<LobbyLeft>.Failure(LobbyErrors.NotMember, "Kein Mitglied dieser Lobby.");
            }

            // Auch während des Starts nicht: Die Partie hätte sonst einen Sitz, den niemand bedient (Review #47)
            if (lobby.GameId is not null || lobby.Starting)
            {
                return EngineResult<LobbyLeft>.Failure(LobbyErrors.Started, "Die Partie hat schon begonnen.");
            }

            var seatId = lobby.Seats[seat].Id;
            var wasLeader = IsLeader(lobby, seat);
            lobby.Seats.RemoveAt(seat);
            var next = lobby.Seats.FirstOrDefault(s => s.Kind == SeatKind.Human);
            if (next is null)
            {
                _lobbies.Remove(lobbyId);
                return EngineResult<LobbyLeft>.Success(new LobbyLeft(null, seatId));
            }

            if (wasLeader)
            {
                lobby.LeaderHash = next.TokenHash;
                next.Ready = true;
            }

            Touch(lobby);
            return EngineResult<LobbyLeft>.Success(new LobbyLeft(View(lobby), seatId));
        }
    }

    /// <summary>
    /// Start durch den Leiter (F-11): mindestens 2 Sitze, alle Menschen bereit. Die Partie bekommt die Sitze in
    /// Lobby-Reihenfolge; die Mitgliedstoken werden zu ihren Sitzungstoken. Das Anlegen hängt nicht an der Verbindung des
    /// Leiters (kein Abbruch-Token), und nach jedem Ausgang, auch einer Ausnahme, ist die Lobby wieder bedienbar.
    /// </summary>
    public async Task<EngineResult<LobbyView>> StartAsync(Guid lobbyId, string token, ulong? seed = null)
    {
        ImmutableArray<SeatRequest> requests;
        ImmutableArray<string> hashes;
        RuleSet rules;
        string mapId;
        lock (_gate)
        {
            if (!_lobbies.TryGetValue(lobbyId, out var lobby))
            {
                return EngineResult<LobbyView>.Failure(LobbyErrors.NotFound, "Lobby nicht gefunden.");
            }

            var seat = SeatOf(lobby, token);
            if (seat < 0 || !IsLeader(lobby, seat))
            {
                return EngineResult<LobbyView>.Failure(LobbyErrors.NotLeader, "Nur der Lobby-Leiter darf starten.");
            }

            if (lobby.GameId is not null || lobby.Starting)
            {
                return EngineResult<LobbyView>.Failure(LobbyErrors.Started, "Die Partie hat schon begonnen.");
            }

            if (lobby.Seats.Count < 2)
            {
                return EngineResult<LobbyView>.Failure(LobbyErrors.TooFew, "Mindestens zwei Sitze sind nötig.");
            }

            if (lobby.Seats.Any(s => s.Kind == SeatKind.Human && !s.Ready))
            {
                return EngineResult<LobbyView>.Failure(LobbyErrors.NotReady, "Noch nicht alle sind bereit.");
            }

            if (lobby.Options.TwoPlayer == TwoPlayerRule.NeutralArmy && lobby.Seats.Count != 2)
            {
                return EngineResult<LobbyView>.Failure(LobbyErrors.InvalidOptions, "Die neutrale Armee gibt es nur bei zwei Sitzen.");
            }

            lobby.Starting = true; // zweiter Start während des Anlegens: abgelehnt
            requests = [.. lobby.Seats.Select(s => new SeatRequest(s.Name, s.Kind, s.ColorId, s.Dice, s.Pattern))];
            hashes = [.. lobby.Seats.Select(s => s.TokenHash)];
            rules = lobby.Options.ToRuleSet();
            mapId = lobby.Options.Map;
        }

        EngineResult<CreatedGame>? created = null;
        try
        {
            created = await games.CreateGameAsync(requests, rules, seed, hashes, mapId, CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            if (created is null)
            {
                lock (_gate)
                {
                    if (_lobbies.TryGetValue(lobbyId, out var failed))
                    {
                        failed.Starting = false; // Ausnahme beim Anlegen: Lobby wieder freigeben (Review #47)
                    }
                }
            }
        }

        lock (_gate)
        {
            // Während des Starts sind Beitreten, Verlassen und Aufräumen gesperrt: Die Lobby besteht noch
            var lobby = _lobbies[lobbyId];
            lobby.Starting = false;
            if (!created.IsSuccess)
            {
                return EngineResult<LobbyView>.Failure(created.Error!.Code, created.Error.Message);
            }

            lobby.GameId = created.Value.GameId;
            foreach (var old in _lobbies.Values.Where(l => l.GameId is not null).OrderBy(l => l.LastActivity)
                .Take(Math.Max(0, _lobbies.Values.Count(l => l.GameId is not null) - MaxStartedLobbies)).ToList())
            {
                _lobbies.Remove(old.Id);
            }

            Touch(lobby);
            return EngineResult<LobbyView>.Success(View(lobby));
        }
    }

    /// <summary>
    /// Aufräumen (ROADMAP M4): entfernt offene Lobbys, die seit <paramref name="openCutoff"/> unverändert sind, und
    /// gestartete seit <paramref name="startedCutoff"/> (sie dienen nur noch dem Neuladen). Liefert die Anzahl.
    /// </summary>
    public int RemoveIdle(DateTimeOffset openCutoff, DateTimeOffset startedCutoff)
    {
        lock (_gate)
        {
            var ids = _lobbies.Values
                .Where(l => !l.Starting && l.LastActivity < (l.GameId is null ? openCutoff : startedCutoff))
                .Select(l => l.Id).ToList();
            foreach (var id in ids)
            {
                _lobbies.Remove(id);
            }

            return ids.Count;
        }
    }

    private EngineResult<LobbyMembership> WithLeader(Guid lobbyId, string token, Func<Lobby, int, EngineResult<LobbyMembership>> change) =>
        WithMember(lobbyId, token, (lobby, seat) =>
            IsLeader(lobby, seat) ? change(lobby, seat) : Fail(LobbyErrors.NotLeader, "Nur der Lobby-Leiter darf das."));

    private EngineResult<LobbyMembership> WithMember(Guid lobbyId, string token, Func<Lobby, int, EngineResult<LobbyMembership>> change,
        bool mutates = true)
    {
        lock (_gate)
        {
            if (!_lobbies.TryGetValue(lobbyId, out var lobby))
            {
                return Fail(LobbyErrors.NotFound, "Lobby nicht gefunden.");
            }

            var seat = SeatOf(lobby, token);
            if (seat < 0)
            {
                return Fail(LobbyErrors.NotMember, "Kein Mitglied dieser Lobby.");
            }

            if (mutates && (lobby.GameId is not null || lobby.Starting))
            {
                return Fail(LobbyErrors.Started, "Die Partie hat schon begonnen.");
            }

            var result = change(lobby, seat);
            if (mutates && result.IsSuccess)
            {
                Touch(lobby);
                result = Ok(lobby, result.Value.Seat); // Sicht mit der neuen Version
            }

            return result;
        }
    }

    private void Touch(Lobby lobby)
    {
        lobby.LastActivity = _clock.GetUtcNow();
        lobby.Version++;
    }

    private static int SeatOf(Lobby lobby, string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return -1;
        }

        var hash = GameService.HashToken(token);
        return lobby.Seats.FindIndex(s => s.Kind == SeatKind.Human && s.TokenHash == hash);
    }

    private static bool IsLeader(Lobby lobby, int seat) => lobby.Seats[seat].TokenHash == lobby.LeaderHash;

    private static Seat Leader(Lobby lobby) => lobby.Seats.First(s => s.TokenHash == lobby.LeaderHash);

    private static int FreeColor(Lobby lobby) => Colors.First(c => lobby.Seats.All(s => s.ColorId != c));

    private bool ValidOptions(LobbyOptions o) =>
        games.HasMap(o.Map) && Enum.IsDefined(o.Victory) && Enum.IsDefined(o.CardValues) && Enum.IsDefined(o.Jokers) && Enum.IsDefined(o.TwoPlayer) &&
        Enum.IsDefined(o.Fortify) && RuleSet.TurnTimeLimits.Contains(o.TurnTimeLimitMinutes) &&
        RuleSet.InitialPlacementSteps.Contains(o.InitialPlacementPerTurn);

    private static bool ValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= GameService.MaxNameLength;

    private string NewCode()
    {
        while (true)
        {
            var code = string.Concat(Enumerable.Range(0, CodeLength).Select(_ => CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)]));
            if (_lobbies.Values.All(l => l.Code != code))
            {
                return code;
            }
        }
    }

    private static LobbyView View(Lobby lobby) => new(lobby.Id, lobby.Code, lobby.Public, lobby.Options,
        [.. lobby.Seats.Select((s, i) => new LobbySeatView(i, s.Id, s.Name, s.Kind, s.ColorId, s.Ready, s.TokenHash == lobby.LeaderHash, s.Dice, s.Pattern))],
        lobby.GameId, lobby.Version);

    private static EngineResult<LobbyMembership> Ok(Lobby lobby, int seat) =>
        EngineResult<LobbyMembership>.Success(new LobbyMembership(View(lobby), seat, null));

    private static EngineResult<LobbyMembership> Fail(string code, string message) =>
        EngineResult<LobbyMembership>.Failure(code, message);

    private sealed class Lobby(Guid id, string code, bool isPublic, LobbyOptions options, DateTimeOffset createdAt)
    {
        public Guid Id { get; } = id;
        public string Code { get; } = code;
        public bool Public { get; } = isPublic;
        public LobbyOptions Options { get; set; } = options;
        public DateTimeOffset CreatedAt { get; } = createdAt;
        public DateTimeOffset LastActivity { get; set; } = createdAt;
        public List<Seat> Seats { get; } = [];
        public string LeaderHash { get; set; } = string.Empty;
        public Guid? GameId { get; set; }
        public long Version { get; set; } = 1;
        public string? Owner { get; init; }
        public bool Starting { get; set; }
    }

    private sealed class Seat(string name, SeatKind kind, int colorId, string tokenHash)
    {
        public string Id { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        public string Name { get; } = name;
        public SeatKind Kind { get; } = kind;
        public int ColorId { get; set; } = colorId;
        public string? Dice { get; set; }

        public string? Pattern { get; set; }
        /// <summary>Hash des Mitgliedstokens; wird beim Start der Token-Hash des Sitzes in der Partie.</summary>
        public string TokenHash { get; } = tokenHash;

        public bool Ready { get; set; }
    }
}
