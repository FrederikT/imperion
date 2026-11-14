using Conquer.Engine.Actions;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;

namespace Conquer.Engine.Tests;

/// <summary>Testhilfen für Szenarien auf der Classic-Karte (TEST_STRATEGY §2).</summary>
internal static class Scenario
{
    public static readonly MapDefinition Map = MapLoader.Parse(File.ReadAllText(TestData.Path("maps", "classic", "map.json")));

    public static SeatDefinition[] Seats(int count) =>
        [.. Enumerable.Range(1, count).Select(c => new SeatDefinition(c % 2 == 0 ? SeatKind.Ai : SeatKind.Human, c))];

    public static GameState NewGame(int players, ulong seed = 42, RuleSet? rules = null) =>
        GameSetup.Create(Map, Seats(players), rules ?? RuleSet.Classic, seed).Value.State;

    /// <summary>Wendet eine Aktion an und erwartet Erfolg.</summary>
    public static ActionOutcome Apply(GameState state, int player, GameAction action)
    {
        var result = GameRules.Apply(Map, state, player, action);
        Assert.True(result.IsSuccess, result.Error?.Code + ": " + result.Error?.Message);
        return result.Value;
    }

    /// <summary>Erstes eigenes Land (ordinal) des Spielers.</summary>
    public static string FirstOwned(GameState state, int player) =>
        state.Territories.First(kv => kv.Value.Owner == player).Key;

    /// <summary>Spielt die initiale Setzrunde deterministisch zu Ende (jeder setzt auf sein erstes Land).</summary>
    public static GameState CompleteInitialPlacement(GameState state)
    {
        var guard = 0;
        while (state.Phase == GamePhase.InitialPlacement)
        {
            Assert.True(guard++ < 1000, "Setzrunde endet nicht");
            var p = state.CurrentPlayer;
            state = Apply(state, p, new PlaceArmies(FirstOwned(state, p), state.PlacementQuota)).State;
        }

        return state;
    }

    /// <summary>Setzt den Besitzer der angegebenen Länder (für Verstärkungsszenarien).</summary>
    public static GameState WithOwner(GameState state, int owner, IEnumerable<string> territories) =>
        state with
        {
            Territories = territories.Aggregate(state.Territories, (acc, id) => acc.SetItem(id, acc[id] with { Owner = owner })),
        };

    public static IEnumerable<string> Continent(string continentId) => Map.TerritoriesOf(continentId).Select(t => t.Id);

    /// <summary>Setzrunde und Verstärkung des ersten Zuges erledigt; der erste Spieler steht in der Angriffsphase.</summary>
    public static GameState InAttackPhase(int players, ulong seed = 42)
    {
        var state = CompleteInitialPlacement(NewGame(players, seed));
        var p = state.CurrentPlayer;
        return Apply(state, p, new PlaceArmies(FirstOwned(state, p), state.PlacementQuota)).State;
    }

    /// <summary>Wie <see cref="InAttackPhase"/>, danach Ende der Angriffsphase: der erste Spieler steht in der Bewegungsphase.</summary>
    public static GameState InFortifyPhase(int players, ulong seed = 42)
    {
        var attack = InAttackPhase(players, seed);
        return Apply(attack, attack.CurrentPlayer, new EndAttack()).State;
    }

    /// <summary>Gibt dem Spieler genau diese Handkarten; sie werden aus Nachzieh- und Ablagestapel genommen (42 bleiben erhalten).</summary>
    public static GameState WithHand(GameState state, int player, params string[] cards)
    {
        var returned = state.Hands[player];
        return state with
        {
            Hands = state.Hands.SetItem(player, [.. cards]),
            DrawPile = [.. state.DrawPile.Where(c => !cards.Contains(c)).Concat(returned.Where(c => !cards.Contains(c)))],
            DiscardPile = [.. state.DiscardPile.Where(c => !cards.Contains(c))],
        };
    }

    /// <summary>Länder (= Karten) eines Symbols, ordinal.</summary>
    public static string[] CardsOf(CardSymbol symbol) =>
        [.. Map.Territories.Where(t => t.Card == symbol).Select(t => t.Id).Order(StringComparer.Ordinal)];

    /// <summary>Alle Karten (42, mit Joker 44) liegen genau einmal in Händen, Nachzieh- oder Ablagestapel.</summary>
    public static void AssertCardsConserved(GameState state)
    {
        var all = state.Hands.SelectMany(h => h).Concat(state.DrawPile).Concat(state.DiscardPile).ToList();
        var expected = CardDeck.All(Map, state.Rules);
        Assert.Equal(expected.Length, all.Count);
        Assert.Equal(expected, all.Order(StringComparer.Ordinal));
    }

    /// <summary>Setzt Besitzer und Truppen einzelner Länder (für Kampfszenarien).</summary>
    public static GameState Arrange(GameState state, params (string Id, int Owner, int Armies)[] territories) =>
        state with
        {
            Territories = territories.Aggregate(state.Territories, (acc, t) => acc.SetItem(t.Id, new TerritoryState(t.Owner, t.Armies))),
        };

    /// <summary>Wendet eine Aktion mit festgelegten Würfeln an und erwartet Erfolg; alle Skriptwerte müssen verbraucht sein.</summary>
    public static ActionOutcome ApplyWithDice(GameState state, int player, GameAction action, params int[] faces)
    {
        var dice = ScriptedRandomSource.Dice(faces);
        var result = GameRules.Apply(Map, state, player, action, dice);
        Assert.True(result.IsSuccess, result.Error?.Code + ": " + result.Error?.Message);
        Assert.Equal(0, dice.Remaining);
        return result.Value;
    }
}
