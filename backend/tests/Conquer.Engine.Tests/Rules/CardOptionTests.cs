using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>Kartenoptionen (Schritt 8.3): feste Tauschwerte GR-K-03, Joker GR-K-06/GR-K-07 (E-10, E-14).</summary>
public class CardOptionTests
{
    private static readonly string[] Infantry = CardsOf(CardSymbol.Infantry);
    private static readonly string[] Cavalry = CardsOf(CardSymbol.Cavalry);
    private static readonly string[] Artillery = CardsOf(CardSymbol.Artillery);
    private const string Joker1 = "joker-1";
    private const string Joker2 = "joker-2";
    private const CardSymbol I = CardSymbol.Infantry;
    private const CardSymbol C = CardSymbol.Cavalry;
    private const CardSymbol A = CardSymbol.Artillery;
    private const CardSymbol J = CardSymbol.Joker;

    private static readonly int[] FixedValues = [4, 6, 8, 10];
    private static readonly RuleSet Fixed = RuleSet.Classic with { CardValues = CardValueRule.Fixed };
    private static readonly RuleSet Jokers = RuleSet.Classic with { Jokers = JokerRule.Classic };
    private static readonly RuleSet FixedWithJokers = Fixed with { Jokers = JokerRule.Classic };

    /// <summary>Verstärkungsphase von Zug 1; die Länder der Handkarten gehören einem anderen Spieler (kein Bonus).</summary>
    private static (GameState State, int P) Reinforcing(RuleSet rules, params string[] hand)
    {
        var state = CompleteInitialPlacement(NewGame(3, 42, rules));
        var p = state.CurrentPlayer;
        var other = state.TurnOrder.First(x => x != p);
        state = Arrange(state, [.. hand.Where(c => !CardDeck.IsJoker(c)).Select(c => (c, other, 1))]);
        return (WithHand(state, p, hand), p);
    }

    // ---------------------------------------------------------------- GR-K-03 feste Werte

    [Theory]
    [InlineData(I, I, I, 4)]
    [InlineData(C, C, C, 6)]
    [InlineData(A, A, A, 8)]
    [InlineData(I, C, A, 10)]
    public void GR_K03_FixedValuesDependOnSymbolsNotOnTradeNumber(CardSymbol a, CardSymbol b, CardSymbol c, int expected)
    {
        Assert.Equal(expected, FixedCardValues.Instance.Value(1, [a, b, c]));
        Assert.Equal(expected, FixedCardValues.Instance.Value(9, [a, b, c]));
        Assert.Null(FixedCardValues.Instance.NextValue(1));
        Assert.Throws<ArgumentException>(() => FixedCardValues.Instance.Value(1, [I, I, C]));
    }

    [Fact]
    public void GR_K03_TradeWithFixedValuesGrantsTheSetValueEveryTime()
    {
        var (s, p) = Reinforcing(Fixed, Artillery[0], Artillery[1], Artillery[2], Cavalry[0], Cavalry[1], Cavalry[2]);
        var quota = s.PlacementQuota;

        var first = Apply(s, p, new TradeCards(Artillery[0], Artillery[1], Artillery[2]));
        var second = Apply(first.State, p, new TradeCards(Cavalry[0], Cavalry[1], Cavalry[2]));

        Assert.Equal(8, Assert.Single(first.Events.OfType<CardsTraded>()).Armies);
        Assert.Equal(6, Assert.Single(second.Events.OfType<CardsTraded>()).Armies);
        Assert.Equal(quota + 14, second.State.PlacementQuota);
        Assert.Equal(2, second.State.TradeCount);
    }

    // ---------------------------------------------------------------- GR-K-06 Joker

    [Fact]
    public void GR_K06_AnyThreeCardsWithAJokerAreAValidSet()
    {
        Assert.True(CardSets.IsValid([J, I, I]));
        Assert.True(CardSets.IsValid([J, I, C]));
        Assert.True(CardSets.IsValid([J, J, A]));
        Assert.True(CardSets.IsValid([J, J, J]));
        Assert.False(CardSets.IsValid([I, I, C]));
        Assert.False(CardSets.IsValid([J, I]));
    }

    [Theory]
    [InlineData(J, I, I, 4)]
    [InlineData(J, C, C, 6)]
    [InlineData(J, A, A, 8)]
    [InlineData(J, I, C, 10)]
    [InlineData(J, J, I, 10)] // höchster möglicher Wert: als zwei verschiedene ergänzt
    [InlineData(J, J, J, 10)]
    public void GR_K06_FixedValueWithJokersIsTheHighestPossible(CardSymbol a, CardSymbol b, CardSymbol c, int expected)
    {
        Assert.Equal(expected, FixedCardValues.Instance.Value(1, [a, b, c]));
    }

    [Fact]
    public void GR_K06_EscalatingValueIgnoresJokers()
    {
        Assert.Equal(4, EscalatingCardValues.Instance.Value(1, [J, I, C]));
        Assert.Equal(6, EscalatingCardValues.Instance.Value(2, [J, J, A]));
    }

    [Fact]
    public void GR_K06_JokerGameHas44CardsAndClassicKeeps42()
    {
        var jokers = NewGame(3, 42, Jokers);
        var classic = NewGame(3, 42);

        Assert.Equal(44, jokers.DrawPile.Length);
        Assert.Contains(Joker1, jokers.DrawPile);
        Assert.Contains(Joker2, jokers.DrawPile);
        Assert.Equal(42, classic.DrawPile.Length);
        Assert.Equal(classic.Territories, jokers.Territories); // Verteilung je Seed unverändert
        Assert.Equal(CardSymbol.Joker, CardDeck.SymbolOf(Map, Joker1));
        AssertCardsConserved(jokers);
    }

    [Fact]
    public void GR_K06_TradeWithJokerIsAccepted()
    {
        var (s, p) = Reinforcing(Jokers, Joker1, Infantry[0], Cavalry[0]);

        var outcome = Apply(s, p, new TradeCards(Joker1, Infantry[0], Cavalry[0]));

        Assert.Equal(4, Assert.Single(outcome.Events.OfType<CardsTraded>()).Armies);
        Assert.Contains(Joker1, outcome.State.DiscardPile);
        AssertCardsConserved(outcome.State);
    }

    [Fact]
    public void GR_K06_FixedValuesWithJokerPickTheHighestCompletion()
    {
        var (s, p) = Reinforcing(FixedWithJokers, Joker1, Joker2, Infantry[0]);

        var outcome = Apply(s, p, new TradeCards(Joker1, Joker2, Infantry[0]));

        Assert.Equal(10, Assert.Single(outcome.Events.OfType<CardsTraded>()).Armies);
    }

    // ---------------------------------------------------------------- GR-K-07

    [Fact]
    public void GR_K07_JokersNeverEarnTheTerritoryBonus()
    {
        // Infanterie-Land gehört dem Spieler: Bonus nur darauf, nie auf einen Joker.
        var (s, p) = Reinforcing(Jokers, Joker1, Joker2, Infantry[0]);
        s = Arrange(s, (Infantry[0], p, 1));

        var outcome = Apply(s, p, new TradeCards(Joker1, Joker2, Infantry[0]));
        var bonus = Assert.Single(outcome.Events.OfType<TradeBonusPlaced>());
        Assert.Equal(Infantry[0], bonus.TerritoryId);

        // Ausdrücklich gewählter Joker als Bonusland wird abgelehnt, obwohl ein Bonus möglich wäre
        Assert.Equal(ActionErrors.InvalidBonusTerritory,
            GameRules.Apply(Map, s, p, new TradeCards(Joker1, Joker2, Infantry[0], BonusTerritory: Joker1)).Error!.Code);

        var (s2, p2) = Reinforcing(Jokers, Joker1, Joker2, Infantry[1]);
        Assert.Equal(ActionErrors.InvalidBonusTerritory,
            GameRules.Apply(Map, s2, p2, new TradeCards(Joker1, Joker2, Infantry[1], BonusTerritory: Joker1)).Error!.Code);
        Assert.Empty(Apply(s2, p2, new TradeCards(Joker1, Joker2, Infantry[1])).Events.OfType<TradeBonusPlaced>());
    }

    // ---------------------------------------------------------------- ganze Partien und Aufbau

    [Fact]
    public void OptionsAreSupported()
    {
        Assert.Empty(FixedWithJokers.Unsupported());
        Assert.True(GameSetup.Create(Map, Seats(4), FixedWithJokers with { Victory = VictoryRule.Missions }, 1).IsSuccess);
    }

    [Theory]
    [InlineData(3, 21UL)]
    [InlineData(4, 22UL)]
    [InlineData(5, 23UL)]
    public void Simulation_GamesWithFixedValuesAndJokersEndAndConserveCards(int players, ulong seed)
    {
        var state = NewGame(players, seed, FixedWithJokers);
        var traded = 0;
        var actions = 0;
        while (state.Phase != GamePhase.GameOver)
        {
            Assert.True(actions++ < 200_000, $"Partie endet nicht (Zug {state.Turn})");
            var outcome = Apply(state, state.CurrentPlayer, SimpleBot.NextAction(state));
            foreach (var t in outcome.Events.OfType<CardsTraded>())
            {
                traded++;
                Assert.Contains(t.Armies, FixedValues);
            }

            state = outcome.State;
            AssertCardsConserved(state);
        }

        Assert.True(traded > 0, "keine Tausche");
    }

    [Fact]
    public void Simulation_JokersAreActuallyTradedAcrossSeeds()
    {
        var jokerTrades = 0;
        foreach (var seed in Enumerable.Range(30, 6))
        {
            var state = NewGame(3, (ulong)seed, Jokers);
            var actions = 0;
            while (state.Phase != GamePhase.GameOver)
            {
                Assert.True(actions++ < 200_000, $"Partie endet nicht (Seed {seed})");
                var outcome = Apply(state, state.CurrentPlayer, SimpleBot.NextAction(state));
                jokerTrades += outcome.Events.OfType<CardsTraded>().Count(t => t.Cards.Any(CardDeck.IsJoker));
                state = outcome.State;
                AssertCardsConserved(state);
            }
        }

        Assert.True(jokerTrades > 0, "In 6 Partien wurde kein Joker getauscht");
    }
}
