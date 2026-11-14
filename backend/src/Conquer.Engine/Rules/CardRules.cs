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

    /// <summary>
    /// Einheiten für den <paramref name="tradeNumber"/>-ten Tausch der Partie (ab 1) mit diesen Symbolen. Steigende Werte
    /// hängen nur vom Zähler ab, feste nur von den Symbolen (GR-K-02/GR-K-03).
    /// </summary>
    int Value(int tradeNumber, IReadOnlyList<CardSymbol> symbols);

    /// <summary>Wert unabhängig von den Symbolen (für die Anzeige des nächsten Tauschs), sonst <c>null</c>.</summary>
    int? NextValue(int tradeNumber);
}

/// <summary>GR-K-01 und GR-K-06: gültige Sätze, mit Joker als Ersatz für jedes Symbol.</summary>
public static class CardSets
{
    /// <summary>Drei Karten; drei gleiche oder drei verschiedene Symbole. Mit mindestens einem Joker immer gültig.</summary>
    public static bool IsValid(IReadOnlyList<CardSymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        if (symbols.Count != 3)
        {
            return false;
        }

        if (symbols.Contains(CardSymbol.Joker))
        {
            return true;
        }

        return symbols.Distinct().Count() is 1 or 3;
    }

    /// <summary>
    /// Alle Belegungen der Joker mit Landsymbolen, die einen gültigen Satz ergeben (ohne Joker: die Symbole selbst).
    /// Grundlage für GR-K-06 „höchster möglicher Wert“.
    /// </summary>
    public static IEnumerable<CardSymbol[]> Completions(IReadOnlyList<CardSymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        CardSymbol[] land = [CardSymbol.Infantry, CardSymbol.Cavalry, CardSymbol.Artillery];
        IEnumerable<CardSymbol[]> options = [[]];
        foreach (var symbol in symbols)
        {
            var choices = symbol == CardSymbol.Joker ? land : [symbol];
            options = options.SelectMany(o => choices.Select(c => (CardSymbol[])[.. o, c]));
        }

        return options.Where(o => o.Distinct().Count() is 1 or 3);
    }
}

/// <summary>Standard <c>Escalating</c> (GR-K-02): 4, 6, 8, 10, 12, 15, danach jeweils +5.</summary>
public sealed class EscalatingCardValues : ICardValueRule
{
    private static readonly int[] FirstValues = [4, 6, 8, 10, 12, 15];

    public static EscalatingCardValues Instance { get; } = new();

    public bool IsValidSet(IReadOnlyList<CardSymbol> symbols) => CardSets.IsValid(symbols);

    public int Value(int tradeNumber, IReadOnlyList<CardSymbol> symbols) => ValueAt(tradeNumber);

    public int? NextValue(int tradeNumber) => ValueAt(tradeNumber);

    /// <summary>Wert des <paramref name="tradeNumber"/>-ten Tauschs (ab 1).</summary>
    public static int ValueAt(int tradeNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tradeNumber, 1);
        return tradeNumber <= FirstValues.Length
            ? FirstValues[tradeNumber - 1]
            : FirstValues[^1] + (5 * (tradeNumber - FirstValues.Length));
    }
}

/// <summary>
/// Option <c>Fixed</c> (GR-K-03): 3× Infanterie = 4, 3× Kavallerie = 6, 3× Artillerie = 8, je eine = 10. Mit Joker zählt
/// der höchste mögliche Wert (GR-K-06).
/// </summary>
public sealed class FixedCardValues : ICardValueRule
{
    public static FixedCardValues Instance { get; } = new();

    public bool IsValidSet(IReadOnlyList<CardSymbol> symbols) => CardSets.IsValid(symbols);

    public int Value(int tradeNumber, IReadOnlyList<CardSymbol> symbols)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(tradeNumber, 1);
        if (!IsValidSet(symbols))
        {
            throw new ArgumentException("Kein gültiger Satz.", nameof(symbols));
        }

        return CardSets.Completions(symbols).Max(ValueOf);
    }

    public int? NextValue(int tradeNumber) => null;

    private static int ValueOf(CardSymbol[] set) => set.Distinct().Count() == 3
        ? 10
        : set[0] switch
        {
            CardSymbol.Infantry => 4,
            CardSymbol.Cavalry => 6,
            CardSymbol.Artillery => 8,
            _ => throw new ArgumentOutOfRangeException(nameof(set)),
        };
}

/// <summary>Kartenstapel: Länderkarten und optional Joker (GR-K-06/GR-K-07).</summary>
public static class CardDeck
{
    /// <summary>Karten-IDs der Joker (Option <c>Jokers = Classic</c>); sie gehören zu keinem Land.</summary>
    public static ImmutableArray<string> JokerIds { get; } = ["joker-1", "joker-2"];

    public static bool IsJoker(string cardId) => JokerIds.Contains(cardId, StringComparer.Ordinal);

    /// <summary>Symbol einer Karte (Karten-ID = Land-ID oder Joker-ID).</summary>
    public static CardSymbol SymbolOf(MapDefinition map, string cardId)
    {
        ArgumentNullException.ThrowIfNull(map);
        return IsJoker(cardId) ? CardSymbol.Joker : map.GetTerritory(cardId).Card;
    }

    /// <summary>Alle Karten einer Partie, ordinal sortiert (vor dem Mischen).</summary>
    public static ImmutableArray<string> All(MapDefinition map, RuleSet rules)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(rules);
        var ids = map.Territories.Select(t => t.Id);
        if (rules.Jokers == JokerRule.Classic)
        {
            ids = ids.Concat(JokerIds);
        }

        return [.. ids.Order(StringComparer.Ordinal)];
    }

    /// <summary>Wertregel aus dem RuleSet.</summary>
    public static ICardValueRule ValueRule(RuleSet rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.CardValues switch
        {
            CardValueRule.Escalating => EscalatingCardValues.Instance,
            CardValueRule.Fixed => FixedCardValues.Instance,
            _ => throw new InvalidOperationException($"Kartenwerte {rules.CardValues} sind nicht implementiert."),
        };
    }
}

/// <summary>
/// Karten (GR-V-03, GR-A-07, GR-K-01 … GR-K-07). Interne Bausteine von <see cref="GameRules"/>.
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

        var rule = CardDeck.ValueRule(state.Rules);
        CardSymbol[] symbols = [.. cards.Select(c => CardDeck.SymbolOf(map, c))];
        if (!rule.IsValidSet(symbols))
        {
            return GameRules.Fail(ActionErrors.InvalidSet, "Gültig sind drei gleiche oder drei verschiedene Symbole, mit Joker jede Kombination (GR-K-01, GR-K-06).");
        }

        // GR-K-04/GR-K-07: +2 auf genau ein eigenes Land der getauschten Karten (Joker zählen nicht), höchstens einmal je Zug.
        var ownedCards = cards.Where(c => !CardDeck.IsJoker(c) && state.Territories[c].Owner == playerId).ToList();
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
        var armies = rule.Value(tradeNumber, symbols);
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
}
