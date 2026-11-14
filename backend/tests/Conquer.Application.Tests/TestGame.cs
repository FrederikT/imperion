using Conquer.Application.Games;
using Conquer.Engine;
using Conquer.Engine.Actions;
using Conquer.Engine.Maps;
using Conquer.Engine.State;

namespace Conquer.Application.Tests;

internal static class TestGame
{
    public static readonly MapDefinition Map =
        MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "classic", "map.json")));

    public static SeatRequest[] Seats(int count) =>
        [.. Enumerable.Range(1, count).Select(i => new SeatRequest($"Spieler {i}", i == 2 ? SeatKind.Ai : SeatKind.Human, i))];

    public static async Task<(GameService Service, InMemoryGameRepository Repository, CreatedGame Game, GameSession Session)> CreateAsync(int players = 3, ulong seed = 42)
    {
        var repository = new InMemoryGameRepository();
        var service = new GameService(Map, repository);
        var created = (await service.CreateGameAsync(Seats(players), seed: seed)).Value;
        var session = (await service.GetAsync(created.GameId))!;
        return (service, repository, created, session);
    }

    /// <summary>Gültige Aktion für den Aktiven: setzen auf das erste eigene Land bzw. Phasen beenden.</summary>
    public static GameAction NextSimpleAction(GameState state)
    {
        var p = state.CurrentPlayer;
        var own = state.Territories.First(kv => kv.Value.Owner == p).Key;
        return state.Phase switch
        {
            GamePhase.InitialPlacement or GamePhase.Reinforce => new PlaceArmies(own, state.PlacementQuota),
            GamePhase.Attack => new EndAttack(),
            GamePhase.Fortify => new EndTurn(),
            _ => throw new InvalidOperationException(state.Phase.ToString()),
        };
    }

    /// <summary>Spielt <paramref name="count"/> Aktionen direkt über die Engine (ohne Sitzung).</summary>
    public static GameState Advance(GameState state, int count)
    {
        for (var i = 0; i < count; i++)
        {
            state = GameRules.Apply(Map, state, state.CurrentPlayer, NextSimpleAction(state)).Value.State;
        }

        return state;
    }
}
