using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GR-V-01, GR-V-02, GR-V-04: Verstärkung zu Zugbeginn und Setzen vor dem Angriff.</summary>
public class ReinforcementTests
{
    // ---------------------------------------------------------------- GR-V-01

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 3)]
    [InlineData(8, 3)]
    [InlineData(11, 3)]
    [InlineData(12, 4)]
    [InlineData(14, 4)]
    [InlineData(15, 5)]
    [InlineData(21, 7)]
    [InlineData(41, 13)]
    [InlineData(42, 14)]
    public void GR_V01_BaseIsMaxOfThreeAndTerritoriesDividedByThree(int owned, int expected)
    {
        Assert.Equal(expected, Reinforcement.Base(owned));
    }

    [Fact]
    public void Calculate_RejectsWrongMapOrPlayerAsProgrammingError()
    {
        var state = NewGame(3);
        var other = Conquer.Engine.Maps.MapLoader.Parse(File.ReadAllText(TestData.Path("maps", "classic", "map.json")).Replace("\"id\": \"classic\"", "\"id\": \"other\"", StringComparison.Ordinal));

        Assert.Throws<ArgumentException>(() => Reinforcement.Calculate(other, state, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Reinforcement.Calculate(Map, state, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => Reinforcement.Calculate(Map, state, -1));
    }

    [Fact]
    public void GR_V01_NegativeTerritoryCountIsAProgrammingError()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Reinforcement.Base(-1));
    }

    // ---------------------------------------------------------------- GR-V-02

    [Fact]
    public void GR_V02_NoBonusWithoutCompleteContinent()
    {
        var state = NewGame(3);

        Assert.All(state.Players, p => Assert.Empty(Reinforcement.Calculate(Map, state, p.Id).ContinentBonuses));
    }

    [Fact]
    public void GR_V02_AustraliaGivesTwo()
    {
        var state = WithOwner(NewGame(3), 0, Continent("australia"));

        var r = Reinforcement.Calculate(Map, state, 0);

        Assert.Equal([new ContinentBonus("australia", 2)], r.ContinentBonuses.ToArray());
        Assert.Equal(Reinforcement.Base(state.TerritoryCount(0)) + 2, r.Total);
    }

    [Fact]
    public void GR_V02_BonusesAddUpInMapOrder()
    {
        var state = WithOwner(NewGame(3), 1, Continent("australia").Concat(Continent("south-america")).Concat(Continent("europe")));

        var r = Reinforcement.Calculate(Map, state, 1);

        Assert.Equal(["south-america", "europe", "australia"], r.ContinentBonuses.Select(b => b.ContinentId));
        Assert.Equal(2 + 5 + 2, r.ContinentBonuses.Sum(b => b.Bonus));
    }

    [Fact]
    public void GR_V02_WholeWorldGivesBaseFourteenPlusAllBonuses()
    {
        var state = WithOwner(NewGame(2), 0, Map.Territories.Select(t => t.Id));

        var r = Reinforcement.Calculate(Map, state, 0);

        Assert.Equal(14, r.Base);
        Assert.Equal(5 + 2 + 5 + 3 + 7 + 2, r.ContinentBonuses.Sum(b => b.Bonus));
        Assert.Equal(38, r.Total);
    }

    [Fact]
    public void GR_V02_OneMissingTerritoryLosesTheBonus()
    {
        var state = WithOwner(NewGame(3), 0, Continent("asia"));
        state = WithOwner(state, 1, ["siam"]);

        Assert.DoesNotContain(Reinforcement.Calculate(Map, state, 0).ContinentBonuses, b => b.ContinentId == "asia");
    }

    // ---------------------------------------------------------------- Zugbeginn

    [Fact]
    public void TurnOne_GrantsReinforcementsWithBreakdownEvent()
    {
        var state = NewGame(3);
        ActionOutcome last = null!;
        while (state.Phase == GamePhase.InitialPlacement)
        {
            last = Apply(state, state.CurrentPlayer, new PlaceArmies(FirstOwned(state, state.CurrentPlayer), state.PlacementQuota));
            state = last.State;
        }

        var granted = Assert.Single(last.Events.OfType<ReinforcementsGranted>());
        Assert.Equal(state.CurrentPlayer, granted.PlayerId);
        Assert.Equal(Reinforcement.Base(state.TerritoryCount(state.CurrentPlayer)), granted.Base);
        Assert.Equal(granted.Total, state.PlacementQuota);
        Assert.Equal(4, granted.Total); // 14 Länder bei 3 Spielern, kein Kontinent
    }

    // ---------------------------------------------------------------- GR-V-04

    [Fact]
    public void GR_V04_PartialPlacementStaysInReinforce()
    {
        var state = CompleteInitialPlacement(NewGame(3));
        var p = state.CurrentPlayer;

        state = Apply(state, p, new PlaceArmies(FirstOwned(state, p), 1)).State;

        Assert.Equal(GamePhase.Reinforce, state.Phase);
        Assert.Equal(p, state.CurrentPlayer);
        Assert.Equal(3, state.PlacementQuota);
    }

    [Fact]
    public void GR_V04_PlacingAllReinforcementsStartsAttackPhase()
    {
        var state = CompleteInitialPlacement(NewGame(3));
        var p = state.CurrentPlayer;
        var target = FirstOwned(state, p);
        var before = state.Territories[target].Armies;

        var outcome = Apply(state, p, new PlaceArmies(target, state.PlacementQuota));

        Assert.Equal(GamePhase.Attack, outcome.State.Phase);
        Assert.Equal(0, outcome.State.PlacementQuota);
        Assert.Equal(0, outcome.State.Players[p].ArmiesToPlace);
        Assert.Equal(before + 4, outcome.State.Territories[target].Armies);
        Assert.Equal(new PhaseChanged(p, GamePhase.Reinforce, GamePhase.Attack), outcome.Events[^1]);
    }

    [Fact]
    public void GR_V04_NoFurtherPlacementInAttackPhase()
    {
        var state = CompleteInitialPlacement(NewGame(3));
        var p = state.CurrentPlayer;
        state = Apply(state, p, new PlaceArmies(FirstOwned(state, p), state.PlacementQuota)).State;

        var result = GameRules.Apply(Map, state, p, new PlaceArmies(FirstOwned(state, p), 1));

        Assert.Equal(ActionErrors.WrongPhase, result.Error!.Code);
    }

    [Fact]
    public void Golden_InitialPlacementForSeed42IsStable()
    {
        var state = CompleteInitialPlacement(NewGame(3, 42));
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(state.ToCanonicalString())));

        Assert.Equal(GoldenSeed42, hash[..16]);
    }

    // 7.3: Format 3 (Zeilen occupation/conquered); 7.5: Format 4 (eliminated, winner); 7.6: Kartenstapel und Format 5.
    // Ablauf der Setzrunde unverändert.
    private const string GoldenSeed42 = "378FA1E3864C099F";
}
