using Conquer.Application.Games;
using Conquer.Application.Lobbies;
using Conquer.Engine.Rules;
using Conquer.Engine.State;

namespace Conquer.Application.Tests;

/// <summary>Lobby für Online-Partien (MULTIPLAYER §2, ADR-0006).</summary>
public sealed class LobbyTests
{
    private readonly TestClock _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly GameService _games = new(TestGame.Map, new InMemoryGameRepository());
    private readonly LobbyService _lobbies;

    public LobbyTests() => _lobbies = new LobbyService(_games, _clock);

    private (Guid Id, string Code, string Token) Create(bool isPublic = true)
    {
        var created = _lobbies.Create("Anna", 1, isPublic);
        Assert.True(created.IsSuccess);
        return (created.Value.Lobby.Id, created.Value.Lobby.Code, created.Value.Token!);
    }

    [Fact]
    public void CreateGivesALeaderSeatAndAnUnambiguousCode()
    {
        var created = _lobbies.Create("  Anna ", 2, isPublic: true).Value;

        Assert.Equal(0, created.Seat);
        Assert.False(string.IsNullOrEmpty(created.Token));
        Assert.Equal(LobbyService.CodeLength, created.Lobby.Code.Length);
        Assert.All(created.Lobby.Code, c => Assert.Contains(c, LobbyService.CodeAlphabet));
        var seat = Assert.Single(created.Lobby.Seats);
        Assert.Equal(new LobbySeatView(0, seat.Id, "Anna", SeatKind.Human, 2, Ready: true, Leader: true), seat);
        Assert.Equal(8, seat.Id.Length);
        Assert.Null(created.Lobby.GameId);
    }

    [Fact]
    public void JoinByCodeIgnoresCaseAndTakesTheFirstFreeColor()
    {
        var (_, code, _) = Create();

        var joined = _lobbies.Join($" {code.ToLowerInvariant()} ", "Ben").Value;

        Assert.Equal(1, joined.Seat);
        Assert.Equal(2, joined.Lobby.Seats[1].ColorId);
        Assert.False(joined.Lobby.Seats[1].Ready);
        Assert.False(joined.Lobby.Seats[1].Leader);
        Assert.Equal(LobbyErrors.NotFound, _lobbies.Join("ZZZZZZ", "Cem").Error!.Code);
        Assert.Equal(LobbyErrors.InvalidName, _lobbies.Join(code, new string('x', 16)).Error!.Code);
    }

    [Fact]
    public void ALobbyHoldsAtMostSixSeats()
    {
        var (id, code, leader) = Create();
        for (var i = 0; i < 4; i++)
        {
            Assert.True(_lobbies.Join(code, $"P{i}").IsSuccess);
        }

        Assert.True(_lobbies.AddAi(id, leader).IsSuccess);

        Assert.Equal(LobbyErrors.Full, _lobbies.Join(code, "Zu viel").Error!.Code);
        Assert.Equal(LobbyErrors.Full, _lobbies.AddAi(id, leader).Error!.Code);
        Assert.Empty(_lobbies.ListOpen());
    }

    [Fact]
    public void ColorChoiceIsExclusive()
    {
        var (id, code, _) = Create();
        var ben = _lobbies.Join(code, "Ben").Value.Token!;

        Assert.Equal(LobbyErrors.ColorTaken, _lobbies.SetColor(id, ben, 1).Error!.Code);
        Assert.Equal(LobbyErrors.InvalidColor, _lobbies.SetColor(id, ben, 7).Error!.Code);
        Assert.Equal(5, _lobbies.SetColor(id, ben, 5).Value.Lobby.Seats[1].ColorId);
    }

    [Fact]
    public async Task DiceStyleIsCheckedAndCarriedIntoTheGame()
    {
        var (id, code, anna) = Create();
        var ben = _lobbies.Join(code, "Ben").Value.Token!;

        Assert.Equal(DiceStyle.Invalid, _lobbies.SetDice(id, ben, "glitter #ffffff").Error!.Code);
        Assert.Equal(DiceStyle.Invalid, _lobbies.SetDice(id, ben, "solid #abcdef\n").Error!.Code); // $ ließe ein \n am Ende durch (Review #88)
        Assert.Equal("dots #c2463b", _lobbies.SetDice(id, ben, "dots #c2463b").Value.Lobby.Seats[1].Dice);
        _lobbies.SetReady(id, ben, true);

        var gameId = (await _lobbies.StartAsync(id, anna, seed: 3)).Value.GameId!.Value;
        Assert.Equal([null, "dots #c2463b"], (await _games.GetAsync(gameId))!.Dice);
    }

    [Fact]
    public async Task EachSeatChoosesItsMapPatternAndDuplicatesAreAllowed()
    {
        // F-70: Muster frei wählbar, auch doppelt; Unterscheidung tragen Farbe und Symbol (E-44)
        var (id, code, anna) = Create();
        var ben = _lobbies.Join(code, "Ben").Value.Token!;

        Assert.Equal(MapPattern.Invalid, _lobbies.SetPattern(id, ben, "zebra").Error!.Code);
        Assert.True(_lobbies.SetPattern(id, anna, "dots").IsSuccess);
        Assert.Equal("dots", _lobbies.SetPattern(id, ben, "dots").Value.Lobby.Seats[1].Pattern);
        Assert.Equal(LobbyErrors.ColorTaken, _lobbies.SetColor(id, ben, 1).Error!.Code);
        Assert.Null(_lobbies.SetPattern(id, ben, null).Value.Lobby.Seats[1].Pattern);
        Assert.True(_lobbies.SetPattern(id, ben, "dots").IsSuccess);
        _lobbies.SetReady(id, ben, true);

        var gameId = (await _lobbies.StartAsync(id, anna, seed: 3)).Value.GameId!.Value;
        Assert.Equal(["dots", "dots"], (await _games.GetAsync(gameId))!.Patterns);
    }

    [Fact]
    public void OnlyTheLeaderChangesOptionsAddsAisAndRemovesSeats()
    {
        var (id, code, leader) = Create();
        var ben = _lobbies.Join(code, "Ben").Value.Token!;
        _lobbies.SetReady(id, ben, true);

        Assert.Equal(LobbyErrors.NotLeader, _lobbies.AddAi(id, ben).Error!.Code);
        Assert.Equal(LobbyErrors.NotLeader, _lobbies.SetOptions(id, ben, new LobbyOptions()).Error!.Code);
        Assert.Equal(LobbyErrors.NotLeader, _lobbies.RemoveSeat(id, ben, "x").Error!.Code);

        var changed = _lobbies.SetOptions(id, leader, new LobbyOptions(Victory: VictoryRule.Missions)).Value.Lobby;
        Assert.Equal(VictoryRule.Missions, changed.Options.Victory);
        Assert.False(changed.Seats[1].Ready); // geänderte Regeln: erneut bestätigen

        var withAi = _lobbies.AddAi(id, leader).Value.Lobby;
        Assert.Equal(new LobbySeatView(2, withAi.Seats[2].Id, "KI 1", SeatKind.Ai, 3, Ready: true, Leader: false), withAi.Seats[2]);

        Assert.Equal(LobbyErrors.UnknownSeat, _lobbies.RemoveSeat(id, leader, withAi.Seats[0].Id).Error!.Code); // eigener Sitz
        Assert.Equal(LobbyErrors.UnknownSeat, _lobbies.RemoveSeat(id, leader, "unbekannt").Error!.Code);
        var removed = _lobbies.RemoveSeat(id, leader, withAi.Seats[1].Id).Value.Lobby;
        Assert.Equal(["Anna", "KI 1"], removed.Seats.Select(s => s.Name));
        Assert.Equal(withAi.Seats[2].Id, removed.Seats[1].Id); // Kennung bleibt, der Index verschiebt sich
        Assert.Equal(LobbyErrors.NotMember, _lobbies.SetReady(id, ben, true).Error!.Code);
    }

    [Fact]
    public void TheNextHumanLeadsWhenTheLeaderLeavesAndTheLastHumanClosesTheLobby()
    {
        var (id, code, leader) = Create();
        _lobbies.AddAi(id, leader);
        var ben = _lobbies.Join(code, "Ben").Value.Token!;

        var left = _lobbies.Leave(id, leader).Value;
        var after = left.Lobby!;
        Assert.Equal(8, left.SeatId.Length);
        Assert.Equal(["KI 1", "Ben"], after.Seats.Select(s => s.Name));
        Assert.True(after.Seats[1].Leader);
        Assert.True(after.Seats[1].Ready);
        Assert.True(_lobbies.AddAi(id, ben).IsSuccess);

        Assert.Null(_lobbies.Leave(id, ben).Value.Lobby); // nur noch KI-Sitze: aufgelöst
        Assert.Equal(0, _lobbies.Count);
    }

    [Fact]
    public async Task StartNeedsTheLeaderTwoSeatsAndEveryoneReady()
    {
        var (id, code, leader) = Create();
        Assert.Equal(LobbyErrors.TooFew, (await _lobbies.StartAsync(id, leader)).Error!.Code);

        var ben = _lobbies.Join(code, "Ben").Value.Token!;
        Assert.Equal(LobbyErrors.NotLeader, (await _lobbies.StartAsync(id, ben)).Error!.Code);
        Assert.Equal(LobbyErrors.NotReady, (await _lobbies.StartAsync(id, leader)).Error!.Code);

        _lobbies.SetReady(id, ben, true);
        var started = await _lobbies.StartAsync(id, leader, seed: 7);

        Assert.True(started.IsSuccess, started.Error?.Message);
        Assert.NotNull(started.Value.GameId);
        Assert.Equal(LobbyErrors.Started, (await _lobbies.StartAsync(id, leader)).Error!.Code);
        Assert.Equal(LobbyErrors.Started, _lobbies.Join(code, "Spät").Error!.Code);
        Assert.Equal(LobbyErrors.Started, _lobbies.SetColor(id, ben, 6).Error!.Code);
    }

    [Fact]
    public async Task MemberTokensBecomeTheSeatTokensOfTheGame()
    {
        var (id, code, anna) = Create();
        var ben = _lobbies.Join(code, "Ben").Value.Token!;
        _lobbies.SetReady(id, ben, true);
        _lobbies.AddAi(id, anna);
        _lobbies.SetOptions(id, anna, new LobbyOptions(Jokers: JokerRule.Classic));
        _lobbies.SetReady(id, ben, true);

        var gameId = (await _lobbies.StartAsync(id, anna, seed: 3)).Value.GameId!.Value;
        var session = (await _games.GetAsync(gameId))!;

        Assert.Equal([0], GameService.AuthorizedSeats(session, [anna]).ToArray());
        Assert.Equal([1], GameService.AuthorizedSeats(session, [ben]).ToArray());
        Assert.Equal(["Anna", "Ben", "KI 1"], session.Seats.Select(s => s.Name));
        Assert.Equal(SeatKind.Ai, session.State.Players[2].Kind);
        Assert.Equal(JokerRule.Classic, session.State.Rules.Jokers);
        var member = _lobbies.Member(id, ben).Value; // nach dem Start weiter abrufbar (Neuladen), ohne Token
        Assert.Equal((1, (Guid?)gameId, (string?)null), (member.Seat, member.Lobby.GameId, member.Token));
    }

    [Fact]
    public void OnlyPublicOpenLobbiesAreListed()
    {
        Create(isPublic: false);
        var (id, code, _) = Create();

        var open = Assert.Single(_lobbies.ListOpen());

        Assert.Equal(new LobbySummary(id, code, "Anna", 1, new LobbyOptions()), open);
    }

    [Fact]
    public async Task IdleLobbiesAreRemoved()
    {
        var (old, _, _) = Create();
        _clock.Advance(TimeSpan.FromHours(23));
        var (fresh, code, leader) = Create();
        var ben = _lobbies.Join(code, "Ben").Value.Token!;
        _lobbies.SetReady(fresh, ben, true);
        await _lobbies.StartAsync(fresh, leader, seed: 1);

        _clock.Advance(TimeSpan.FromMinutes(30));
        var now = _clock.GetUtcNow();
        Assert.Equal(0, _lobbies.RemoveIdle(now - TimeSpan.FromHours(24), now - TimeSpan.FromHours(1)));
        _clock.Advance(TimeSpan.FromMinutes(90));
        now = _clock.GetUtcNow();
        // Die alte offene Lobby (25 h) und die gestartete (mehr als 1 h) gehen
        Assert.Equal(2, _lobbies.RemoveIdle(now - TimeSpan.FromHours(24), now - TimeSpan.FromHours(1)));
        Assert.Equal(LobbyErrors.NotFound, _lobbies.Member(old, "x").Error!.Code);
        Assert.Equal(LobbyErrors.NotFound, _lobbies.Member(fresh, ben).Error!.Code);
    }

    [Fact]
    public async Task PresetTokenHashesMustCoverEveryHumanSeat()
    {
        var invalid = await _games.CreateGameAsync(TestGame.Seats(2), tokenHashes: ["abc"]);
        var missing = await _games.CreateGameAsync(TestGame.Seats(2), tokenHashes: ["abc", ""]);
        var twice = await _games.CreateGameAsync(TestGame.Seats(2), tokenHashes: ["abc", "abc"]);

        Assert.Equal("game.invalidTokens", invalid.Error!.Code);
        Assert.Equal("game.invalidTokens", missing.Error!.Code);
        Assert.Equal("game.invalidTokens", twice.Error!.Code);
    }

    [Fact]
    public void EveryChangeRaisesTheVersion()
    {
        var created = _lobbies.Create("Anna", 1, isPublic: true).Value;
        var token = created.Token!;
        var id = created.Lobby.Id;

        var joined = _lobbies.Join(created.Lobby.Code, "Ben").Value.Lobby;
        var colored = _lobbies.SetColor(id, token, 4).Value.Lobby;

        Assert.True(created.Lobby.Version < joined.Version);
        Assert.True(joined.Version < colored.Version);
        Assert.Equal(colored.Version, _lobbies.Member(id, token).Value.Lobby.Version); // Lesen ändert nichts
    }

    [Fact]
    public void InvalidOptionsAndTooManyLobbiesPerOwnerAreRejected()
    {
        var bad = new LobbyOptions(Victory: (VictoryRule)99);
        Assert.Equal(LobbyErrors.InvalidOptions, _lobbies.Create("Anna", 1, true, bad).Error!.Code);
        var (id, _, leader) = Create();
        Assert.Equal(LobbyErrors.InvalidOptions, _lobbies.SetOptions(id, leader, bad).Error!.Code);
        Assert.Equal(LobbyErrors.InvalidOptions, _lobbies.SetOptions(id, leader, new LobbyOptions(Fortify: (FortifyRule)9)).Error!.Code);
        // E-46: nur die angebotenen Schrittgrößen der Startaufstellung
        Assert.Equal(LobbyErrors.InvalidOptions, _lobbies.SetOptions(id, leader, new LobbyOptions(InitialPlacementPerTurn: 2)).Error!.Code);
        Assert.Equal(40, _lobbies.SetOptions(id, leader, new LobbyOptions(InitialPlacementPerTurn: 40)).Value.Lobby.Options.ToRuleSet().InitialPlacementPerTurn);
        Assert.True(_lobbies.SetOptions(id, leader, new LobbyOptions(Fortify: FortifyRule.Unlimited)).IsSuccess); // 14.1

        for (var i = 0; i < LobbyService.MaxOpenLobbiesPerOwner; i++)
        {
            Assert.True(_lobbies.Create("Eva", 1, true, owner: "10.0.0.1").IsSuccess);
        }

        Assert.Equal(LobbyErrors.TooMany, _lobbies.Create("Eva", 1, true, owner: "10.0.0.1").Error!.Code);
        Assert.True(_lobbies.Create("Udo", 1, true, owner: "10.0.0.2").IsSuccess);
    }

    [Fact]
    public void AiNamesUseTheSmallestFreeNumber()
    {
        var (id, _, leader) = Create();
        var first = _lobbies.AddAi(id, leader).Value.Lobby.Seats[1].Id;
        _lobbies.AddAi(id, leader);
        _lobbies.RemoveSeat(id, leader, first);

        var names = _lobbies.AddAi(id, leader).Value.Lobby.Seats.Select(s => s.Name);

        Assert.Equal(["Anna", "KI 2", "KI 1"], names);
    }

    [Fact]
    public async Task TheNeutralArmyStartsOnlyWithTwoSeatsAndGetsNoToken()
    {
        var (id, code, anna) = Create();
        _lobbies.AddAi(id, anna);
        _lobbies.SetOptions(id, anna, new LobbyOptions(TwoPlayer: TwoPlayerRule.NeutralArmy));
        var ben = _lobbies.Join(code, "Ben").Value.Token!;
        _lobbies.SetReady(id, ben, true);
        Assert.Equal(LobbyErrors.InvalidOptions, (await _lobbies.StartAsync(id, anna)).Error!.Code);

        var aiId = _lobbies.Member(id, anna).Value.Lobby.Seats[1].Id;
        _lobbies.RemoveSeat(id, anna, aiId);
        var gameId = (await _lobbies.StartAsync(id, anna, seed: 9)).Value.GameId!.Value;
        var session = (await _games.GetAsync(gameId))!;

        Assert.Equal(3, session.Seats.Length); // Anna, Ben, Neutral
        Assert.Equal(SeatKind.Neutral, session.State.Players[2].Kind);
        Assert.Equal([0, 1], GameService.AuthorizedSeats(session, [anna, ben]).ToArray());
        Assert.Empty(GameService.AuthorizedSeats(session, ["", "falsch"]));
    }

    [Fact]
    public async Task AFailedStartLeavesTheLobbyUsable()
    {
        var games = new GameService(TestGame.Map, new ControlledRepository { Fail = true });
        var lobbies = new LobbyService(games, _clock);
        var created = lobbies.Create("Anna", 1, true).Value;
        var ben = lobbies.Join(created.Lobby.Code, "Ben").Value.Token!;
        lobbies.SetReady(created.Lobby.Id, ben, true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => lobbies.StartAsync(created.Lobby.Id, created.Token!));

        // Nicht dauerhaft „startend“: Änderungen und Aufräumen gehen weiter (Review #47)
        Assert.True(lobbies.SetColor(created.Lobby.Id, ben, 5).IsSuccess);
        Assert.Null(lobbies.Member(created.Lobby.Id, ben).Value.Lobby.GameId);
    }

    [Fact]
    public async Task NobodyJoinsOrLeavesWhileTheGameIsBeingCreated()
    {
        var repository = new ControlledRepository { Gate = new TaskCompletionSource() };
        var lobbies = new LobbyService(new GameService(TestGame.Map, repository), _clock);
        var created = lobbies.Create("Anna", 1, true).Value;
        var id = created.Lobby.Id;
        var ben = lobbies.Join(created.Lobby.Code, "Ben").Value.Token!;
        lobbies.SetReady(id, ben, true);

        var start = lobbies.StartAsync(id, created.Token!, seed: 2);
        await repository.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10)); // Anlegen läuft

        Assert.Equal(LobbyErrors.Started, lobbies.Join(created.Lobby.Code, "Cem").Error!.Code);
        Assert.Equal(LobbyErrors.Started, lobbies.Leave(id, ben).Error!.Code);
        Assert.Equal(LobbyErrors.Started, (await lobbies.StartAsync(id, created.Token!)).Error!.Code);
        Assert.Equal(0, lobbies.RemoveIdle(DateTimeOffset.MaxValue, DateTimeOffset.MaxValue));

        repository.Gate.SetResult();
        var result = await start;
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Seats.Length);
    }
}

/// <summary>Repository, das beim Anlegen wartet oder wirft (Start-Nebenläufigkeit, Review #47).</summary>
internal sealed class ControlledRepository : IGameRepository
{
    private readonly InMemoryGameRepository _inner = new();

    public bool Fail { get; init; }
    public TaskCompletionSource? Gate { get; init; }
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task CreateAsync(Guid gameId, Conquer.Engine.State.GameState state, System.Collections.Immutable.ImmutableArray<SeatInfo> seats,
        CancellationToken cancellationToken)
    {
        Entered.TrySetResult();
        if (Fail)
        {
            throw new InvalidOperationException("Datenbank nicht erreichbar");
        }

        if (Gate is not null)
        {
            await Gate.Task.ConfigureAwait(false);
        }

        await _inner.CreateAsync(gameId, state, seats, cancellationToken).ConfigureAwait(false);
    }

    public Task SaveAsync(Guid gameId, Conquer.Engine.State.GameState state, IReadOnlyList<Conquer.Engine.Events.GameEvent> events, Guid actionId,
        CancellationToken cancellationToken) => _inner.SaveAsync(gameId, state, events, actionId, cancellationToken);

    public Task<(Conquer.Engine.State.GameState State, System.Collections.Immutable.ImmutableArray<SeatInfo> Seats)?> LoadAsync(Guid gameId,
        CancellationToken cancellationToken) => _inner.LoadAsync(gameId, cancellationToken);

    public Task<IReadOnlyList<Guid>> DeleteFinishedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken) =>
        _inner.DeleteFinishedBeforeAsync(cutoff, cancellationToken);
}

/// <summary>Einstellbare Uhr für Tests.</summary>
internal sealed class TestClock(DateTimeOffset now) : TimeProvider
{
    private DateTimeOffset _now = now;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
