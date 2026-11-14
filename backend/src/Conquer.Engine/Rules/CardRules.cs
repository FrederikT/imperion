using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Randomness;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>
/// Kartenwerte und gültige Sätze (E-4, ARCHITECTURE §2.1). Kartensymbole sind ein offener Wertebereich; ein Joker
/// wäre ein weiteres Symbol, das in <see cref="IsValidSet"/> jedes Symbol ersetzt.
/// </summary>
public interface ICardValueRule
{
    /// <summary>GR-K-01: drei gleiche oder drei verschiedene Symbole.</summary>
    bool IsValidSet(IReadOnlyList<CardSymbol> symbols);

    /// <summary>Einheiten für den <paramref name="tradeNumber"/>-ten Tausch der Partie (ab 1).</summary>
    int Value(int tradeNumber);
}

/// <summary>Standard <c>Escalating</c> (GR-K-02): 4, 6, 8, 10, 12, 15, danach jeweils +5.</summary>
public sealed class EscalatingCardValues : ICardValueRule
{
    private static readonly int[] FirstValues = [4, 6, 8, 10, 12, 15];

    public static EscalatingCardValues Instance { get; } = new();

    public bool IsValidSet(IReadOnlyList<CardSymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        if (symbols.Count != 3)
        {
            return false;
        }

        var distinct = symbols.Distinct().Count();
        return distinct is 1 or 3;
    }

    public int Value(int tradeNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tradeNumber, 1);
        return tradeNumber <= FirstValues.Length
            ? FirstValues[tradeNumber - 1]
            : FirstValues[^1] + (5 * (tradeNumber - FirstValues.Length));
    }
}

/// <summary>
/// Karten (GR-V-03, GR-A-07, GR-K-01 … GR-K-05). Interne Bausteine von <see cref="GameRules"/>.
/// </summary>
internal static class CardRules
{
    /// <summary>GR-V-03: ab so vielen Handkarten muss vor dem Setzen getauscht werden.</summary>
    public const int MandatoryTradeHandSize = 5;

    /// <summary>GR-K-05: ab so vielen Karten nach einer Eliminierung muss sofort getauscht werden.</summary>
    public const int ForcedTradeHandSize = 6;

    public const int TradeBonusArmies = 2;

    public static EngineResult<ActionOutcome> Trade(MapDefinition map, GameState state, int playerId, TradeCards action)
    {
        if (playerId != state.CurrentPlayer)
        {
            return GameRules.Fail(ActionErrors.NotYourTurn, $"Spieler {state.CurrentPlayer} ist an der Reihe, nicht {playerId}.");
        }

        if (state.Phase is not (GamePhase.Reinforce or GamePhase.ForcedTrade))
        {
            return GameRules.Fail(ActionErrors.WrongPhase, $"Tauschen ist in Phase {state.Phase} nicht erlaubt.");
        }

        var cards = new[] { action.Card1, action.Card2, action.Card3 };
        var hand = state.Hands[playerId];
        if (cards.Any(c => c is null) || cards.Distinct(StringComparer.Ordinal).Count() != 3 || cards.Any(c => !hand.Contains(c)))
        {
            return GameRules.Fail(ActionErrors.CardNotInHand, "Getauscht werden drei verschiedene eigene Handkarten.");
        }

        var rule = ValueRule(state);
        if (!rule.IsValidSet([.. cards.Select(c => map.GetTerritory(c).Card)]))
        {
            return GameRules.Fail(ActionErrors.InvalidSet, "Gültig sind drei gleiche oder drei verschiedene Symbole (GR-K-01).");
        }

        // GR-K-04: +2 auf genau ein eigenes Land der getauschten Karten, höchstens einmal je Zug.
        var ownedCards = cards.Where(c => state.Territories[c].Owner == playerId).ToList();
        var bonusPossible = !state.TradeBonusUsedThisTurn && ownedCards.Count > 0;
        string? bonusTerritory = null;
        if (action.BonusTerritory is not null)
        {
            if (!bonusPossible || !ownedCards.Contains(action.BonusTerritory, StringComparer.Ordinal))
            {
                return GameRules.Fail(ActionErrors.InvalidBonusTerritory,
                    "Bonus nur auf ein eigenes Land der getauschten Karten und nur einmal je Zug (GR-K-04).");
            }

            bonusTerritory = action.BonusTerritory;
        }
        else if (bonusPossible)
        {
            bonusTerritory = ownedCards[0];
        }

        // GR-K-02
        var tradeNumber = state.TradeCount + 1;
        var armies = rule.Value(tradeNumber);
        var player = state.Players[playerId];
        var next = state with
        {
            Hands = state.Hands.SetItem(playerId, [.. hand.Where(c => !cards.Contains(c, StringComparer.Ordinal))]),
            DiscardPile = state.DiscardPile.AddRange(cards),
            TradeCount = tradeNumber,
            PlacementQuota = state.PlacementQuota + armies,
            Players = state.Players.SetItem(playerId, player with { ArmiesToPlace = player.ArmiesToPlace + armies }),
        };

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new CardsTraded(playerId, [.. cards], tradeNumber, armies));
        if (bonusTerritory is not null)
        {
            var t = next.Territories[bonusTerritory];
            next = next with
            {
                Territories = next.Territories.SetItem(bonusTerritory, t with { Armies = t.Armies + TradeBonusArmies }),
                TradeBonusUsedThisTurn = true,
            };
            events.Add(new TradeBonusPlaced(playerId, bonusTerritory, TradeBonusArmies));
        }

        return EngineResult<ActionOutcome>.Success(new ActionOutcome(next, events.ToImmutable()));
    }

    /// <summary>GR-V-03/GR-K-05: Setzen ist erst erlaubt, wenn der Spieler weniger als 5 Handkarten hat.</summary>
    public static bool TradeRequired(GameState state, int playerId) =>
        state.Phase is GamePhase.Reinforce or GamePhase.ForcedTrade && state.Hands[playerId].Length >= MandatoryTradeHandSize;

    /// <summary>GR-A-07: Wer im Zug erobert hat, zieht am Zugende eine Karte; leerer Stapel → Ablage mischen.</summary>
    public static (GameState State, ImmutableArray<GameEvent> Events) DrawAtTurnEnd(GameState state, int playerId, IRandomSource random)
    {
        if (!state.ConqueredThisTurn)
        {
            return (state, []);
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        if (state.DrawPile.IsEmpty && !state.DiscardPile.IsEmpty)
        {
            state = state with { DrawPile = [.. random.Shuffle(state.DiscardPile)], DiscardPile = [] };
            events.Add(new DeckReshuffled(state.DrawPile.Length));
        }

        if (state.DrawPile.IsEmpty)
        {
            return (state, events.ToImmutable());
        }

        var card = state.DrawPile[0];
        state = state with
        {
            DrawPile = state.DrawPile.RemoveAt(0),
            Hands = state.Hands.SetItem(playerId, state.Hands[playerId].Add(card)),
        };
        events.Add(new CardDrawn(playerId, card));
        return (state, events.ToImmutable());
    }

    /// <summary>GR-K-05: Der Eliminierer erhält die Handkarten des Ausgeschiedenen.</summary>
    public static (GameState State, GameEvent? Event) TransferHand(GameState state, int from, int to)
    {
        var cards = state.Hands[from];
        if (cards.IsEmpty)
        {
            return (state, null);
        }

        var next = state with
        {
            Hands = state.Hands.SetItem(from, []).SetItem(to, state.Hands[to].AddRange(cards)),
        };
        return (next, new CardsTransferred(from, to, cards));
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1859", Justification = "Erweiterungsstelle für feste Werte und Joker (E-4)")]
    private static ICardValueRule ValueRule(GameState state) => state.Rules.CardValues switch
    {
        CardValueRule.Escalating => EscalatingCardValues.Instance,
        _ => throw new InvalidOperationException($"Kartenwerte {state.Rules.CardValues} sind nicht implementiert."),
    };
}
