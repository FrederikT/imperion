using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.Randomness;
using Conquer.Engine.State;

namespace Conquer.Engine.Tests.Setup;

/// <summary>Partieaufbau, GAME_RULES.md §2 (GR-G-01 … GR-G-04, GR-G-06).</summary>
public class GameSetupTests
{
    private static readonly MapDefinition Map = MapLoader.Parse(File.ReadAllText(TestData.Path("maps", "classic", "map.json")));

    private static SeatDefinition[] Seats(int count) =>
        [.. Enumerable.Range(1, count).Select(c => new SeatDefinition(c % 2 == 0 ? SeatKind.Ai : SeatKind.Human, c))];

    private static GameState Setup(int players, ulong seed = 42) =>
        GameSetup.Create(Map, Seats(players), RuleSet.Classic, seed).Value.State;

    // ---------------------------------------------------------------- GR-G-01

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    public void GR_G01_RejectsInvalidPlayerCount(int players)
    {
        var seats = Enumerable.Range(1, players).Select(c => new SeatDefinition(SeatKind.Human, ((c - 1) % 6) + 1)).ToArray();

        var result = GameSetup.Create(Map, seats, RuleSet.Classic, 1);

        Assert.False(result.IsSuccess);
        Assert.Equal(SetupErrors.PlayerCount, result.Error!.Code);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void GR_G01_AcceptsTwoToSixPlayers(int players)
    {
        var result = GameSetup.Create(Map, Seats(players), RuleSet.Classic, 1);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(players, result.Value.State.Players.Length);
    }

    [Fact]
    public void GR_G01_HumanAndAiSeatsAreKept()
    {
        var state = GameSetup.Create(Map, [new(SeatKind.Human, 3), new(SeatKind.Ai, 5)], RuleSet.Classic, 1).Value.State;

        Assert.Equal([SeatKind.Human, SeatKind.Ai], state.Players.Select(p => p.Kind));
        Assert.Equal([3, 5], state.Players.Select(p => p.ColorId));
        Assert.Equal([0, 1], state.Players.Select(p => p.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void Material_RejectsUnknownColor(int color)
    {
        var result = GameSetup.Create(Map, [new(SeatKind.Human, 1), new(SeatKind.Human, color)], RuleSet.Classic, 1);

        Assert.Equal(SetupErrors.Color, result.Error!.Code);
    }

    [Fact]
    public void Material_RejectsDuplicateColor()
    {
        var result = GameSetup.Create(Map, [new(SeatKind.Human, 2), new(SeatKind.Ai, 2)], RuleSet.Classic, 1);

        Assert.Equal(SetupErrors.Color, result.Error!.Code);
    }

    [Fact]
    public void GR_G06_NeutralSeatCannotBeChosen()
    {
        var result = GameSetup.Create(Map, [new(SeatKind.Human, 1), new(SeatKind.Neutral, 2)], RuleSet.Classic, 1);

        Assert.Equal(SetupErrors.SeatKind, result.Error!.Code);
    }

    // ---------------------------------------------------------------- GR-G-02

    [Fact]
    public void GR_G02_TurnOrderIsPermutationAndFirstPlayerBegins()
    {
        var state = Setup(5);

        Assert.Equal([0, 1, 2, 3, 4], state.TurnOrder.Order());
        Assert.Equal(0, state.TurnIndex);
        Assert.Equal(state.TurnOrder[0], state.CurrentPlayer);
    }

    [Fact]
    public void GR_G02_TurnOrderIsRandomAcrossSeeds()
    {
        var firstPlayers = Enumerable.Range(0, 60).Select(seed => Setup(3, (ulong)seed).CurrentPlayer).ToHashSet();
        var orders = Enumerable.Range(0, 60).Select(seed => string.Join(",", Setup(3, (ulong)seed).TurnOrder)).ToHashSet();

        Assert.Equal([0, 1, 2], firstPlayers.Order());
        Assert.Equal(6, orders.Count); // alle 3! Reihenfolgen kommen vor
    }

    [Fact]
    public void GR_G02_TurnOrderIsDeterministicForSeed()
    {
        Assert.Equal(Setup(4, 123).TurnOrder.ToArray(), Setup(4, 123).TurnOrder.ToArray());
    }

    // ---------------------------------------------------------------- GR-G-03

    [Theory]
    [InlineData(2, new[] { 21, 21 })]
    [InlineData(3, new[] { 14, 14, 14 })]
    [InlineData(4, new[] { 11, 11, 10, 10 })]
    [InlineData(5, new[] { 9, 9, 8, 8, 8 })]
    [InlineData(6, new[] { 7, 7, 7, 7, 7, 7 })]
    public void GR_G03_TerritoriesAreDealtEvenlyInTurnOrder(int players, int[] expectedByTurnPosition)
    {
        var state = Setup(players);

        Assert.Equal(expectedByTurnPosition, state.TurnOrder.Select(state.TerritoryCount));
        Assert.True(expectedByTurnPosition.Max() - expectedByTurnPosition.Min() <= 1);
    }

    [Fact]
    public void GR_G03_EveryTerritoryHasOneOwnerAndOneArmy()
    {
        var state = Setup(4);

        Assert.Equal(Map.Territories.Select(t => t.Id).Order(StringComparer.Ordinal), state.Territories.Keys);
        Assert.All(state.Territories.Values, t =>
        {
            Assert.Equal(1, t.Armies);
            Assert.InRange(t.Owner, 0, 3);
        });
    }

    [Fact]
    public void GR_G03_DistributionIsDeterministicForSeedAndRandomAcrossSeeds()
    {
        var owners = (ulong seed) => string.Join(",", Setup(3, seed).Territories.Values.Select(t => t.Owner));

        Assert.Equal(owners(77), owners(77));
        Assert.NotEqual(owners(77), owners(78));
    }

    // ---------------------------------------------------------------- GR-G-04 / GR-G-06

    [Theory]
    [InlineData(2, 40)]
    [InlineData(3, 35)]
    [InlineData(4, 30)]
    [InlineData(5, 25)]
    [InlineData(6, 20)]
    public void GR_G04_StartingArmiesIncludeDealtArmies(int players, int expected)
    {
        var state = Setup(players);

        Assert.All(state.Players, p =>
        {
            Assert.Equal(expected, p.StartingArmies);
            Assert.Equal(expected, p.ArmiesToPlace + state.ArmiesOnBoard(p.Id));
        });
    }

    [Fact]
    public void GR_G06_TwoPlayersGet40EachAndNoNeutralSeat()
    {
        var state = Setup(2);

        Assert.Equal(2, state.Players.Length);
        Assert.DoesNotContain(state.Players, p => p.Kind == SeatKind.Neutral);
        Assert.All(state.Players, p => Assert.Equal(40, p.StartingArmies));
        Assert.All(state.Players, p => Assert.Equal(19, p.ArmiesToPlace)); // 40 − 21 Länder
    }

    [Fact]
    public void GR_G06_NeutralArmyVariantIsNotYetSupported()
    {
        var result = GameSetup.Create(Map, Seats(2), RuleSet.Classic with { TwoPlayer = TwoPlayerRule.NeutralArmy }, 1);

        Assert.Equal(SetupErrors.UnsupportedRule, result.Error!.Code);
        Assert.Contains("TwoPlayer=NeutralArmy", result.Error.Message, StringComparison.Ordinal);
    }

    // ---------------------------------------------------------------- Regeloptionen und Zustand

    [Theory]
    [MemberData(nameof(UnsupportedRules))]
    public void RuleSet_NotYetImplementedOptionsAreRejected(RuleSet rules)
    {
        Assert.Equal(SetupErrors.UnsupportedRule, GameSetup.Create(Map, Seats(3), rules, 1).Error!.Code);
    }

    public static TheoryData<RuleSet> UnsupportedRules() =>
    [
        RuleSet.Classic with { Victory = VictoryRule.Missions },
        RuleSet.Classic with { Fortify = FortifyRule.AdjacentOnce },
        RuleSet.Classic with { CardValues = CardValueRule.Fixed },
        RuleSet.Classic with { Jokers = JokerRule.Classic },
        RuleSet.Classic with { DefenderDice = DefenderDiceRule.Manual },
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void RuleSet_InitialPlacementOutOfRangeIsRejected(int perTurn)
    {
        var result = GameSetup.Create(Map, Seats(3), RuleSet.Classic with { InitialPlacementPerTurn = perTurn }, 1);

        Assert.Equal(SetupErrors.InitialPlacement, result.Error!.Code);
    }

    [Fact]
    public void RuleSet_ClassicDefaultsMatchDecisions()
    {
        var r = RuleSet.Classic;

        Assert.Equal(
            (VictoryRule.WorldDomination, FortifyRule.ConnectedOnce, CardValueRule.Escalating, JokerRule.None,
             DefenderDiceRule.AutomaticMax, TwoPlayerRule.NoNeutral, 1),
            (r.Victory, r.Fortify, r.CardValues, r.Jokers, r.DefenderDice, r.TwoPlayer, r.InitialPlacementPerTurn));
        Assert.Empty(r.Unsupported());
    }

    [Fact]
    public void State_StartsAtVersionZeroInInitialPlacement()
    {
        var state = Setup(3);

        Assert.Equal(0, state.Version);
        Assert.Equal(GamePhase.InitialPlacement, state.Phase);
        Assert.Equal(0, state.Turn);
        Assert.Equal(1, state.PlacementQuota);
        Assert.Equal("classic", state.MapId);
        Assert.Same(RuleSet.Classic, state.Rules);
    }

    [Fact]
    public void State_RandomStateAdvancesAndIsReproducible()
    {
        var a = Setup(3, 5);
        var b = Setup(3, 5);

        Assert.Equal(a.Random, b.Random);
        Assert.NotEqual(RandomState.FromSeed(5), a.Random);
        Assert.True(a.ContentEquals(b));
    }

    [Fact]
    public void Events_DescribeSetupCompletely()
    {
        var outcome = GameSetup.Create(Map, Seats(3), RuleSet.Classic, 11).Value;

        var order = Assert.IsType<TurnOrderDetermined>(outcome.Events[0]);
        Assert.Equal(outcome.State.TurnOrder.ToArray(), order.TurnOrder.ToArray());

        var assigned = outcome.Events.OfType<TerritoryAssigned>().ToList();
        Assert.Equal(42, assigned.Count);
        Assert.All(assigned, e => Assert.Equal(outcome.State.Territories[e.TerritoryId], new TerritoryState(e.Owner, e.Armies)));

        var granted = outcome.Events.OfType<StartingArmiesGranted>().ToList();
        Assert.Equal(outcome.State.Players.Select(p => (p.Id, p.StartingArmies, p.ArmiesToPlace)),
            granted.Select(g => (g.PlayerId, g.StartingArmies, g.ArmiesToPlace)));
    }

    [Fact]
    public void GR_G03_DistributionDoesNotDependOnTerritoryOrderInMapFile()
    {
        var json = File.ReadAllText(TestData.Path("maps", "classic", "map.json"));
        var reversed = ReverseTerritories(json);

        var a = GameSetup.Create(Map, Seats(4), RuleSet.Classic, 9).Value.State;
        var b = GameSetup.Create(MapLoader.Parse(reversed), Seats(4), RuleSet.Classic, 9).Value.State;

        Assert.NotEqual(Map.Territories[0].Id, MapLoader.Parse(reversed).Territories[0].Id);
        Assert.True(a.ContentEquals(b));
    }

    private static string ReverseTerritories(string json)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var list = node["logic"]!["territories"]!.AsArray();
        var items = list.Select(n => n!.DeepClone()).Reverse().ToList();
        list.Clear();
        foreach (var item in items)
        {
            list.Add(item);
        }

        return node.ToJsonString();
    }

    [Fact]
    public void State_CanonicalStringDetectsAnyContentChange()
    {
        var state = Setup(3, 5);
        var changed = state with { Territories = state.Territories.SetItem("alaska", state.Territories["alaska"] with { Armies = 2 }) };

        Assert.False(state.ContentEquals(changed));
        Assert.False(state.ContentEquals(state with { Random = new RandomState(1, 2, 3, 4) }));
        Assert.True(state.ContentEquals(state with { }));
    }

    [Fact]
    public void Golden_DistributionForSeed42IsUnchangedSince11()
    {
        // Nur Zugreihenfolge, Besitz und Truppen: bleibt gleich, solange sich die Verteilung nicht ändert (Review #16).
        var state = Setup(3, 42);
        var text = string.Join(';', state.TurnOrder) + "|" + string.Join(';', state.Territories.Select(kv => $"{kv.Key}={kv.Value.Owner}:{kv.Value.Armies}"));
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

        Assert.Equal(GoldenDistribution42, hash[..16]);
    }

    private const string GoldenDistribution42 = "A7C5F24F972A746B";

    [Fact]
    public void Golden_SetupForSeed42IsStable()
    {
        // Golden Master (TEST_STRATEGY §2): ändert sich der Wert, hat sich der Aufbau-Algorithmus geändert.
        // Kanonische Form enthält Spieler, Kontingente, Truppen und den Folgezustand des Zufallsgenerators.
        var fingerprint = Setup(3, 42).ToCanonicalString();

        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(fingerprint)));

        Assert.Equal(GoldenSeed42, hash[..16]);
    }

    // Änderungen: #11 Länder vor dem Mischen sortiert, vollständige kanonische Form; #12 Format 2 (Zug, Kontingent
    // des Schritts) und Beginn der Setzrunde im Aufbau; 7.3 Format 3 (Nachrücken, Eroberungsvermerk); 7.5 Format 4
    // (Ausscheiden, Sieger); 7.6 Kartenstapel (nach der Verteilung gemischt) und Format 5.
    // Die Verteilung selbst ist seit #11 unverändert.
    private const string GoldenSeed42 = "8BA6677BC5234E0E";
}
