using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GR-S-14 (F-60, E-33): Zugende bei abgelaufenem Zeitlimit.</summary>
public sealed class TurnTimerTests
{
    private static readonly RuleSet Timed = RuleSet.Classic with { TurnTimeLimitMinutes = 2 };

    private static GameState Human(GameState state) =>
        state with { Players = state.Players.SetItem(state.CurrentPlayer, state.Players[state.CurrentPlayer] with { Kind = SeatKind.Human }) };

    private static ActionOutcome Timeout(GameState state)
    {
        var result = GameRules.ApplySystem(Map, state, new TurnTimeout());
        Assert.True(result.IsSuccess, result.Error?.Code + ": " + result.Error?.Message);
        return result.Value;
    }

    [Fact]
    public void GR_S14_ReinforcementsArePlacedAndTheTurnEndsWithoutCountingOrResigning()
    {
        var state = Human(CompleteInitialPlacement(NewGame(3, 42, Timed)));
        var p = state.CurrentPlayer;
        var quota = state.PlacementQuota;
        var before = state.ArmiesOnBoard(p);

        var outcome = Timeout(state);

        Assert.Equal(before + quota, outcome.State.ArmiesOnBoard(p));
        Assert.Equal(quota, outcome.Events.OfType<ArmiesPlaced>().Sum(e => e.Count));
        Assert.Contains(outcome.Events, e => e is TurnTimedOut t && t.PlayerId == p);
        Assert.DoesNotContain(outcome.Events, e => e is PlayerResigned or TurnForceEnded);
        Assert.NotEqual(p, outcome.State.CurrentPlayer);
        Assert.Equal(0, outcome.State.Players[p].StalledTurns);
    }

    [Fact]
    public void GR_S14_RepeatedTimeoutsNeverResign()
    {
        var state = CompleteInitialPlacement(NewGame(2, 42, Timed));
        state = state with { Players = [.. state.Players.Select(pl => pl with { Kind = SeatKind.Human })] };
        for (var i = 0; i < 8; i++)
        {
            state = Timeout(state).State; // beide Menschen lassen abwechselnd die Zeit ablaufen
        }

        Assert.All(state.Players, pl => Assert.False(pl.Resigned));
        Assert.NotEqual(GamePhase.GameOver, state.Phase);
    }

    [Fact]
    public void GR_S14_AnOpenOccupationStaysAtTheMinimum()
    {
        var state = Human(InAttackPhase(3)) with { Rules = Timed };
        var p = state.CurrentPlayer;
        var target = state.Territories.First(kv => kv.Value.Owner != p).Key;
        var source = Map.NeighborsOf(target)[0];
        state = state with
        {
            Phase = GamePhase.Occupy,
            Territories = state.Territories.SetItem(source, new TerritoryState(p, 5)).SetItem(target, new TerritoryState(p, 2)),
            Occupation = new PendingOccupation(source, target, 2, 4),
            ConqueredThisTurn = true,
        };

        var next = Timeout(state).State;

        Assert.Null(next.Occupation);
        Assert.Equal((5, 2), (next.Territories[source].Armies, next.Territories[target].Armies));
        Assert.NotEqual(p, next.CurrentPlayer);
    }

    [Fact]
    public void GR_S14_AForcedTradeIsSkippedAndTheCardsStay()
    {
        var state = Human(InAttackPhase(3)) with { Rules = Timed };
        var p = state.CurrentPlayer;
        var cards = state.DrawPile.Take(6).ToArray();
        state = WithHand(state, p, cards) with { Phase = GamePhase.ForcedTrade, PlacementQuota = 0 };

        var next = Timeout(state).State;

        Assert.Equal(cards, next.Hands[p].ToArray()); // Kartentausch entfällt (wie GR-S-11), Karten bleiben
        Assert.NotEqual(p, next.CurrentPlayer);
    }

    [Fact]
    public void GR_S14_InTheSetupTheNextPlacementStepBegins()
    {
        var state = Human(NewGame(3, 42, Timed));
        var p = state.CurrentPlayer;
        var toPlace = state.Players[p].ArmiesToPlace;

        var next = Timeout(state).State;

        Assert.Equal(GamePhase.InitialPlacement, next.Phase);
        Assert.Equal(toPlace - state.PlacementQuota, next.Players[p].ArmiesToPlace);
        Assert.NotEqual(p, next.CurrentPlayer);
    }

    [Fact]
    public void GR_S14_RejectedWithoutLimitForAiDuringDefenceAndPause()
    {
        var off = Human(InAttackPhase(3));
        Assert.Equal(ActionErrors.NoTurnTimer, GameRules.ApplySystem(Map, off, new TurnTimeout()).Error?.Code);

        var timed = off with { Rules = Timed };
        var ai = timed with { Players = timed.Players.SetItem(timed.CurrentPlayer, timed.Players[timed.CurrentPlayer] with { Kind = SeatKind.Ai }) };
        Assert.Equal(ActionErrors.NotHumanSeat, GameRules.ApplySystem(Map, ai, new TurnTimeout()).Error?.Code);

        var defending = timed with { Phase = GamePhase.AwaitDefense, PendingAttack = new PendingAttack("alaska", "kamchatka", 1, 1) };
        Assert.Equal(ActionErrors.AwaitingDefense, GameRules.ApplySystem(Map, defending, new TurnTimeout()).Error?.Code);

        var paused = timed with { Pause = new PauseState(DateTimeOffset.UnixEpoch, timed.CurrentPlayer, []) };
        Assert.Equal(ActionErrors.Paused, GameRules.ApplySystem(Map, paused, new TurnTimeout()).Error?.Code);
    }

    [Fact]
    public void GR_S14_OnlyTheOfferedLimitsAreAccepted()
    {
        Assert.True(GameSetup.Create(Map, Seats(3), Timed, 1).IsSuccess);
        Assert.Equal(SetupErrors.UnsupportedRule, GameSetup.Create(Map, Seats(3), RuleSet.Classic with { TurnTimeLimitMinutes = 3 }, 1).Error?.Code);
    }

    [Fact]
    public void Canonical_TheLimitAppearsOnlyWhenSet()
    {
        Assert.DoesNotContain("min\n", NewGame(3).ToCanonicalString());
        Assert.Contains(",1,2min\n", NewGame(3, 42, Timed).ToCanonicalString());
    }
}
