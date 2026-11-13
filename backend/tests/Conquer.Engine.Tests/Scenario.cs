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
}
