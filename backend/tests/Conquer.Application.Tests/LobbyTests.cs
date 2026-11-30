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
    public void OnlyTheLeaderChangesOptionsAddsAisAndRemovesSeats()
    {
        var (id, code, leader) = Create();
        var ben = _lobbies.Join(code, "Ben").Value.Token!;
        _lobbies.SetReady(id, ben, true);

        Assert.Equal(LobbyErrors.NotLeader, _lobbies.AddAi(id, ben).Error!.Code);
        Assert.Equal(LobbyErrors.NotLeader, _lobbies.SetOptions(id, ben, new LobbyOptions()).Error!.Code);
        Assert.Equal(LobbyErrors.NotLeader, _lobbies.RemoveSeat(id, ben, 0).Error!.Code);

        var changed = _lobbies.SetOptions(id, leader, new LobbyOptions(Victory: VictoryRule.Missions)).Value.Lobby;
        Assert.Equal(VictoryRule.Missions, changed.Options.Victory);
        Assert.False(changed.Seats[1].Ready); // geänderte Regeln: erneut bestätigen

        var withAi = _lobbies.AddAi(id, leader).Value.Lobby;
        Assert.Equal(new LobbySeatView(2, withAi.Seats[2].Id, "KI 1", SeatKind.Ai, 3, Ready: true, Leader: false), withAi.Seats[2]);

        Assert.Equal(LobbyErrors.UnknownSeat, _lobbies.RemoveSeat(id, leader, 0).Error!.Code); // eigener Sitz
        var removed = _lobbies.RemoveSeat(id, leader, 1).Value.Lobby;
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

        var after = _lobbies.Leave(id, leader).Value!;
        Assert.Equal(["KI 1", "Ben"], after.Seats.Select(s => s.Name));
        Assert.True(after.Seats[1].Leader);
        Assert.True(after.Seats[1].Ready);
        Assert.True(_lobbies.AddAi(id, ben).IsSuccess);

        Assert.Null(_lobbies.Leave(id, ben).Value); // nur noch KI-Sitze: aufgelöst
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

        _clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(1, _lobbies.RemoveIdle(_clock.GetUtcNow() - TimeSpan.FromHours(24)));
        Assert.Equal(LobbyErrors.NotFound, _lobbies.Member(old, "x").Error!.Code);
        Assert.True(_lobbies.Member(fresh, ben).IsSuccess);
    }

    [Fact]
    public async Task PresetTokenHashesMustCoverEveryHumanSeat()
    {
        var invalid = await _games.CreateGameAsync(TestGame.Seats(2), tokenHashes: ["abc"]);
        var missing = await _games.CreateGameAsync(TestGame.Seats(2), tokenHashes: ["abc", ""]);

        Assert.Equal("game.invalidTokens", invalid.Error!.Code);
        Assert.Equal("game.invalidTokens", missing.Error!.Code);
    }
}

/// <summary>Einstellbare Uhr für Tests.</summary>
internal sealed class TestClock(DateTimeOffset now) : TimeProvider
{
    private DateTimeOffset _now = now;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
