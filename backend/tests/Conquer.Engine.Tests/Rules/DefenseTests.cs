using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GR-A-08 (E-28, ADR-0005 Nachtrag, ADR-0007): manuelle Verteidigerwahl.</summary>
public sealed class DefenseTests
{
    private const string Source = "alaska";
    private const string Target = "kamchatka";

    private static readonly RuleSet Manual = RuleSet.Classic with { DefenderDice = DefenderDiceRule.Manual };

    /// <summary>Angriffsphase, Alaska (Angreifer) gegen Kamtschatka (Verteidiger der Art <paramref name="defenderKind"/>).</summary>
    private static (GameState State, int Attacker, int Defender) Duel(int attackers, int defenders, SeatKind defenderKind = SeatKind.Human, RuleSet? rules = null)
    {
        var state = InAttackPhase(3);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        state = Arrange(state, (Source, p, attackers), (Target, q, defenders)) with
        {
            Rules = rules ?? Manual,
            Players = state.Players.SetItem(q, state.Players[q] with { Kind = defenderKind }),
        };
        return (state, p, q);
    }

    private static ActionOutcome Ok(EngineResult<ActionOutcome> result)
    {
        Assert.True(result.IsSuccess, result.Error?.Code + ": " + result.Error?.Message);
        return result.Value;
    }

    [Fact]
    public void GR_A08_AttackOnAHumanWaitsWithoutRolling()
    {
        var (s, p, q) = Duel(5, 3);

        var outcome = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 3)));

        Assert.Equal(GamePhase.AwaitDefense, outcome.State.Phase);
        Assert.Equal(new PendingAttack(Source, Target, 3, q), outcome.State.PendingAttack);
        Assert.Contains(outcome.Events, e => e is DefenseRequested { AttackerDice: 3 } d && d.DefenderId == q);
        Assert.DoesNotContain(outcome.Events, e => e is DiceRolled);
        Assert.Equal((5, 3), (outcome.State.Territories[Source].Armies, outcome.State.Territories[Target].Armies));
        Assert.Equal(s.Random, outcome.State.Random); // noch nicht gewürfelt
        Assert.Contains("pendingAttack=alaska,kamchatka,3,", outcome.State.ToCanonicalString());
    }

    [Theory]
    [InlineData(SeatKind.Ai, 3)]
    [InlineData(SeatKind.Neutral, 3)]
    [InlineData(SeatKind.Human, 1)] // keine echte Wahl
    public void GR_A08_AiNeutralAndSingleArmyDefendAutomatically(SeatKind kind, int defenders)
    {
        var (s, p, _) = Duel(5, defenders, kind);

        var outcome = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 3), ScriptedRandomSource.Dice(Enumerable.Repeat(6, 3 + Math.Min(2, defenders)).ToArray())));

        Assert.Contains(outcome.Events, e => e is DiceRolled d && d.DefenderDice.Length == Math.Min(2, defenders));
        Assert.NotEqual(GamePhase.AwaitDefense, outcome.State.Phase);
    }

    [Fact]
    public void GR_A08_ResignedHumanDefendsAutomatically()
    {
        var (s, p, q) = Duel(5, 3);
        s = s with { Players = s.Players.SetItem(q, s.Players[q] with { Resigned = true }) };

        var outcome = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 1), ScriptedRandomSource.Dice(1, 6, 6)));

        Assert.Contains(outcome.Events, e => e is DiceRolled);
    }

    [Fact]
    public void GR_A08_TheChoiceIsCheckedForPlayerPhaseAndDice()
    {
        var (s, p, q) = Duel(5, 3);
        Assert.Equal(ActionErrors.WrongPhase, GameRules.Apply(Map, s, q, new ChooseDefense(1)).Error?.Code);

        var waiting = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 2))).State;

        Assert.Equal(ActionErrors.NotDefender, GameRules.Apply(Map, waiting, p, new ChooseDefense(1)).Error?.Code);
        Assert.Equal(ActionErrors.InvalidDice, GameRules.Apply(Map, waiting, q, new ChooseDefense(0)).Error?.Code);
        Assert.Equal(ActionErrors.InvalidDice, GameRules.Apply(Map, waiting, q, new ChooseDefense(3)).Error?.Code);
        Assert.Equal(ActionErrors.WrongPhase, GameRules.Apply(Map, waiting, p, new EndAttack()).Error?.Code);
        Assert.Equal(ActionErrors.WrongPhase, GameRules.Apply(Map, waiting, p, new Attack(Source, Target, 1)).Error?.Code);
    }

    [Fact]
    public void GR_A08_ChoosingTwoRollsExactlyLikeTheAutomaticDefence()
    {
        var (s, p, q) = Duel(5, 3);
        var automatic = Ok(GameRules.Apply(Map, s with { Rules = RuleSet.Classic }, p, new Attack(Source, Target, 3))).State;

        var waiting = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 3))).State;
        var chosen = Ok(GameRules.Apply(Map, waiting, q, new ChooseDefense(2)));

        Assert.Equal(GamePhase.Attack, chosen.State.Phase);
        Assert.Null(chosen.State.PendingAttack);
        Assert.Equal(automatic.Territories, chosen.State.Territories);
        Assert.Equal(automatic.Random, chosen.State.Random);
        Assert.Equal(s.Version + 2, chosen.State.Version);
        Assert.IsType<PhaseChanged>(chosen.Events[0]);
        Assert.Contains(chosen.Events, e => e is DiceRolled { DefenderDice.Length: 2 });
    }

    [Fact]
    public void GR_A08_OneDieIsRolledWhenTheDefenderChoosesOne()
    {
        var (s, p, q) = Duel(5, 3);
        var waiting = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 3))).State;

        var chosen = Ok(GameRules.Apply(Map, waiting, q, new ChooseDefense(1), ScriptedRandomSource.Dice(6, 5, 4, 3)));

        var roll = Assert.Single(chosen.Events.OfType<DiceRolled>());
        Assert.Equal([3], roll.DefenderDice.ToArray());
        Assert.Equal((5, 2), (chosen.State.Territories[Source].Armies, chosen.State.Territories[Target].Armies));
    }

    [Fact]
    public void GR_A08_TheTimeoutRollsTheMaximum()
    {
        var (s, p, _) = Duel(5, 3);
        Assert.Equal(ActionErrors.WrongPhase, GameRules.ApplySystem(Map, s, new ResolveDefense()).Error?.Code);
        var waiting = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 2))).State;

        var resolved = Ok(GameRules.ApplySystem(Map, waiting, new ResolveDefense()));

        Assert.Contains(resolved.Events, e => e is DiceRolled { DefenderDice.Length: 2 });
        Assert.Equal(GamePhase.Attack, resolved.State.Phase);
    }

    [Fact]
    public void GR_A08_AConquestAfterTheChoiceOpensTheOccupationAndCountsForTheAttackersMission()
    {
        var (s, p, q) = Duel(5, 2, rules: Manual with { Victory = VictoryRule.Missions });
        var mission = Map.Missions.OfType<TerritoriesMission>().First(m => m.MinArmiesEach == 1);
        // Angreifer hält genau Count − 1 Länder (Alaska und Count − 2 weitere), alles andere der Verteidiger
        var others = s.Territories.Keys.Where(t => t != Target && t != Source).ToList();
        s = WithOwner(WithOwner(s, q, others), p, others.Take(mission.Count - 2)) with
        {
            Missions = [.. s.Players.Select(pl => new MissionAssignment(pl.Id == p ? mission.Id : 1, false))],
        };
        var waiting = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 3))).State;

        // 6-6-6 gegen 1-1: Kamtschatka fällt, Angreifer hat dann <Count> Länder
        var outcome = Ok(GameRules.Apply(Map, waiting, q, new ChooseDefense(2), ScriptedRandomSource.Dice(6, 6, 6, 1, 1)));

        Assert.Contains(outcome.Events, e => e is TerritoryConquered);
        Assert.Equal((GamePhase.GameOver, p), (outcome.State.Phase, outcome.State.Winner));
    }

    [Fact]
    public void GR_A08_EliminationAndVictoryAfterTheChooseKeepTheEventOrder()
    {
        var (s, p, q) = Duel(5, 2);
        s = WithOwner(s, p, s.Territories.Keys.Where(t => t != Target));
        var waiting = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 3))).State;

        var outcome = Ok(GameRules.Apply(Map, waiting, q, new ChooseDefense(2), ScriptedRandomSource.Dice(6, 6, 6, 1, 1)));

        Assert.Equal((GamePhase.GameOver, p), (outcome.State.Phase, outcome.State.Winner));
        Assert.Null(outcome.State.PendingAttack);
        Assert.Equal(
            [typeof(PhaseChanged), typeof(DiceRolled), typeof(TerritoryConquered), typeof(PlayerEliminated), typeof(PhaseChanged), typeof(GameWon)],
            outcome.Events.Where(e => e is not CardsTransferred).Select(e => e.GetType()).ToArray());
        Assert.Equal(GamePhase.AwaitDefense, ((PhaseChanged)outcome.Events[0]).From);
        Assert.Equal(GamePhase.GameOver, outcome.Events.OfType<PhaseChanged>().Last().To);
    }

    [Fact]
    public void GR_S11_AForcedTurnEndDropsAnOpenAttackUnrolled()
    {
        var (s, p, _) = Duel(5, 3);
        s = s with { Players = s.Players.SetItem(p, s.Players[p] with { Kind = SeatKind.Ai }) };
        var waiting = Ok(GameRules.Apply(Map, s, p, new Attack(Source, Target, 3))).State;

        var next = Ok(GameRules.ApplySystem(Map, waiting, new ForceEndTurn())).State;

        Assert.Null(next.PendingAttack);
        Assert.NotEqual(p, next.CurrentPlayer);
        Assert.Equal((5, 3), (next.Territories[Source].Armies, next.Territories[Target].Armies));
    }

    [Fact]
    public void Manual_IsSupported()
    {
        Assert.Empty(Manual.Unsupported());
    }
}
