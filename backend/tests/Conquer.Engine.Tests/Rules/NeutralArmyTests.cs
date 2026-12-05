using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GR-G-07 (E-21): neutrale Armee bei 2 Spielern, klassisch und wählbar.</summary>
public sealed class NeutralArmyTests
{
    private static readonly RuleSet Neutral = RuleSet.Classic with { TwoPlayer = TwoPlayerRule.NeutralArmy };

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void GR_G07_TerritoriesAreDealtToThreeAndTheNeutralsGetTheirArmiesAtOnce(ulong seed)
    {
        var setup = GameSetup.Create(Map, Seats(2), Neutral, seed).Value;
        var state = setup.State;

        Assert.Equal(3, state.Players.Length);
        var neutral = state.Players[2];
        Assert.Equal(SeatKind.Neutral, neutral.Kind);
        Assert.Equal(GameSetup.NeutralColorId, neutral.ColorId);
        Assert.Equal(0, neutral.ArmiesToPlace);
        Assert.DoesNotContain(2, state.TurnOrder);
        Assert.Equal([14, 14, 14], Enumerable.Range(0, 3).Select(state.TerritoryCount));

        // 40 Einheiten gleichmäßig: zwölf Länder mit 3, zwei mit 2
        Assert.Equal(40, state.ArmiesOnBoard(2));
        Assert.Equal([2, 2, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3], state.Territories.Values.Where(t => t.Owner == 2).Select(t => t.Armies).Order());

        // Die beiden Spieler setzen wie gewohnt 40 (26 noch offen bei 14 Ländern)
        Assert.All(state.Players.Take(2), p => Assert.Equal((40, 26), (p.StartingArmies, p.ArmiesToPlace)));
        Assert.Equal(3, state.Hands.Length);
        Assert.Contains(setup.Events, e => e is ArmiesPlaced { PlayerId: 2 });
    }

    [Fact]
    public void GR_G07_DefaultHasNoNeutralAndBoardOfSeedIsUnchanged()
    {
        var classic = NewGame(2, 5);

        Assert.Equal(2, classic.Players.Length);
        Assert.Equal([21, 21], Enumerable.Range(0, 2).Select(classic.TerritoryCount));
        Assert.Empty(Neutral.Unsupported());
    }

    [Theory]
    [InlineData(11UL)]
    [InlineData(12UL)]
    [InlineData(13UL)]
    public void GR_G07_NeutralNeverMovesAndMustBeConqueredForWorldDomination(ulong seed)
    {
        var state = NewGame(2, seed, Neutral);
        var neutralEliminated = false;
        var actions = 0;
        while (state.Phase != GamePhase.GameOver)
        {
            Assert.True(actions++ < 200_000, "Partie endet nicht");
            Assert.NotEqual(2, state.CurrentPlayer);
            var outcome = Apply(state, state.CurrentPlayer, SimpleBot.NextAction(state));
            neutralEliminated |= outcome.Events.Any(e => e is PlayerEliminated { PlayerId: 2 });
            state = outcome.State;
            Assert.Empty(state.Hands[2]);
            AssertCardsConserved(state);
        }

        var winner = Assert.IsType<int>(state.Winner);
        Assert.InRange(winner, 0, 1);
        Assert.True(neutralEliminated);
        Assert.All(state.Territories.Values, t => Assert.Equal(winner, t.Owner));
    }

    [Fact]
    public void GR_G07_MissionsIgnoreTheNeutralColour()
    {
        var state = NewGame(2, 7, Neutral with { Victory = VictoryRule.Missions });

        Assert.Equal(2, state.Missions.Length);
        Assert.DoesNotContain(state.Missions, m => m.MissionId == 9); // E-16 bleibt: 2 Spieler
    }

    [Fact]
    public void GR_G07_MissionCheckSkipsTheNeutralSeatWithoutMission()
    {
        // Review #98: Die Siegprüfung geht alle Sitze durch (E-45); der Neutrale hat keinen Eintrag in Missions.
        var state = CompleteInitialPlacement(NewGame(2, 7, Neutral with { Victory = VictoryRule.Missions }));
        var p = state.CurrentPlayer;

        Assert.Equal(3, state.Players.Length);
        Assert.False(MissionRules.IsFulfilled(Map, state, 2));
        Assert.Empty(MissionRules.Progress(Map, state, 2));
        var placed = Apply(state, p, new PlaceArmies(FirstOwned(state, p), state.PlacementQuota));
        Assert.Equal(GamePhase.Attack, placed.State.Phase);
    }
}
