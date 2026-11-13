using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GR-G-05: initiale Setzrunde.</summary>
public class InitialPlacementTests
{
    [Fact]
    public void GR_G05_FirstPlayerOfTurnOrderPlacesFirst()
    {
        var state = NewGame(3);

        Assert.Equal(GamePhase.InitialPlacement, state.Phase);
        Assert.Equal(state.TurnOrder[0], state.CurrentPlayer);
        Assert.Equal(1, state.PlacementQuota);
    }

    [Fact]
    public void GR_G05_PlacingOneArmyPassesToNextPlayer()
    {
        var state = NewGame(3);
        var p = state.CurrentPlayer;
        var target = FirstOwned(state, p);

        var outcome = Apply(state, p, new PlaceArmies(target, 1));

        Assert.Equal(2, outcome.State.Territories[target].Armies);
        Assert.Equal(state.Players[p].ArmiesToPlace - 1, outcome.State.Players[p].ArmiesToPlace);
        Assert.Equal(state.TurnOrder[1], outcome.State.CurrentPlayer);
        Assert.Equal(state.Version + 1, outcome.State.Version);
        Assert.Equal(new ArmiesPlaced(p, target, 1, 2), outcome.Events[0]);
        Assert.Equal(new PlacementTurnStarted(state.TurnOrder[1], 1), outcome.Events[1]);
    }

    [Fact]
    public void GR_G05_RoundRobinFollowsTurnOrderAndWraps()
    {
        var state = NewGame(4);
        var seen = new List<int>();

        for (var i = 0; i < 8; i++)
        {
            seen.Add(state.CurrentPlayer);
            state = Apply(state, state.CurrentPlayer, new PlaceArmies(FirstOwned(state, state.CurrentPlayer), 1)).State;
        }

        Assert.Equal([.. state.TurnOrder, .. state.TurnOrder], seen);
    }

    [Fact]
    public void GR_G05_PlayersWithoutRemainingArmiesAreSkipped()
    {
        // 4 Spieler: die ersten beiden haben 11 Länder (19 Rest), die letzten beiden 10 Länder (20 Rest).
        var state = NewGame(4);
        var order = state.TurnOrder;
        Assert.Equal([19, 19, 20, 20], order.Select(p => state.Players[p].ArmiesToPlace));

        // 19 volle Runden: danach haben nur noch die letzten beiden je 1 Einheit.
        for (var i = 0; i < 19 * 4; i++)
        {
            state = Apply(state, state.CurrentPlayer, new PlaceArmies(FirstOwned(state, state.CurrentPlayer), 1)).State;
        }

        Assert.Equal(order[2], state.CurrentPlayer);
        state = Apply(state, order[2], new PlaceArmies(FirstOwned(state, order[2]), 1)).State;
        Assert.Equal(order[3], state.CurrentPlayer); // order[0] und order[1] übersprungen
        Assert.Equal(GamePhase.InitialPlacement, state.Phase);
    }

    [Fact]
    public void GR_G05_CompletionStartsTurnOneForFirstPlayerWithReinforcements()
    {
        var setup = NewGame(3);
        var before = setup;
        var state = setup;
        GameEvent[] lastEvents = [];

        while (state.Phase == GamePhase.InitialPlacement)
        {
            var o = Apply(state, state.CurrentPlayer, new PlaceArmies(FirstOwned(state, state.CurrentPlayer), state.PlacementQuota));
            state = o.State;
            lastEvents = [.. o.Events];
        }

        Assert.Equal(GamePhase.Reinforce, state.Phase);
        Assert.Equal(1, state.Turn);
        Assert.Equal(state.TurnOrder[0], state.CurrentPlayer);
        Assert.All(before.Players, p => Assert.Equal(p.StartingArmies, state.ArmiesOnBoard(p.Id)));
        Assert.Contains(new InitialPlacementCompleted(), lastEvents);
        Assert.Contains(lastEvents, e => e is TurnStarted { Turn: 1 } t && t.PlayerId == state.CurrentPlayer);

        var expected = Reinforcement.Calculate(Map, state, state.CurrentPlayer);
        Assert.Equal(expected.Total, state.PlacementQuota);
        Assert.Equal(expected.Total, state.Players[state.CurrentPlayer].ArmiesToPlace);
    }

    [Fact]
    public void GR_G05_EachAcceptedActionIncrementsVersionByOne()
    {
        var state = NewGame(2);
        var start = state.Version;
        var actions = 0;

        while (state.Phase == GamePhase.InitialPlacement)
        {
            state = Apply(state, state.CurrentPlayer, new PlaceArmies(FirstOwned(state, state.CurrentPlayer), 1)).State;
            actions++;
        }

        Assert.Equal(38, actions); // 2 × (40 − 21)
        Assert.Equal(start + actions, state.Version);
    }

    [Fact]
    public void GR_G05_PerTurnOptionAllowsSplittingAcrossTerritories()
    {
        var state = NewGame(3, rules: RuleSet.Classic with { InitialPlacementPerTurn = 3 });
        var p = state.CurrentPlayer;
        var owned = state.Territories.Where(kv => kv.Value.Owner == p).Select(kv => kv.Key).Take(2).ToArray();
        Assert.Equal(3, state.PlacementQuota);

        state = Apply(state, p, new PlaceArmies(owned[0], 2)).State;
        Assert.Equal(p, state.CurrentPlayer);
        Assert.Equal(1, state.PlacementQuota);

        state = Apply(state, p, new PlaceArmies(owned[1], 1)).State;
        Assert.NotEqual(p, state.CurrentPlayer);
        Assert.Equal(3, state.PlacementQuota);
    }

    [Fact]
    public void GR_G05_QuotaIsCappedByRemainingArmies()
    {
        // 2 Spieler mit je 19 Rest und 5 je Runde: nach drei Runden (15) bleiben 4 → Quote 4.
        var state = NewGame(2, rules: RuleSet.Classic with { InitialPlacementPerTurn = 5 });
        for (var i = 0; i < 6; i++)
        {
            state = Apply(state, state.CurrentPlayer, new PlaceArmies(FirstOwned(state, state.CurrentPlayer), 5)).State;
        }

        Assert.Equal(4, state.PlacementQuota);
    }

    [Fact]
    public void GR_G05_PerTurnOptionEndsCorrectlyWithUnequalRemainders()
    {
        // 4 Spieler mit Rest 19/19/20/20 und 3 je Runde: nach 6 Runden (18) bleiben 1/1/2/2,
        // die letzte Runde setzt genau diese Reste; danach beginnt Zug 1.
        var state = NewGame(4, rules: RuleSet.Classic with { InitialPlacementPerTurn = 3 });
        var order = state.TurnOrder;
        for (var i = 0; i < 6 * 4; i++)
        {
            state = Apply(state, state.CurrentPlayer, new PlaceArmies(FirstOwned(state, state.CurrentPlayer), 3)).State;
        }

        var quotas = new List<int>();
        while (state.Phase == GamePhase.InitialPlacement)
        {
            quotas.Add(state.PlacementQuota);
            state = Apply(state, state.CurrentPlayer, new PlaceArmies(FirstOwned(state, state.CurrentPlayer), state.PlacementQuota)).State;
        }

        Assert.Equal([1, 1, 2, 2], quotas);
        Assert.Equal(GamePhase.Reinforce, state.Phase);
        Assert.Equal(order[0], state.CurrentPlayer);
    }

    [Fact]
    public void GR_G05_FullPlacementIsDeterministic()
    {
        var a = CompleteInitialPlacement(NewGame(4, 99));
        var b = CompleteInitialPlacement(NewGame(4, 99));

        Assert.True(a.ContentEquals(b));
    }
}
