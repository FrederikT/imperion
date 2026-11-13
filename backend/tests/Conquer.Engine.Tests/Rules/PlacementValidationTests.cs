using Conquer.Engine.Actions;
using Conquer.Engine.Maps;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>Abgelehnte Setz-Aktionen liefern einen Fehlercode und lassen den Zustand unverändert.</summary>
public class PlacementValidationTests
{
    public static TheoryData<string> Phases() => ["initial", "reinforce"];

    private static GameState InPhase(string phase) =>
        phase == "initial" ? NewGame(3) : CompleteInitialPlacement(NewGame(3));

    private static void AssertRejected(GameState state, int player, GameAction action, string code)
    {
        var before = state.ToCanonicalString();

        var result = GameRules.Apply(Map, state, player, action);

        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error!.Code);
        Assert.Equal(before, state.ToCanonicalString());
    }

    [Theory]
    [MemberData(nameof(Phases))]
    public void RejectsPlayerWhoIsNotOnTurn(string phase)
    {
        var state = InPhase(phase);
        var other = state.TurnOrder.First(p => p != state.CurrentPlayer);

        AssertRejected(state, other, new PlaceArmies(FirstOwned(state, other), 1), ActionErrors.NotYourTurn);
    }

    [Theory]
    [MemberData(nameof(Phases))]
    public void RejectsForeignTerritory(string phase)
    {
        var state = InPhase(phase);
        var p = state.CurrentPlayer;
        var foreign = state.Territories.First(kv => kv.Value.Owner != p).Key;

        AssertRejected(state, p, new PlaceArmies(foreign, 1), ActionErrors.NotOwner);
    }

    [Theory]
    [MemberData(nameof(Phases))]
    public void RejectsUnknownTerritory(string phase)
    {
        var state = InPhase(phase);

        AssertRejected(state, state.CurrentPlayer, new PlaceArmies("atlantis", 1), ActionErrors.UnknownTerritory);
        AssertRejected(state, state.CurrentPlayer, new PlaceArmies(null!, 1), ActionErrors.UnknownTerritory);
    }

    [Theory]
    [MemberData(nameof(Phases))]
    public void RejectsCountOutsideQuota(string phase)
    {
        var state = InPhase(phase);
        var p = state.CurrentPlayer;
        var own = FirstOwned(state, p);

        AssertRejected(state, p, new PlaceArmies(own, 0), ActionErrors.InvalidCount);
        AssertRejected(state, p, new PlaceArmies(own, -1), ActionErrors.InvalidCount);
        AssertRejected(state, p, new PlaceArmies(own, state.PlacementQuota + 1), ActionErrors.InvalidCount);
    }

    [Fact]
    public void NotYourTurnIsReportedBeforeWrongPhase()
    {
        var state = CompleteInitialPlacement(NewGame(3));
        var p = state.CurrentPlayer;
        state = Apply(state, p, new PlaceArmies(FirstOwned(state, p), state.PlacementQuota)).State;
        var other = state.TurnOrder.First(x => x != p);

        AssertRejected(state, other, new PlaceArmies(FirstOwned(state, other), 1), ActionErrors.NotYourTurn);
        AssertRejected(state, p, new PlaceArmies(FirstOwned(state, p), 1), ActionErrors.WrongPhase);
    }

    [Fact]
    public void RejectsUnknownPlayer()
    {
        var state = NewGame(3);

        AssertRejected(state, 3, new PlaceArmies("alaska", 1), ActionErrors.UnknownPlayer);
        AssertRejected(state, -1, new PlaceArmies("alaska", 1), ActionErrors.UnknownPlayer);
    }

    [Fact]
    public void RejectsOtherMap()
    {
        var state = NewGame(3);
        var other = MapLoader.Parse("""
            { "schemaVersion": 1, "id": "other", "logic": {
              "continents": [ { "id": "c", "legacyId": 1, "bonus": 1 } ],
              "territories": [ { "id": "a", "legacyId": 1, "continent": "c", "card": "infantry" },
                               { "id": "b", "legacyId": 2, "continent": "c", "card": "cavalry" } ],
              "edges": [ ["a", "b"] ], "missions": [] } }
            """);

        var result = GameRules.Apply(other, state, state.CurrentPlayer, new PlaceArmies("a", 1));

        Assert.Equal(ActionErrors.MapMismatch, result.Error!.Code);
    }

    [Fact]
    public void RejectsUnknownActionType()
    {
        var state = NewGame(3);

        AssertRejected(state, state.CurrentPlayer, new UnknownAction(), ActionErrors.UnknownAction);
    }

    private sealed record UnknownAction : GameAction;
}
