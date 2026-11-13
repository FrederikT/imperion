using Conquer.Engine.Actions;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>
/// Invarianten des Zustands nach jeder angenommenen Aktion (TEST_STRATEGY: Engine-Property, hier mit festen Seeds).
/// Siehe <see cref="GameState.PlacementQuota"/>.
/// </summary>
public class StateInvariantTests
{
    public static TheoryData<int, ulong, int> Games() => new()
    {
        { 2, 1, 1 }, { 3, 2, 1 }, { 4, 3, 1 }, { 5, 4, 1 }, { 6, 5, 1 },
        { 3, 6, 2 }, { 4, 7, 3 }, { 5, 8, 5 }, { 6, 9, 4 },
    };

    [Theory]
    [MemberData(nameof(Games))]
    public void Invariants_HoldAfterEveryActionThroughFirstReinforcement(int players, ulong seed, int perTurn)
    {
        var state = NewGame(players, seed, RuleSet.Classic with { InitialPlacementPerTurn = perTurn });
        var startingTotal = state.Players.Sum(p => p.StartingArmies);
        AssertInvariants(state);

        var guard = 0;
        while (state.Phase != GamePhase.Attack)
        {
            Assert.True(guard++ < 1000, "kein Fortschritt");
            var p = state.CurrentPlayer;

            // Abwechselnd auf verschiedene eigene Länder und mit Teilmengen setzen
            var owned = state.Territories.Where(kv => kv.Value.Owner == p).Select(kv => kv.Key).ToList();
            var count = Math.Max(1, state.PlacementQuota / 2);
            var next = Apply(state, p, new PlaceArmies(owned[guard % owned.Count], count)).State;

            Assert.Equal(state.Version + 1, next.Version);
            state = next;
            AssertInvariants(state);
        }

        // Nach Setzrunde und erster Verstärkung: Startkontingente + Verstärkung des ersten Spielers stehen auf dem Brett
        var first = state.TurnOrder[0];
        var expectedBoard = startingTotal + Reinforcement.Base(state.TerritoryCount(first)) +
                            Reinforcement.Calculate(Map, state, first).ContinentBonuses.Sum(b => b.Bonus);
        Assert.Equal(expectedBoard, state.Territories.Values.Sum(t => t.Armies));
    }

    private static void AssertInvariants(GameState s)
    {
        // Jedes Land hat einen gültigen Besitzer und mindestens 1 Einheit
        Assert.All(s.Territories.Values, t =>
        {
            Assert.InRange(t.Owner, 0, s.Players.Length - 1);
            Assert.True(t.Armies >= 1);
        });

        var active = s.Players[s.CurrentPlayer];
        switch (s.Phase)
        {
            case GamePhase.InitialPlacement:
                Assert.Equal(0, s.Turn);
                Assert.InRange(s.PlacementQuota, 1, Math.Min(s.Rules.InitialPlacementPerTurn, active.ArmiesToPlace));
                Assert.All(s.Players, p => Assert.Equal(p.StartingArmies, p.ArmiesToPlace + s.ArmiesOnBoard(p.Id)));
                break;
            case GamePhase.Reinforce:
                Assert.True(s.Turn >= 1);
                Assert.True(s.PlacementQuota >= 1);
                Assert.Equal(s.PlacementQuota, active.ArmiesToPlace);
                Assert.All(s.Players.Where(p => p.Id != active.Id), p => Assert.Equal(0, p.ArmiesToPlace));
                break;
            default:
                Assert.Equal(0, s.PlacementQuota);
                Assert.All(s.Players, p => Assert.Equal(0, p.ArmiesToPlace));
                break;
        }
    }
}
