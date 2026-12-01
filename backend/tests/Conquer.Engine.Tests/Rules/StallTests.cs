using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GR-S-11 … GR-S-13 (E-25, E-30, E-31, ADR-0007): Zwangszugende und Aufgabe eines hängenden KI-Sitzes.</summary>
public sealed class StallTests
{
    // Seats(3): 0 Mensch, 1 KI, 2 Mensch
    private const int Ai = 1;

    private static ActionOutcome Force(GameState state)
    {
        var result = GameRules.ApplySystem(Map, state, new ForceEndTurn());
        Assert.True(result.IsSuccess, result.Error?.Code + ": " + result.Error?.Message);
        return result.Value;
    }

    /// <summary>Menschen spielen einen leeren Zug (alles aufs erste Land, kein Angriff), die KI wird zwangsbeendet.</summary>
    private static GameState Step(GameState state)
    {
        var p = state.CurrentPlayer;
        if (state.Players[p].Kind == SeatKind.Ai)
        {
            return Force(state).State;
        }

        state = Apply(state, p, new PlaceArmies(FirstOwned(state, p), state.PlacementQuota)).State;
        if (state.Phase == GamePhase.Attack)
        {
            state = Apply(state, p, new EndAttack()).State;
            state = Apply(state, p, new EndTurn()).State;
        }

        return state;
    }

    private static GameState UntilCurrentIs(GameState state, int player)
    {
        for (var guard = 0; state.CurrentPlayer != player; guard++)
        {
            Assert.True(guard < 200);
            state = Step(state);
        }

        return state;
    }

    [Fact]
    public void GR_S11_OnlyForAiSeats()
    {
        var state = UntilCurrentIs(CompleteInitialPlacement(NewGame(3)), 0);

        var result = GameRules.ApplySystem(Map, state, new ForceEndTurn());

        Assert.Equal(ActionErrors.NotAiSeat, result.Error?.Code);
    }

    [Fact]
    public void GR_S11_ReinforcementsArePlacedRoundRobinAndTheTurnEnds()
    {
        var state = UntilCurrentIs(CompleteInitialPlacement(NewGame(3)), Ai);
        Assert.Equal(GamePhase.Reinforce, state.Phase);
        var quota = state.PlacementQuota;
        var before = state.ArmiesOnBoard(Ai);
        var own = state.Territories.Where(kv => kv.Value.Owner == Ai).Select(kv => kv.Key).ToList();

        var outcome = Force(state);
        var next = outcome.State;

        Assert.Equal(before + quota, next.ArmiesOnBoard(Ai));
        Assert.Equal(0, next.Players[Ai].ArmiesToPlace);
        // reihum je 1 in ID-Reihenfolge: die ersten <quota> eigenen Länder erhalten je 1 (quota < Länderzahl)
        Assert.Equal(own.Take(quota), outcome.Events.OfType<ArmiesPlaced>().Select(e => e.TerritoryId));
        Assert.Contains(outcome.Events, e => e is TurnForceEnded { PlayerId: Ai, StalledTurns: 1 });
        Assert.NotEqual(Ai, next.CurrentPlayer);
        Assert.Equal(GamePhase.Reinforce, next.Phase);
        Assert.Equal(state.Version + 1, next.Version);
        Assert.Equal(1, next.Players[Ai].StalledTurns);
    }

    [Fact]
    public void GR_S11_OpenOccupationStaysAtTheMinimumAndTheCardIsDrawn()
    {
        var state = UntilCurrentIs(CompleteInitialPlacement(NewGame(3)), Ai);
        var target = state.Territories.First(kv => kv.Value.Owner != Ai).Key;
        var source = Map.NeighborsOf(target)[0];
        state = state with
        {
            Phase = GamePhase.Occupy,
            PlacementQuota = 0,
            Players = state.Players.SetItem(Ai, state.Players[Ai] with { ArmiesToPlace = 0 }),
            Territories = state.Territories.SetItem(source, new TerritoryState(Ai, 5)).SetItem(target, new TerritoryState(Ai, 2)),
            Occupation = new PendingOccupation(source, target, 2, 4),
            ConqueredThisTurn = true,
        };
        var hand = state.Hands[Ai].Length;

        var next = Force(state).State;

        Assert.Null(next.Occupation);
        Assert.Equal((5, 2), (next.Territories[source].Armies, next.Territories[target].Armies));
        Assert.Equal(hand + 1, next.Hands[Ai].Length); // GR-A-07
    }

    [Fact]
    public void GR_S11_ANormalTurnResetsTheCounter()
    {
        var state = UntilCurrentIs(CompleteInitialPlacement(NewGame(3)), Ai);
        state = UntilCurrentIs(Force(state).State, Ai);
        Assert.Equal(1, state.Players[Ai].StalledTurns);

        state = Apply(state, Ai, new PlaceArmies(FirstOwned(state, Ai), state.PlacementQuota)).State;
        state = Apply(state, Ai, new EndAttack()).State;
        state = Apply(state, Ai, new EndTurn()).State;

        Assert.Equal(0, state.Players[Ai].StalledTurns);
    }

    [Fact]
    public void GR_S12_TheFourthForcedEndInARowResignsAndTheSeatIsSkipped()
    {
        var state = CompleteInitialPlacement(NewGame(3));
        for (var i = 1; i <= 3; i++)
        {
            state = UntilCurrentIs(state, Ai);
            state = Force(state).State;
            Assert.Equal((i, false), (state.Players[Ai].StalledTurns, state.Players[Ai].Resigned));
        }

        state = UntilCurrentIs(state, Ai);
        var territories = state.TerritoryCount(Ai);
        var outcome = Force(state);
        state = outcome.State;

        Assert.True(state.Players[Ai].Resigned);
        Assert.Contains(outcome.Events, e => e is PlayerResigned { PlayerId: Ai });
        Assert.Equal(territories, state.TerritoryCount(Ai)); // passive Armee bleibt stehen
        Assert.NotEqual(GamePhase.GameOver, state.Phase);
        for (var i = 0; i < 6; i++)
        {
            Assert.NotEqual(Ai, state.CurrentPlayer);
            state = Step(state);
        }
    }

    [Fact]
    public void GR_S13_TheLastActiveSeatWinsAtOnce()
    {
        var state = CompleteInitialPlacement(NewGame(2)); // 0 Mensch, 1 KI
        for (var i = 0; i < StallRules.ResignAfter; i++)
        {
            state = Force(UntilCurrentIs(state, Ai)).State;
        }

        Assert.Equal(GamePhase.GameOver, state.Phase);
        Assert.Equal(0, state.Winner);
        Assert.True(state.Players[Ai].Resigned);
    }

    [Fact]
    public void GR_S11_InTheSetupEachPlacementStepCountsAndAResignedSeatPlacesAllAndSkipsTurnOne()
    {
        // Setzrunde: jeder Setzschritt der KI wird erzwungen; beim 4. gibt sie auf und setzt den Rest automatisch
        var state = NewGame(3);
        var total = state.Players[Ai].StartingArmies;
        var forced = 0;
        while (state.Phase == GamePhase.InitialPlacement && !state.Players[Ai].Resigned)
        {
            if (state.CurrentPlayer == Ai)
            {
                forced++;
            }

            state = Step(state);
        }

        Assert.Equal(StallRules.ResignAfter, forced);
        Assert.True(state.Players[Ai].Resigned);
        Assert.Equal(0, state.Players[Ai].ArmiesToPlace);
        Assert.Equal(total, state.ArmiesOnBoard(Ai));

        state = CompleteInitialPlacement(state);
        Assert.Equal(1, state.Turn);
        Assert.NotEqual(Ai, state.CurrentPlayer);
    }

    [Fact]
    public void GR_S12_AResignedSeatCannotFulfilItsMission()
    {
        var state = CompleteInitialPlacement(NewGame(3, 7, RuleSet.Classic with { Victory = VictoryRule.Missions }));
        var territoriesMission = Map.Missions.OfType<Conquer.Engine.Maps.TerritoriesMission>().First(m => m.MinArmiesEach == 1);
        var holder = WithOwner(state, Ai, state.Territories.Keys) with
        {
            Missions = state.Missions.SetItem(Ai, new MissionAssignment(territoriesMission.Id, false)),
        };
        Assert.True(MissionRules.IsFulfilled(Map, holder, Ai));

        var resigned = holder with { Players = holder.Players.SetItem(Ai, holder.Players[Ai] with { Resigned = true }) };

        Assert.False(MissionRules.IsFulfilled(Map, resigned, Ai));
    }

    [Fact]
    public void GR_S11_ForcedTradeIsSkippedTheArmiesArePlacedAndTheHandStays()
    {
        var state = UntilCurrentIs(CompleteInitialPlacement(NewGame(3)), Ai);
        var cards = state.DrawPile.Take(6).ToArray();
        state = WithHand(state, Ai, cards) with
        {
            Phase = GamePhase.ForcedTrade,
            PlacementQuota = 3,
            Players = state.Players.SetItem(Ai, state.Players[Ai] with { ArmiesToPlace = 3 }),
        };
        var before = state.ArmiesOnBoard(Ai);

        var next = Force(state).State;

        Assert.Equal(before + 3, next.ArmiesOnBoard(Ai));
        Assert.Equal(cards, next.Hands[Ai].ToArray());
        Assert.NotEqual(Ai, next.CurrentPlayer);
    }

    [Fact]
    public void GR_S11_AutomaticPlacementCountsForTheMissionOfTheStalledSeat()
    {
        var state = UntilCurrentIs(CompleteInitialPlacement(NewGame(3, 7, RuleSet.Classic with { Victory = VictoryRule.Missions })), Ai);
        var mission = Map.Missions.OfType<Conquer.Engine.Maps.TerritoriesMission>().First(m => m.MinArmiesEach == 1);
        state = WithOwner(state, Ai, state.Territories.Keys.Take(mission.Count)) with
        {
            Missions = state.Missions.SetItem(Ai, new MissionAssignment(mission.Id, false)),
        };

        var outcome = Force(state);

        Assert.Equal((GamePhase.GameOver, Ai), (outcome.State.Phase, outcome.State.Winner));
        Assert.Contains(outcome.Events, e => e is MissionsRevealed);
    }

    [Fact]
    public void ApplySystem_IsRejectedAfterTheGameEnded()
    {
        var state = CompleteInitialPlacement(NewGame(2)) with { Phase = GamePhase.GameOver, Winner = 0 };

        Assert.Equal(ActionErrors.GameOver, GameRules.ApplySystem(Map, state, new ForceEndTurn()).Error?.Code);
    }

    [Fact]
    public void GR_S12_ClientActionsDoNotIncludeSystemActions()
    {
        Assert.False(typeof(GameAction).IsAssignableFrom(typeof(ForceEndTurn)));
    }

    [Fact]
    public void Canonical_DefaultPlayerLineIsUnchangedAndStallFieldsAppearWhenSet()
    {
        var state = NewGame(3);
        var players = state.ToCanonicalString().Split('\n').Where(l => l.StartsWith("player=", StringComparison.Ordinal)).ToList();
        Assert.All(players, l => Assert.Equal(5, l.Count(c => c == ','))); // Format wie bisher

        var stalled = state with { Players = state.Players.SetItem(Ai, state.Players[Ai] with { StalledTurns = 2 }) };

        Assert.Contains(",2,False\n", stalled.ToCanonicalString());
        Assert.False(state.ContentEquals(stalled));
    }
}
