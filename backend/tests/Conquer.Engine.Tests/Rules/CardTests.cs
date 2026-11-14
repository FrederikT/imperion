using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GAME_RULES §6 und GR-V-03, GR-A-07: Karten ziehen, tauschen, Pflichttausch, Übergabe bei Eliminierung.</summary>
public class CardTests
{
    private static readonly string[] Infantry = CardsOf(CardSymbol.Infantry);
    private static readonly string[] Cavalry = CardsOf(CardSymbol.Cavalry);
    private static readonly string[] Artillery = CardsOf(CardSymbol.Artillery);

    /// <summary>Verstärkungsphase von Zug 1, Spieler p besitzt keine der Karten (für Tests ohne Bonus).</summary>
    private static (GameState State, int P) Reinforcing(params string[] hand)
    {
        var state = CompleteInitialPlacement(NewGame(3));
        var p = state.CurrentPlayer;
        var other = state.TurnOrder.First(x => x != p);
        state = Arrange(state, [.. hand.Select(c => (c, other, 1))]);
        return (WithHand(state, p, hand), p);
    }

    private static string Rejected(GameState state, int player, GameAction action)
    {
        var before = state.ToCanonicalString();
        var result = GameRules.Apply(Map, state, player, action);
        Assert.False(result.IsSuccess);
        Assert.Equal(before, state.ToCanonicalString());
        return result.Error!.Code;
    }

    // ---------------------------------------------------------------- GR-K-01

    [Fact]
    public void GR_K01_ThreeEqualOrThreeDifferentSymbolsAreValid()
    {
        var rule = EscalatingCardValues.Instance;

        Assert.True(rule.IsValidSet([CardSymbol.Infantry, CardSymbol.Infantry, CardSymbol.Infantry]));
        Assert.True(rule.IsValidSet([CardSymbol.Artillery, CardSymbol.Artillery, CardSymbol.Artillery]));
        Assert.True(rule.IsValidSet([CardSymbol.Infantry, CardSymbol.Cavalry, CardSymbol.Artillery]));
        Assert.False(rule.IsValidSet([CardSymbol.Infantry, CardSymbol.Infantry, CardSymbol.Cavalry]));
        Assert.False(rule.IsValidSet([CardSymbol.Infantry, CardSymbol.Cavalry]));
    }

    [Fact]
    public void GR_K01_InvalidSetIsRejected()
    {
        var (s, p) = Reinforcing(Infantry[0], Infantry[1], Cavalry[0]);

        Assert.Equal(ActionErrors.InvalidSet, Rejected(s, p, new TradeCards(Infantry[0], Infantry[1], Cavalry[0])));
    }

    [Fact]
    public void GR_K01_CardsMustBeThreeDistinctOwnCards()
    {
        var (s, p) = Reinforcing(Infantry[0], Infantry[1], Infantry[2]);
        var other = s.TurnOrder.First(x => x != p);

        Assert.Equal(ActionErrors.CardNotInHand, Rejected(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[3])));
        Assert.Equal(ActionErrors.CardNotInHand, Rejected(s, p, new TradeCards(Infantry[0], Infantry[0], Infantry[1])));
        Assert.Equal(ActionErrors.CardNotInHand, Rejected(s, p, new TradeCards(Infantry[0], Infantry[1], null!)));
        Assert.Equal(ActionErrors.NotYourTurn, Rejected(s, other, new TradeCards(Infantry[0], Infantry[1], Infantry[2])));
    }

    // ---------------------------------------------------------------- GR-K-02

    [Fact]
    public void GR_K02_EscalatingValues()
    {
        Assert.Equal([4, 6, 8, 10, 12, 15, 20, 25, 30, 35], Enumerable.Range(1, 10).Select(EscalatingCardValues.Instance.Value));
        Assert.Throws<ArgumentOutOfRangeException>(() => EscalatingCardValues.Instance.Value(0));
    }

    [Fact]
    public void GR_K02_TradeAddsArmiesToReinforcementAndDiscardsCards()
    {
        var (s, p) = Reinforcing(Infantry[0], Cavalry[0], Artillery[0], Infantry[1]);
        var quota = s.PlacementQuota;

        var outcome = Apply(s, p, new TradeCards(Infantry[0], Cavalry[0], Artillery[0]));
        var n = outcome.State;

        Assert.Equal(quota + 4, n.PlacementQuota);
        Assert.Equal(quota + 4, n.Players[p].ArmiesToPlace);
        Assert.Equal([Infantry[1]], n.Hands[p].ToArray());
        Assert.Equal([Infantry[0], Cavalry[0], Artillery[0]], n.DiscardPile.ToArray());
        Assert.Equal(1, n.TradeCount);
        var traded = Assert.IsType<CardsTraded>(Assert.Single(outcome.Events));
        Assert.Equal((p, 1, 4), (traded.PlayerId, traded.TradeNumber, traded.Armies));
        AssertCardsConserved(n);
    }

    [Fact]
    public void GR_K02_CounterIsSharedByAllPlayers()
    {
        var (s, p) = Reinforcing(Cavalry[0], Cavalry[1], Cavalry[2]);
        s = s with { TradeCount = 5 };

        var n = Apply(s, p, new TradeCards(Cavalry[0], Cavalry[1], Cavalry[2])).State;

        Assert.Equal(6, n.TradeCount);
        Assert.Equal(s.PlacementQuota + 15, n.PlacementQuota); // 6. Tausch der Partie
    }

    [Fact]
    public void GR_K02_TradeOnlyInReinforceOrForcedTrade()
    {
        var state = InAttackPhase(3);
        var p = state.CurrentPlayer;
        state = WithHand(state, p, Infantry[0], Infantry[1], Infantry[2]);

        Assert.Equal(ActionErrors.WrongPhase, Rejected(state, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2])));
    }

    // ---------------------------------------------------------------- GR-K-04

    [Fact]
    public void GR_K04_OwnedCardTerritoryGetsTwoArmies()
    {
        var (s, p) = Reinforcing(Infantry[0], Infantry[1], Infantry[2]);
        s = Arrange(s, (Infantry[1], p, 3));

        var outcome = Apply(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2]));

        Assert.Equal(5, outcome.State.Territories[Infantry[1]].Armies);
        Assert.Equal(s.PlacementQuota + 4, outcome.State.PlacementQuota); // Bonus geht nicht in die Quote
        Assert.True(outcome.State.TradeBonusUsedThisTurn);
        Assert.Contains(new TradeBonusPlaced(p, Infantry[1], 2), outcome.Events);
    }

    [Fact]
    public void GR_K04_PlayerChoosesBonusTerritoryAmongOwned()
    {
        var (s, p) = Reinforcing(Infantry[0], Infantry[1], Infantry[2]);
        s = Arrange(s, (Infantry[0], p, 1), (Infantry[2], p, 1));

        var n = Apply(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2], BonusTerritory: Infantry[2])).State;

        Assert.Equal(3, n.Territories[Infantry[2]].Armies);
        Assert.Equal(1, n.Territories[Infantry[0]].Armies);
    }

    [Fact]
    public void GR_K04_InvalidBonusTerritoryIsRejected()
    {
        var (s, p) = Reinforcing(Infantry[0], Infantry[1], Infantry[2]);
        s = Arrange(s, (Infantry[0], p, 1));

        Assert.Equal(ActionErrors.InvalidBonusTerritory, Rejected(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2], BonusTerritory: Infantry[1])));
        Assert.Equal(ActionErrors.InvalidBonusTerritory, Rejected(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2], BonusTerritory: Cavalry[0])));
    }

    [Fact]
    public void GR_K04_NoBonusWithoutOwnedCardTerritory()
    {
        var (s, p) = Reinforcing(Infantry[0], Infantry[1], Infantry[2]);

        var outcome = Apply(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2]));

        Assert.DoesNotContain(outcome.Events, e => e is TradeBonusPlaced);
        Assert.False(outcome.State.TradeBonusUsedThisTurn);
    }

    [Fact]
    public void GR_K04_BonusAtMostOncePerTurn()
    {
        var hand = new[] { Infantry[0], Infantry[1], Infantry[2], Cavalry[0], Cavalry[1], Cavalry[2] };
        var (s, p) = Reinforcing(hand);
        s = Arrange(s, (Infantry[0], p, 1), (Cavalry[0], p, 1));

        s = Apply(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2])).State;
        var second = Apply(s, p, new TradeCards(Cavalry[0], Cavalry[1], Cavalry[2]));

        Assert.DoesNotContain(second.Events, e => e is TradeBonusPlaced);
        Assert.Equal(1, second.State.Territories[Cavalry[0]].Armies);
        Assert.Equal(ActionErrors.InvalidBonusTerritory, Rejected(s, p, new TradeCards(Cavalry[0], Cavalry[1], Cavalry[2], BonusTerritory: Cavalry[0])));
    }

    [Fact]
    public void GR_K04_BonusFlagIsResetNextTurn()
    {
        var state = InFortifyPhase(3) with { TradeBonusUsedThisTurn = true };

        var next = Apply(state, state.CurrentPlayer, new EndTurn()).State;

        Assert.False(next.TradeBonusUsedThisTurn);
    }

    // ---------------------------------------------------------------- GR-V-03

    [Fact]
    public void GR_V03_FiveCardsForceTradeBeforePlacing()
    {
        var (s, p) = Reinforcing(Infantry[0], Infantry[1], Infantry[2], Cavalry[0], Cavalry[1]);

        Assert.Equal(ActionErrors.TradeRequired, Rejected(s, p, new PlaceArmies(FirstOwned(s, p), 1)));

        s = Apply(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2])).State;
        Assert.Equal(2, s.Hands[p].Length);
        Apply(s, p, new PlaceArmies(FirstOwned(s, p), 1));
    }

    [Fact]
    public void GR_V03_FourCardsTradeIsOptional()
    {
        var (s, p) = Reinforcing(Infantry[0], Infantry[1], Infantry[2], Cavalry[0]);

        var n = Apply(s, p, new PlaceArmies(FirstOwned(s, p), s.PlacementQuota)).State;

        Assert.Equal(GamePhase.Attack, n.Phase);
        Assert.Equal(4, n.Hands[p].Length);
    }

    // ---------------------------------------------------------------- GR-A-07

    private static GameState ConqueredAndInFortify(out int p)
    {
        var state = InAttackPhase(3);
        var attacker = state.CurrentPlayer;
        p = attacker;
        var q = state.TurnOrder.First(x => x != attacker);
        state = Arrange(state, ("alaska", attacker, 8), ("kamchatka", q, 1), ("japan", q, 1));
        state = ApplyWithDice(state, attacker, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1).State;
        state = Apply(state, attacker, new Occupy(3)).State;
        return Apply(state, attacker, new EndAttack()).State;
    }

    [Fact]
    public void GR_A07_ConquestDrawsTopCardAtTurnEnd()
    {
        var s = ConqueredAndInFortify(out var p);
        var top = s.DrawPile[0];

        var outcome = Apply(s, p, new EndTurn());

        Assert.Equal([top], outcome.State.Hands[p].ToArray());
        Assert.Equal(s.DrawPile.Length - 1, outcome.State.DrawPile.Length);
        Assert.Equal(new CardDrawn(p, top), outcome.Events[0]);
        Assert.IsType<TurnEnded>(outcome.Events[1]); // Karte vor dem Zugende, vor dem Zugbeginn des Nächsten
        AssertCardsConserved(outcome.State);
    }

    [Fact]
    public void GR_A07_ConquestDrawsAlsoWhenTurnEndsByFortify()
    {
        var s = ConqueredAndInFortify(out var p);

        var outcome = Apply(s, p, new Fortify("alaska", "kamchatka", 1));

        Assert.Single(outcome.State.Hands[p]);
        Assert.Contains(outcome.Events, e => e is CardDrawn);
    }

    [Fact]
    public void GR_A07_NoConquestNoCard()
    {
        var s = InFortifyPhase(3);
        var p = s.CurrentPlayer;

        var outcome = Apply(s, p, new EndTurn());

        Assert.Empty(outcome.State.Hands[p]);
        Assert.DoesNotContain(outcome.Events, e => e is CardDrawn);
    }

    [Fact]
    public void GR_A07_EmptyDrawPileReshufflesDiscardPile()
    {
        var s = ConqueredAndInFortify(out var p);
        s = s with { DiscardPile = s.DrawPile, DrawPile = [] };

        var outcome = Apply(s, p, new EndTurn());

        Assert.Equal(new DeckReshuffled(s.DiscardPile.Length), outcome.Events[0]);
        Assert.IsType<CardDrawn>(outcome.Events[1]);
        Assert.Empty(outcome.State.DiscardPile);
        Assert.Equal(s.DiscardPile.Length - 1, outcome.State.DrawPile.Length);
        AssertCardsConserved(outcome.State);
    }

    [Fact]
    public void GR_A07_NoCardsLeftAnywhereMeansNoDraw()
    {
        var s = ConqueredAndInFortify(out var p);
        var other = s.TurnOrder.First(x => x != p);
        s = s with { Hands = s.Hands.SetItem(other, s.DrawPile), DrawPile = [], DiscardPile = [] };

        var outcome = Apply(s, p, new EndTurn());

        Assert.Empty(outcome.State.Hands[p]);
        Assert.IsType<TurnEnded>(outcome.Events[0]);
    }

    // ---------------------------------------------------------------- GR-K-05

    /// <summary>q besitzt nur Kamtschatka und hat <paramref name="qCards"/>, p hat <paramref name="pCards"/>; r hat den Rest.</summary>
    private static (GameState State, int P, int Q) BeforeElimination(string[] pCards, string[] qCards)
    {
        var state = InAttackPhase(3);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        var r = state.TurnOrder.First(x => x != p && x != q);
        state = Arrange(state, [.. state.Territories.Keys.Where(k => k is not "kamchatka" and not "alaska").Select((k, i) => (k, i % 2 == 0 ? p : r, 1))]);
        state = Arrange(state, ("alaska", p, 10), ("kamchatka", q, 1));
        state = WithHand(state, p, pCards);
        state = WithHand(state, q, qCards);
        return (state, p, q);
    }

    [Fact]
    public void GR_K05_EliminatorReceivesCards()
    {
        var (s, p, q) = BeforeElimination([Infantry[0]], [Cavalry[0], Cavalry[1]]);

        var outcome = ApplyWithDice(s, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1);

        Assert.Equal([Infantry[0], Cavalry[0], Cavalry[1]], outcome.State.Hands[p].ToArray());
        Assert.Empty(outcome.State.Hands[q]);
        var transferred = Assert.Single(outcome.Events.OfType<CardsTransferred>());
        Assert.Equal((q, p, 2), (transferred.FromPlayer, transferred.ToPlayer, transferred.Cards.Length));
        Assert.Equal(p, transferred.Recipient); // verdeckt für andere

        var after = Apply(outcome.State, p, new Occupy(3)).State;
        Assert.Equal(GamePhase.Attack, after.Phase); // 3 Karten: kein Pflichttausch
    }

    [Fact]
    public void GR_K05_SixOrMoreCardsForceTradeAfterOccupation()
    {
        var pCards = new[] { Infantry[0], Infantry[1], Infantry[2] };
        var qCards = new[] { Cavalry[0], Cavalry[1], Cavalry[2], Artillery[0] };
        var (s, p, _) = BeforeElimination(pCards, qCards);
        s = ApplyWithDice(s, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1).State;

        var occupied = Apply(s, p, new Occupy(3));
        s = occupied.State;
        Assert.Equal(GamePhase.ForcedTrade, s.Phase);
        Assert.Contains(new PhaseChanged(p, GamePhase.Occupy, GamePhase.ForcedTrade), occupied.Events);
        Assert.Equal(0, s.PlacementQuota);

        // 7 Karten: weder Angriff noch Setzen vor dem Tausch
        Assert.Equal(ActionErrors.WrongPhase, Rejected(s, p, new Attack("alaska", "japan", 1)));
        Assert.Equal(ActionErrors.TradeRequired, Rejected(s, p, new PlaceArmies("alaska", 1)));

        s = Apply(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2])).State; // 4 Karten übrig
        Assert.Equal(GamePhase.ForcedTrade, s.Phase);
        Assert.Equal(4, s.PlacementQuota);

        s = Apply(s, p, new PlaceArmies("alaska", 4)).State;
        Assert.Equal(GamePhase.Attack, s.Phase);
        Assert.Equal(0, s.PlacementQuota);
        AssertCardsConserved(s);
    }

    [Fact]
    public void GR_K05_MustTradeUntilFewerThanFive()
    {
        var pCards = new[] { Infantry[0], Infantry[1], Infantry[2], Cavalry[0], Cavalry[1] };
        var qCards = new[] { Cavalry[2], Artillery[0], Artillery[1], Artillery[2] };
        var (s, p, _) = BeforeElimination(pCards, qCards);
        s = ApplyWithDice(s, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1).State;
        s = Apply(s, p, new Occupy(3)).State;
        Assert.Equal(9, s.Hands[p].Length);

        s = Apply(s, p, new TradeCards(Infantry[0], Infantry[1], Infantry[2])).State; // 6 übrig
        Assert.Equal(ActionErrors.TradeRequired, Rejected(s, p, new PlaceArmies("alaska", 1)));
        s = Apply(s, p, new TradeCards(Cavalry[0], Cavalry[1], Cavalry[2])).State; // 3 übrig

        Assert.Equal(4 + 6, s.PlacementQuota);
        s = Apply(s, p, new PlaceArmies("alaska", 10)).State;
        Assert.Equal(GamePhase.Attack, s.Phase);
    }

    [Fact]
    public void GR_K05_VictoryEndsGameWithoutForcedTrade()
    {
        var state = InAttackPhase(2);
        var p = state.CurrentPlayer;
        var q = state.TurnOrder.First(x => x != p);
        state = Arrange(state, [.. state.Territories.Keys.Select(k => (k, p, 1))]);
        state = Arrange(state, ("alaska", p, 8), ("kamchatka", q, 1));
        state = WithHand(state, p, Infantry[0], Infantry[1], Infantry[2]);
        state = WithHand(state, q, Cavalry[0], Cavalry[1], Cavalry[2]);

        var end = ApplyWithDice(state, p, new Attack("alaska", "kamchatka", 3), 6, 6, 6, 1).State;

        Assert.Equal(GamePhase.GameOver, end.Phase);
        Assert.Equal(6, end.Hands[p].Length);
        AssertCardsConserved(end);
    }

    [Fact]
    public void Setup_DeckHasAll42CardsAndHandsAreEmpty()
    {
        var state = NewGame(4);

        Assert.All(state.Hands, h => Assert.Empty(h));
        Assert.Empty(state.DiscardPile);
        Assert.Equal(42, state.DrawPile.Length);
        AssertCardsConserved(state);
        Assert.NotEqual(Map.Territories.Select(t => t.Id).Order(StringComparer.Ordinal), state.DrawPile); // gemischt
    }
}
