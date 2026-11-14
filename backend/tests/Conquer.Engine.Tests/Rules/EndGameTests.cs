using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GAME_RULES §8: GR-S-01 Ausscheiden, GR-S-02 Weltherrschaft, Zugwechsel ohne Ausgeschiedene.</summary>
public class EndGameTests
{
    /// <summary>Angriffsphase von p; q besitzt nur noch Kamtschatka (1), alle übrigen Länder verteilen sich auf p und r.</summary>
    private static (GameState State, int P, int Q, int R) LastTerritoryOfQ()
    {
        var state = InAttackPhase(3);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        var r = state.TurnOrder.First(x => x != p && x != q);
        var others = state.Territories.Keys.Where(k => k is not "kamchatka" and not "alaska").ToList();
        state = Arrange(state, [.. others.Select((k, i) => (k, i % 2 == 0 ? p : r, 1))]);
        state = Arrange(state, ("alaska", p, 8), ("kamchatka", q, 1));
        return (state, p, q, r);
    }

    [Fact]
    public void GR_S01_PlayerWithoutTerritoriesIsEliminated()
    {
        var (s, p, q, _) = LastTerritoryOfQ();

        var outcome = ApplyWithDice(s, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1);

        Assert.True(outcome.State.Players[q].Eliminated);
        Assert.Contains(new PlayerEliminated(q, p), outcome.Events);
        Assert.Equal(GamePhase.Occupy, outcome.State.Phase); // r besitzt noch Länder → kein Sieg
        Assert.Null(outcome.State.Winner);
    }

    [Fact]
    public void GR_S01_EliminatedPlayerIsSkippedInTurnOrder()
    {
        var (s, p, q, r) = LastTerritoryOfQ();
        s = ApplyWithDice(s, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1).State;
        s = Apply(s, p, new Occupy(3)).State;
        s = Apply(s, p, new EndAttack()).State;

        var seen = new List<int>();
        for (var i = 0; i < 4; i++)
        {
            s = Apply(s, s.CurrentPlayer, new EndTurn()).State;
            seen.Add(s.CurrentPlayer);
            s = Apply(s, s.CurrentPlayer, new PlaceArmies(FirstOwned(s, s.CurrentPlayer), s.PlacementQuota)).State;
            s = Apply(s, s.CurrentPlayer, new EndAttack()).State;
        }

        Assert.DoesNotContain(q, seen);
        Assert.Equal([r, p, r, p], seen);
    }

    [Fact]
    public void GR_S01_EliminatedPlayerCannotAct()
    {
        var (s, p, q, _) = LastTerritoryOfQ();
        s = ApplyWithDice(s, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1).State;

        Assert.Equal(ActionErrors.NotYourTurn, GameRules.Apply(Map, s, q, new EndAttack()).Error!.Code);
    }

    [Fact]
    public void GR_S02_ConqueringTheLastForeignTerritoryWinsImmediately()
    {
        var state = InAttackPhase(2);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        state = Arrange(state, [.. state.Territories.Keys.Select(k => (k, p, 1))]);
        state = Arrange(state, ("alaska", p, 8), ("kamchatka", q, 2));

        var outcome = ApplyWithDice(state, p, new Attack("alaska", "kamchatka", 3), 6, 6, 1, 1, 1);
        var end = outcome.State;

        Assert.Equal(GamePhase.GameOver, end.Phase);
        Assert.Equal(p, end.Winner);
        Assert.Null(end.Occupation);
        Assert.All(end.Territories.Values, t => Assert.Equal(p, t.Owner));
        Assert.True(end.Players[q].Eliminated);
        Assert.Equal(
            [typeof(DiceRolled), typeof(TerritoryConquered), typeof(PlayerEliminated), typeof(PhaseChanged), typeof(GameWon)],
            outcome.Events.Select(e => e.GetType()));
        Assert.Equal(new GameWon(p, end.Turn), outcome.Events[^1]);
        Assert.Equal(3, end.Territories["kamchatka"].Armies); // Mindestzahl ist nachgerückt
    }

    [Fact]
    public void GR_S02_NoActionAfterGameOver()
    {
        var state = InAttackPhase(2);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        state = Arrange(state, [.. state.Territories.Keys.Select(k => (k, p, 1))]);
        state = Arrange(state, ("alaska", p, 8), ("kamchatka", q, 1));
        var end = ApplyWithDice(state, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1).State;
        var before = end.ToCanonicalString();

        foreach (var action in new GameAction[] { new EndAttack(), new Occupy(3), new EndTurn(), new PlaceArmies("alaska", 1), new Attack("alaska", "kamchatka", 1) })
        {
            var result = GameRules.Apply(Map, end, p, action);
            Assert.Equal(ActionErrors.GameOver, result.Error!.Code);
        }

        Assert.Equal(before, end.ToCanonicalString());
    }

    [Theory]
    [InlineData(2, 1UL)]
    [InlineData(3, 2UL)]
    [InlineData(4, 3UL)]
    [InlineData(5, 4UL)]
    [InlineData(6, 5UL)]
    public void Simulation_CompleteGamesEndWithOneWinnerOwningEverything(int players, ulong seed)
    {
        var state = NewGame(players, seed);
        var eliminatedOrder = new List<int>();
        var actions = 0;

        while (state.Phase != GamePhase.GameOver)
        {
            Assert.True(actions++ < 20_000, $"Partie endet nicht (Zug {state.Turn})");
            var actor = state.CurrentPlayer;
            Assert.False(state.Players[actor].Eliminated, "Ausgeschiedener Spieler ist am Zug");

            var outcome = Apply(state, actor, SimpleBot.NextAction(state));
            Assert.Equal(state.Version + 1, outcome.State.Version);
            eliminatedOrder.AddRange(outcome.Events.OfType<PlayerEliminated>().Select(e => e.PlayerId));
            state = outcome.State;

            Assert.All(state.Territories.Values, t =>
            {
                Assert.True(t.Armies >= 1);
                Assert.False(state.Players[t.Owner].Eliminated);
            });
        }

        var winner = Assert.IsType<int>(state.Winner);
        Assert.All(state.Territories.Values, t => Assert.Equal(winner, t.Owner));
        Assert.Equal(players - 1, eliminatedOrder.Count);
        Assert.Equal(eliminatedOrder.Count, eliminatedOrder.Distinct().Count());
        Assert.DoesNotContain(winner, eliminatedOrder);
        Assert.All(state.Players.Where(x => x.Id != winner), x => Assert.True(x.Eliminated));
    }

    [Fact]
    public void Simulation_IsDeterministicForSeed()
    {
        static string Play(ulong seed)
        {
            var s = NewGame(3, seed);
            while (s.Phase != GamePhase.GameOver)
            {
                s = Apply(s, s.CurrentPlayer, SimpleBot.NextAction(s)).State;
            }

            return s.ToCanonicalString();
        }

        Assert.Equal(Play(77), Play(77));
    }
}
