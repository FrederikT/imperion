using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Randomness;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GAME_RULES §5: GR-A-01 … GR-A-06, Ende der Angriffsphase.</summary>
public class AttackTests
{
    private const string Source = "alaska";
    private const string Target = "kamchatka";

    /// <summary>Angriffsphase mit Alaska (Angreifer, <paramref name="attackers"/>) gegen Kamtschatka (Verteidiger).</summary>
    private static (GameState State, int Attacker, int Defender) Duel(int attackers, int defenders)
    {
        var state = InAttackPhase(3);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        return (Arrange(state, (Source, p, attackers), (Target, q, defenders)), p, q);
    }

    private static string Rejected(GameState state, int player, GameAction action, IRandomSource? random = null)
    {
        var before = state.ToCanonicalString();
        var result = random is null ? GameRules.Apply(Map, state, player, action) : GameRules.Apply(Map, state, player, action, random);
        Assert.False(result.IsSuccess);
        Assert.Equal(before, state.ToCanonicalString());
        return result.Error!.Code;
    }

    // ---------------------------------------------------------------- GR-A-01

    [Fact]
    public void GR_A01_RejectsAttackFromForeignTerritory()
    {
        var (s, p, q) = Duel(5, 3);
        s = Arrange(s, ("alberta", q, 5));

        Assert.Equal(ActionErrors.NotOwner, Rejected(s, p, new Attack("alberta", Source, 1)));
    }

    [Fact]
    public void GR_A01_RejectsAttackOnOwnTerritory()
    {
        var (s, p, _) = Duel(5, 3);
        s = Arrange(s, ("alberta", p, 2));

        Assert.Equal(ActionErrors.OwnTarget, Rejected(s, p, new Attack(Source, "alberta", 1)));
    }

    [Fact]
    public void GR_A01_RejectsAttackOnNonNeighbor()
    {
        var (s, p, q) = Duel(5, 3);
        s = Arrange(s, ("greenland", q, 2));

        Assert.Equal(ActionErrors.NotAdjacent, Rejected(s, p, new Attack(Source, "greenland", 1)));
    }

    [Fact]
    public void GR_A01_RejectsAttackWithOneArmy()
    {
        var (s, p, _) = Duel(1, 3);

        Assert.Equal(ActionErrors.TooFewArmies, Rejected(s, p, new Attack(Source, Target, 1)));
    }

    [Fact]
    public void GR_A01_RejectsUnknownTerritoriesWrongPlayerAndWrongPhase()
    {
        var (s, p, q) = Duel(5, 3);

        Assert.Equal(ActionErrors.UnknownTerritory, Rejected(s, p, new Attack("atlantis", Target, 1)));
        Assert.Equal(ActionErrors.UnknownTerritory, Rejected(s, p, new Attack(Source, null!, 1)));
        Assert.Equal(ActionErrors.NotYourTurn, Rejected(s, q, new Attack(Target, Source, 1)));

        var reinforce = CompleteInitialPlacement(NewGame(3));
        Assert.Equal(ActionErrors.WrongPhase, Rejected(reinforce, reinforce.CurrentPlayer, new Attack(Source, Target, 1)));
    }

    // ---------------------------------------------------------------- GR-A-02

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(10, 3)]
    public void GR_A02_AttackerDiceLimitedByArmies(int armies, int maxDice)
    {
        var (s, p, _) = Duel(armies, 3);

        Assert.Equal(maxDice, Combat.MaxAttackDice(armies));
        Assert.Equal(ActionErrors.InvalidDice, Rejected(s, p, new Attack(Source, Target, maxDice + 1)));
        Assert.Equal(ActionErrors.InvalidDice, Rejected(s, p, new Attack(Source, Target, 0)));

        var faces = Enumerable.Repeat(1, maxDice).Concat([6, 6]).ToArray(); // Verteidiger hat 3 → 2 Würfel
        var outcome = ApplyWithDice(s, p, new Attack(Source, Target, maxDice), faces);
        Assert.Equal(maxDice, Assert.Single(outcome.Events.OfType<DiceRolled>()).AttackerDice.Length);
    }

    // ---------------------------------------------------------------- GR-A-03

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(7, 2)]
    public void GR_A03_DefenderRollsMaximumAutomatically(int defenders, int expectedDice)
    {
        var (s, p, _) = Duel(4, defenders);
        int[] faces = [1, 1, 1, .. Enumerable.Repeat(6, expectedDice)];

        var outcome = ApplyWithDice(s, p, new Attack(Source, Target, 3), faces); // verbraucht exakt diese Würfel

        Assert.Equal(expectedDice, Assert.Single(outcome.Events.OfType<DiceRolled>()).DefenderDice.Length);
    }

    [Fact]
    public void GR_A03_ActionCannotCarryDefenderChoice()
    {
        // ADR-0005: Die Aktion hat nur Quelle, Ziel und Angreiferwürfel.
        var properties = typeof(Attack).GetProperties().Select(x => x.Name).Where(n => n != "EqualityContract").Order();

        Assert.Equal(["Dice", "From", "To"], properties);
    }

    // ---------------------------------------------------------------- GR-A-04

    [Theory]
    [InlineData(new[] { 6, 5, 3 }, new[] { 6, 2 }, 1, 1)] // 6:6 Gleichstand → Verteidiger, 5:2 → Angreifer
    [InlineData(new[] { 3, 6, 5 }, new[] { 2, 6 }, 1, 1)] // unsortiert, gleiches Ergebnis
    [InlineData(new[] { 6, 6 }, new[] { 5, 5 }, 0, 2)]
    [InlineData(new[] { 4, 4, 4 }, new[] { 4, 4 }, 2, 0)] // nur Gleichstände
    [InlineData(new[] { 1 }, new[] { 1 }, 1, 0)]
    [InlineData(new[] { 2 }, new[] { 1 }, 0, 1)]
    [InlineData(new[] { 5, 4, 3 }, new[] { 4 }, 0, 1)] // nur ein Vergleich
    [InlineData(new[] { 6 }, new[] { 5, 6 }, 1, 0)]  // höchster Verteidigerwürfel zählt
    public void GR_A04_DiceComparedPairwiseTieGoesToDefender(int[] attacker, int[] defender, int attackerLosses, int defenderLosses)
    {
        var round = Combat.Resolve(attacker, defender);

        Assert.Equal(attackerLosses, round.AttackerLosses);
        Assert.Equal(defenderLosses, round.DefenderLosses);
        Assert.Equal(attacker.OrderDescending(), round.AttackerDice);
        Assert.Equal(defender.OrderDescending(), round.DefenderDice);
    }

    [Fact]
    public void GR_A04_LossesAreAppliedToBothTerritories()
    {
        var (s, p, q) = Duel(6, 4);

        var outcome = ApplyWithDice(s, p, new Attack(Source, Target, 3), 6, 5, 3, 6, 2);

        Assert.Equal(new TerritoryState(p, 5), outcome.State.Territories[Source]);
        Assert.Equal(new TerritoryState(q, 3), outcome.State.Territories[Target]);
        var rolled = Assert.Single(outcome.Events.OfType<DiceRolled>());
        Assert.Equal((p, q, 1, 1), (rolled.AttackerId, rolled.DefenderId, rolled.AttackerLosses, rolled.DefenderLosses));
        Assert.Equal([6, 5, 3], rolled.AttackerDice.ToArray());
        Assert.Equal([6, 2], rolled.DefenderDice.ToArray());
    }

    [Fact]
    public void GR_A04_ThreeVersusTwoMatchesTheoreticalOdds()
    {
        // Exakte Wahrscheinlichkeiten 3 gegen 2: Verteidiger verliert 2: 2890/7776, je 1: 2611/7776, Angreifer verliert 2: 2275/7776
        var random = new SeededRandomSource(424242);
        const int rounds = 60_000;
        var counts = new int[3];
        for (var i = 0; i < rounds; i++)
        {
            counts[Combat.Roll(random, 3, 2).DefenderLosses]++;
        }

        Assert.InRange(counts[2] / (double)rounds, 2890 / 7776.0 - 0.01, 2890 / 7776.0 + 0.01);
        Assert.InRange(counts[1] / (double)rounds, 2611 / 7776.0 - 0.01, 2611 / 7776.0 + 0.01);
        Assert.InRange(counts[0] / (double)rounds, 2275 / 7776.0 - 0.01, 2275 / 7776.0 + 0.01);
    }

    [Fact]
    public void GR_A04_OneVersusOneMatchesTheoreticalOdds()
    {
        var random = new SeededRandomSource(7);
        const int rounds = 60_000;
        var wins = Enumerable.Range(0, rounds).Count(_ => Combat.Roll(random, 1, 1).DefenderLosses == 1);

        Assert.InRange(wins / (double)rounds, 15 / 36.0 - 0.01, 15 / 36.0 + 0.01);
    }

    [Theory]
    [InlineData(new int[0], new[] { 1 })]
    [InlineData(new[] { 1, 1, 1, 1 }, new[] { 1 })]
    [InlineData(new[] { 1 }, new[] { 1, 1, 1 })]
    [InlineData(new[] { 7 }, new[] { 1 })]
    [InlineData(new[] { 1 }, new[] { 0 })]
    public void GR_A04_InvalidDiceAreAProgrammingError(int[] attacker, int[] defender)
    {
        Assert.Throws<ArgumentException>(() => Combat.Resolve(attacker, defender));
    }

    // ---------------------------------------------------------------- GR-A-05

    [Fact]
    public void GR_A05_AttacksCanBeRepeatedAndRetargeted()
    {
        var (s, p, q) = Duel(10, 5);
        s = Arrange(s, ("alberta", q, 3));

        s = ApplyWithDice(s, p, new Attack(Source, Target, 3), 1, 1, 1, 6, 6).State; // Angreifer verliert 2
        s = ApplyWithDice(s, p, new Attack(Source, Target, 3), 6, 6, 1, 1, 1).State; // Verteidiger verliert 2
        s = ApplyWithDice(s, p, new Attack(Source, "alberta", 3), 6, 6, 1, 1, 1).State;

        Assert.Equal(GamePhase.Attack, s.Phase);
        Assert.Equal(8, s.Territories[Source].Armies);
        Assert.Equal(3, s.Territories[Target].Armies);
        Assert.Equal(1, s.Territories["alberta"].Armies);
        Assert.False(s.ConqueredThisTurn);
    }

    // ---------------------------------------------------------------- GR-A-06

    [Fact]
    public void GR_A06_ConquestMovesMinimumAndRequiresOccupation()
    {
        var (s, p, q) = Duel(8, 1);

        var outcome = ApplyWithDice(s, p, new Attack(Source, Target, 2), 6, 1, 2);
        var c = outcome.State;

        Assert.Equal(GamePhase.Occupy, c.Phase);
        Assert.Equal(new TerritoryState(p, 2), c.Territories[Target]);   // Mindestzahl = Würfel der letzten Runde
        Assert.Equal(new TerritoryState(p, 6), c.Territories[Source]);
        Assert.Equal(new PendingOccupation(Source, Target, 2, 7), c.Occupation);
        Assert.True(c.ConqueredThisTurn);
        Assert.Contains(new TerritoryConquered(p, q, Source, Target, 2, 7), outcome.Events);
        Assert.Contains(new PhaseChanged(p, GamePhase.Attack, GamePhase.Occupy), outcome.Events);
    }

    [Theory]
    [InlineData(2, 6, 2)]
    [InlineData(5, 3, 5)]
    [InlineData(7, 1, 7)]
    public void GR_A06_OccupyChoosesTotalWithinRange(int total, int sourceAfter, int targetAfter)
    {
        var (s, p, _) = Duel(8, 1);
        s = ApplyWithDice(s, p, new Attack(Source, Target, 2), 6, 1, 2).State;

        var outcome = Apply(s, p, new Occupy(total));

        Assert.Equal(sourceAfter, outcome.State.Territories[Source].Armies);
        Assert.Equal(targetAfter, outcome.State.Territories[Target].Armies);
        Assert.Equal(GamePhase.Attack, outcome.State.Phase);
        Assert.Null(outcome.State.Occupation);
        Assert.True(outcome.State.ConqueredThisTurn);
        Assert.Equal(new ArmiesMoved(p, Source, Target, total), outcome.Events[0]);
        Assert.Equal(8, outcome.State.Territories[Source].Armies + outcome.State.Territories[Target].Armies);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(0)]
    public void GR_A06_OccupyOutsideRangeIsRejected(int total)
    {
        var (s, p, _) = Duel(8, 1);
        s = ApplyWithDice(s, p, new Attack(Source, Target, 2), 6, 1, 2).State;

        Assert.Equal(ActionErrors.InvalidCount, Rejected(s, p, new Occupy(total)));
    }

    [Fact]
    public void GR_A06_NoOtherActionUntilOccupied()
    {
        var (s, p, q) = Duel(8, 1);
        s = Arrange(s, ("alberta", q, 2));
        s = ApplyWithDice(s, p, new Attack(Source, Target, 2), 6, 1, 2).State;

        Assert.Equal(ActionErrors.WrongPhase, Rejected(s, p, new Attack(Source, "alberta", 1), ScriptedRandomSource.Dice()));
        Assert.Equal(ActionErrors.WrongPhase, Rejected(s, p, new EndAttack()));
        Assert.Equal(ActionErrors.WrongPhase, Rejected(s, p, new PlaceArmies(Source, 1)));
        Assert.Equal(ActionErrors.NotYourTurn, Rejected(s, q, new Occupy(2)));
    }

    [Fact]
    public void GR_A06_MaximumDiceConquestWithExactlyFourArmies()
    {
        // 4 Einheiten, 3 Würfel: Mindest- und Höchstzahl sind beide 3, im Quellland bleibt 1.
        var (s, p, _) = Duel(4, 1);

        var c = ApplyWithDice(s, p, new Attack(Source, Target, 3), 6, 6, 6, 1).State;

        Assert.Equal(new PendingOccupation(Source, Target, 3, 3), c.Occupation);
        var done = Apply(c, p, new Occupy(3)).State;
        Assert.Equal((1, 3), (done.Territories[Source].Armies, done.Territories[Target].Armies));
    }

    [Fact]
    public void OccupyOutsideOccupyPhaseIsRejected()
    {
        var (s, p, _) = Duel(8, 1);

        Assert.Equal(ActionErrors.WrongPhase, Rejected(s, p, new Occupy(1)));
    }

    // ---------------------------------------------------------------- Ende der Angriffsphase

    [Fact]
    public void EndAttack_MovesToFortifyAndMayBeUsedWithoutAttacking()
    {
        var (s, p, _) = Duel(5, 3);

        var outcome = Apply(s, p, new EndAttack());

        Assert.Equal(GamePhase.Fortify, outcome.State.Phase);
        Assert.Equal(new PhaseChanged(p, GamePhase.Attack, GamePhase.Fortify), Assert.Single(outcome.Events));
        Assert.Equal(ActionErrors.WrongPhase, Rejected(outcome.State, p, new Attack(Source, Target, 1)));
    }

    [Fact]
    public void EndAttack_RejectedForOtherPlayerAndOutsideAttack()
    {
        var (s, p, q) = Duel(5, 3);

        Assert.Equal(ActionErrors.NotYourTurn, Rejected(s, q, new EndAttack()));
        var reinforce = CompleteInitialPlacement(NewGame(3));
        Assert.Equal(ActionErrors.WrongPhase, Rejected(reinforce, reinforce.CurrentPlayer, new EndAttack()));
    }

    // ---------------------------------------------------------------- Zufall

    [Fact]
    public void Random_PublicApplyAdvancesAndPersistsGeneratorState()
    {
        var (s, p, _) = Duel(5, 3);

        var a = Apply(s, p, new Attack(Source, Target, 3));
        var b = Apply(s, p, new Attack(Source, Target, 3));

        Assert.NotEqual(s.Random, a.State.Random);
        Assert.True(a.State.ContentEquals(b.State)); // gleicher Zustand + gleiche Aktion → gleiches Ergebnis

        var expected = new SeededRandomSource(s.Random);
        var round = Combat.Roll(expected, 3, 2);
        Assert.Equal(expected.State, a.State.Random);
        Assert.Equal(round.AttackerDice.ToArray(), a.Events.OfType<DiceRolled>().Single().AttackerDice.ToArray());
    }

    [Fact]
    public void Random_ValidationHappensBeforeAnyDieIsRolled()
    {
        // Leeres Skript: würfelt die Engine vor der Prüfung, wirft die Quelle und der Test scheitert.
        var (s, p, q) = Duel(5, 3);
        s = Arrange(s, ("alberta", p, 2), ("greenland", q, 2), ("northwest-territory", p, 1));

        Assert.Equal(ActionErrors.InvalidDice, Rejected(s, p, new Attack(Source, Target, 4), ScriptedRandomSource.Dice()));
        Assert.Equal(ActionErrors.NotAdjacent, Rejected(s, p, new Attack(Source, "greenland", 1), ScriptedRandomSource.Dice()));
        Assert.Equal(ActionErrors.OwnTarget, Rejected(s, p, new Attack(Source, "alberta", 1), ScriptedRandomSource.Dice()));
        Assert.Equal(ActionErrors.TooFewArmies, Rejected(s, p, new Attack("northwest-territory", "greenland", 1), ScriptedRandomSource.Dice()));
        Assert.Equal(ActionErrors.NotOwner, Rejected(s, p, new Attack(Target, Source, 1), ScriptedRandomSource.Dice()));
        Assert.Equal(ActionErrors.NotYourTurn, Rejected(s, q, new Attack(Target, Source, 1), ScriptedRandomSource.Dice()));
    }

    [Fact]
    public void Random_RejectedActionDoesNotConsumeRandomness()
    {
        var (s, p, _) = Duel(5, 3);

        var result = GameRules.Apply(Map, s, p, new Attack(Source, Target, 4));

        Assert.False(result.IsSuccess);
        var next = Apply(s, p, new Attack(Source, Target, 3)).State;
        var expected = new SeededRandomSource(s.Random);
        Combat.Roll(expected, 3, 2);
        Assert.Equal(expected.State, next.Random);
    }
}
