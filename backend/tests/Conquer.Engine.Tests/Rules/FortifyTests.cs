using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GAME_RULES §7: GR-B-01 … GR-B-03 und Zugwechsel.</summary>
public class FortifyTests
{
    /// <summary>Bewegungsphase; Spieler p besitzt die Kette Alaska(5) – Nordwest-Territorien – Alberta – Ontario.</summary>
    private static (GameState State, int Player, int Other) Chain()
    {
        var state = InFortifyPhase(3);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        state = Arrange(state, ("alaska", p, 5), ("northwest-territory", p, 1), ("alberta", p, 1), ("ontario", p, 1),
            ("greenland", q, 1), ("quebec", q, 1), ("kamchatka", q, 1), ("western-united-states", q, 1), ("eastern-united-states", q, 1));
        return (state, p, q);
    }

    private static string Rejected(GameState state, int player, GameAction action)
    {
        var before = state.ToCanonicalString();
        var result = GameRules.Apply(Map, state, player, action);
        Assert.False(result.IsSuccess);
        Assert.Equal(before, state.ToCanonicalString());
        return result.Error!.Code;
    }

    // ---------------------------------------------------------------- GR-B-01

    [Fact]
    public void GR_B01_MoveAlongChainOfOwnTerritories()
    {
        var (s, p, _) = Chain();
        Assert.False(Map.AreAdjacent("alaska", "ontario"));

        var outcome = Apply(s, p, new Fortify("alaska", "ontario", 3));

        Assert.Equal(2, outcome.State.Territories["alaska"].Armies);
        Assert.Equal(4, outcome.State.Territories["ontario"].Armies);
        Assert.Equal(new ArmiesMoved(p, "alaska", "ontario", 3), outcome.Events[0]);
    }

    [Fact]
    public void GR_B01_MoveToNeighborIsAllowed()
    {
        var (s, p, _) = Chain();

        var outcome = Apply(s, p, new Fortify("alaska", "alberta", 4));

        Assert.Equal((1, 5), (outcome.State.Territories["alaska"].Armies, outcome.State.Territories["alberta"].Armies));
    }

    [Fact]
    public void GR_B01_BrokenChainIsRejected()
    {
        var (s, p, q) = Chain();
        s = Arrange(s, ("northwest-territory", q, 1), ("alberta", q, 1));

        Assert.Equal(ActionErrors.NotConnected, Rejected(s, p, new Fortify("alaska", "ontario", 1)));
    }

    [Fact]
    public void GR_B01_ChainThroughForeignTerritoryIsNotEnough()
    {
        // Alaska – Kamtschatka (fremd) – Japan (eigen): nicht verbunden
        var (s, p, _) = Chain();
        s = Arrange(s, ("japan", p, 1), ("mongolia", p == 0 ? 1 : 0, 1));

        Assert.Equal(ActionErrors.NotConnected, Rejected(s, p, new Fortify("alaska", "japan", 1)));
    }

    [Fact]
    public void GR_B01_ConnectivityRuleIsExposedForReuse()
    {
        var (s, p, _) = Chain();

        var rule = ConnectedFortifyRule.Instance;
        Assert.True(rule.CanMove(Map, s, p, "alaska", "ontario"));
        Assert.False(rule.CanMove(Map, s, p, "alaska", "greenland"));        // fremdes Ziel
        Assert.False(rule.CanMove(Map, s, p, "greenland", "alaska"));        // fremde Quelle
        Assert.False(rule.CanMove(Map, s, p, "alaska", "alaska"));           // gleiches Land
        Assert.False(rule.CanMove(Map, s, p, "alaska", "atlantis"));         // unbekannt
        Assert.False(rule.CanMove(Map, s, p, null!, "alaska"));

        // eigenes, aber isoliertes Ziel
        var isolated = Arrange(s, ("argentina", p, 1), ("brazil", s.TurnOrder.First(x => x != p), 1), ("peru", s.TurnOrder.First(x => x != p), 1));
        Assert.False(rule.CanMove(Map, isolated, p, "alaska", "argentina"));
    }

    [Fact]
    public void GR_B01_SearchFindsDetourWhenDirectPathIsBlocked()
    {
        // Alaska → Ontario: Nordwest-Territorien fremd, Weg über Alberta bleibt (Alaska – Alberta – Ontario).
        var (s, p, q) = Chain();
        s = Arrange(s, ("northwest-territory", q, 1));

        Assert.True(ConnectedFortifyRule.Instance.CanMove(Map, s, p, "alaska", "ontario"));

        // auch Alberta fremd: kein Weg mehr
        Assert.False(ConnectedFortifyRule.Instance.CanMove(Map, Arrange(s, ("alberta", q, 1)), p, "alaska", "ontario"));
    }

    [Fact]
    public void GR_B01_OnlyOneMovePerTurn()
    {
        var (s, p, _) = Chain();

        var after = Apply(s, p, new Fortify("alaska", "alberta", 1)).State;

        Assert.Equal(ActionErrors.NotYourTurn, Rejected(after, p, new Fortify("alberta", "alaska", 1)));
        Assert.Equal(ActionErrors.WrongPhase, Rejected(after, after.CurrentPlayer, new Fortify("alberta", "alaska", 1)));
    }

    [Fact]
    public void GR_B01_InvalidSourceTargetOrPhaseIsRejected()
    {
        var (s, p, q) = Chain();

        Assert.Equal(ActionErrors.NotOwner, Rejected(s, p, new Fortify("alaska", "greenland", 1)));
        Assert.Equal(ActionErrors.NotOwner, Rejected(s, p, new Fortify("greenland", "alaska", 1)));
        Assert.Equal(ActionErrors.SameTerritory, Rejected(s, p, new Fortify("alaska", "alaska", 1)));
        Assert.Equal(ActionErrors.UnknownTerritory, Rejected(s, p, new Fortify("alaska", "atlantis", 1)));
        Assert.Equal(ActionErrors.UnknownTerritory, Rejected(s, p, new Fortify(null!, "alaska", 1)));
        Assert.Equal(ActionErrors.NotYourTurn, Rejected(s, q, new Fortify("greenland", "quebec", 1)));

        var attack = InAttackPhase(3);
        Assert.Equal(ActionErrors.WrongPhase, Rejected(attack, attack.CurrentPlayer, new Fortify("alaska", "alberta", 1)));
        Assert.Equal(ActionErrors.WrongPhase, Rejected(attack, attack.CurrentPlayer, new EndTurn()));
    }

    // ---------------------------------------------------------------- GR-B-02

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(-1)]
    public void GR_B02_AtLeastOneArmyStays(int armies)
    {
        var (s, p, _) = Chain();

        Assert.Equal(ActionErrors.InvalidCount, Rejected(s, p, new Fortify("alaska", "alberta", armies)));
    }

    [Fact]
    public void GR_B02_TerritoryWithOneArmyCannotMove()
    {
        var (s, p, _) = Chain();

        Assert.Equal(ActionErrors.InvalidCount, Rejected(s, p, new Fortify("alberta", "alaska", 1)));
    }

    // ---------------------------------------------------------------- GR-B-03 / Zugwechsel

    [Fact]
    public void GR_B03_MoveEndsTurnAndNextPlayerReinforces()
    {
        var (s, p, _) = Chain();
        var next = s.TurnOrder[(s.TurnIndex + 1) % s.TurnOrder.Length];

        var outcome = Apply(s, p, new Fortify("alaska", "alberta", 1));
        var n = outcome.State;

        Assert.Equal(next, n.CurrentPlayer);
        Assert.Equal(GamePhase.Reinforce, n.Phase);
        Assert.Equal(s.Turn + 1, n.Turn);
        Assert.Equal(Reinforcement.Calculate(Map, n, next).Total, n.PlacementQuota);
        Assert.Equal(
            [typeof(ArmiesMoved), typeof(TurnEnded), typeof(TurnStarted), typeof(ReinforcementsGranted)],
            outcome.Events.Select(e => e.GetType()));
        Assert.Equal(new TurnEnded(p, s.Turn), outcome.Events[1]);
    }

    [Fact]
    public void GR_B03_EndTurnWithoutMovingEndsTurn()
    {
        var (s, p, _) = Chain();

        var outcome = Apply(s, p, new EndTurn());

        Assert.NotEqual(p, outcome.State.CurrentPlayer);
        Assert.Equal(GamePhase.Reinforce, outcome.State.Phase);
        Assert.Equal(TerritoriesText(s), TerritoriesText(outcome.State)); // Verzicht ändert keine Truppen
        Assert.Equal(new TurnEnded(p, s.Turn), outcome.Events[0]);
    }

    [Fact]
    public void Turns_RotateThroughTurnOrderAndWrap()
    {
        var state = CompleteInitialPlacement(NewGame(3));
        var seen = new List<(int Player, int Turn)>();

        for (var i = 0; i < 7; i++)
        {
            seen.Add((state.CurrentPlayer, state.Turn));
            state = PlayPassiveTurn(state);
        }

        var order = state.TurnOrder;
        Assert.Equal(Enumerable.Range(0, 7).Select(i => (order[i % 3], i + 1)), seen);
    }

    [Fact]
    public void Turns_ConquestFlagAndOccupationAreResetForNextTurn()
    {
        // Regressionstest (Review #13): Eroberung in Zug n → zu Beginn von Zug n+1 zurückgesetzt.
        var state = InAttackPhase(3);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        state = Arrange(state, ("alaska", p, 8), ("kamchatka", q, 1));
        state = ApplyWithDice(state, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1).State;
        state = Apply(state, p, new Occupy(3)).State;
        Assert.True(state.ConqueredThisTurn);

        state = Apply(state, p, new EndAttack()).State;
        state = Apply(state, p, new EndTurn()).State;

        Assert.False(state.ConqueredThisTurn);
        Assert.Null(state.Occupation);
    }

    private static string TerritoriesText(GameState state) =>
        string.Join('\n', state.ToCanonicalString().Split('\n').Where(l => l.StartsWith("territory=", StringComparison.Ordinal)));

    /// <summary>Verstärkung auf das erste eigene Land, kein Angriff, keine Bewegung.</summary>
    private static GameState PlayPassiveTurn(GameState state)
    {
        var p = state.CurrentPlayer;
        state = Apply(state, p, new PlaceArmies(FirstOwned(state, p), state.PlacementQuota)).State;
        state = Apply(state, p, new EndAttack()).State;
        return Apply(state, p, new EndTurn()).State;
    }
}
