using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>Bewegungsoptionen GR-B-01 (E-3): <c>AdjacentOnce</c> und <c>Unlimited</c> (Legacy), Schritt 14.1.</summary>
public class FortifyOptionTests
{
    /// <summary>Wie <see cref="FortifyTests"/>: Kette Alaska(5) – Nordwest-Territorien – Alberta – Ontario.</summary>
    private static (GameState State, int Player) Chain(FortifyRule rule)
    {
        var state = InFortifyPhase(3);
        state = state with { Rules = state.Rules with { Fortify = rule } };
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        state = Arrange(state, ("alaska", p, 5), ("northwest-territory", p, 1), ("alberta", p, 1), ("ontario", p, 1),
            ("greenland", q, 1), ("quebec", q, 1), ("kamchatka", q, 1), ("western-united-states", q, 1), ("eastern-united-states", q, 1));
        return (state, p);
    }

    private static string Rejected(GameState state, int player, GameAction action)
    {
        var result = GameRules.Apply(Map, state, player, action);
        Assert.False(result.IsSuccess);
        return result.Error!.Code;
    }

    [Fact]
    public void AdjacentOnce_MovesOnlyToANeighborAndEndsTheTurn()
    {
        var (s, p) = Chain(FortifyRule.AdjacentOnce);

        Assert.Equal(ActionErrors.NotAdjacent, Rejected(s, p, new Fortify("alaska", "ontario", 1)));
        var outcome = Apply(s, p, new Fortify("alaska", "alberta", 2));

        Assert.Equal((3, 3), (outcome.State.Territories["alaska"].Armies, outcome.State.Territories["alberta"].Armies));
        Assert.NotEqual(p, outcome.State.CurrentPlayer);
        Assert.Contains(outcome.Events, e => e is TurnEnded);
    }

    [Fact]
    public void Unlimited_AllowsSeveralStepsUntilEndTurn()
    {
        var (s, p) = Chain(FortifyRule.Unlimited);

        Assert.Equal(ActionErrors.NotAdjacent, Rejected(s, p, new Fortify("alaska", "ontario", 1)));
        var first = Apply(s, p, new Fortify("alaska", "alberta", 4));
        Assert.Equal((p, GamePhase.Fortify), (first.State.CurrentPlayer, first.State.Phase));
        Assert.Equal([new ArmiesMoved(p, "alaska", "alberta", 4)], first.Events.ToArray());

        // dieselben Einheiten ziehen weiter (Legacy: Einzelschritte)
        var second = Apply(first.State, p, new Fortify("alberta", "ontario", 4));
        Assert.Equal((1, 1, 5), (second.State.Territories["alaska"].Armies, second.State.Territories["alberta"].Armies,
            second.State.Territories["ontario"].Armies));
        Assert.Equal(p, second.State.CurrentPlayer);

        var ended = Apply(second.State, p, new EndTurn());
        Assert.NotEqual(p, ended.State.CurrentPlayer);
    }

    [Theory]
    [InlineData(FortifyRule.ConnectedOnce)]
    [InlineData(FortifyRule.Unlimited)]
    public void GR_B05_ResumeAttackReturnsToAttackBeforeAnyMove(FortifyRule rule)
    {
        var (s, p) = Chain(rule);

        var outcome = Apply(s, p, new ResumeAttack());

        Assert.Equal((p, GamePhase.Attack), (outcome.State.CurrentPlayer, outcome.State.Phase));
        Assert.Equal([new PhaseChanged(p, GamePhase.Fortify, GamePhase.Attack)], outcome.Events.ToArray());
        Assert.Equal(ActionErrors.WrongPhase, Rejected(outcome.State, p, new ResumeAttack()));
    }

    [Fact]
    public void GR_B05_ResumeAttackIsRejectedAfterAMoveAndResetsNextTurn()
    {
        var (s, p) = Chain(FortifyRule.Unlimited);
        var moved = Apply(s, p, new Fortify("alaska", "alberta", 1)).State;

        Assert.True(moved.FortifiedThisTurn);
        Assert.Equal(ActionErrors.AlreadyMoved, Rejected(moved, p, new ResumeAttack()));
        Assert.Contains("fortified=True", moved.ToCanonicalString(), StringComparison.Ordinal);
        Assert.False(Apply(moved, p, new EndTurn()).State.FortifiedThisTurn);
    }

    [Fact]
    public void AdjacentRuleIsExposedForReuse()
    {
        var (s, p) = Chain(FortifyRule.AdjacentOnce);
        var rule = AdjacentFortifyRule.Instance;

        Assert.True(rule.CanMove(Map, s, p, "alaska", "alberta"));
        Assert.False(rule.CanMove(Map, s, p, "alaska", "ontario"));    // nicht benachbart
        Assert.False(rule.CanMove(Map, s, p, "alaska", "kamchatka"));  // fremd
        Assert.False(rule.CanMove(Map, s, p, "alaska", "alaska"));
        Assert.False(rule.CanMove(Map, s, p, "alaska", "atlantis"));
        Assert.False(rule.CanMove(Map, s, p, null!, "alaska"));
    }

    [Theory]
    [InlineData(FortifyRule.AdjacentOnce)]
    [InlineData(FortifyRule.Unlimited)]
    public void Setup_AcceptsTheFortifyOptions(FortifyRule rule)
    {
        var rules = RuleSet.Classic with { Fortify = rule };

        Assert.Empty(rules.Unsupported());
        Assert.True(GameSetup.Create(Map, Seats(3), rules, 1).IsSuccess);
    }
}
