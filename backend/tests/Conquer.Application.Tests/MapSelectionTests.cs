using Conquer.Application.Games;
using Conquer.Application.Lobbies;
using Conquer.Engine.Maps;

namespace Conquer.Application.Tests;

/// <summary>Kartenwahl (ADR-0009): Standardkarte, unbekannte ID, Neustart, Lobby-Optionen.</summary>
public sealed class MapSelectionTests
{
    private static readonly MapDefinition Antike =
        MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "antike", "map.json")));

    private static GameService Service(InMemoryGameRepository repository) => new([TestGame.Map, Antike], repository);

    [Fact]
    public async Task CreateGame_UsesDefaultOrChosenMap_AndRejectsUnknown()
    {
        var service = Service(new InMemoryGameRepository());

        var byDefault = (await service.CreateGameAsync(TestGame.Seats(3), seed: 1)).Value;
        var chosen = (await service.CreateGameAsync(TestGame.Seats(3), seed: 1, mapId: "antike")).Value;
        var unknown = await service.CreateGameAsync(TestGame.Seats(3), seed: 1, mapId: "atlantis");

        Assert.Equal("classic", (await service.GetAsync(byDefault.GameId))!.State.MapId);
        Assert.Equal("antike", (await service.GetAsync(chosen.GameId))!.State.MapId);
        Assert.Equal(GameService.UnknownMap, unknown.Error!.Code);
        Assert.True(service.HasMap("antike"));
        Assert.False(service.HasMap(null));
    }

    [Fact]
    public async Task GetAfterRestart_RestoresTheGamesMap_AndFailsWhenItIsNotRegistered()
    {
        var repository = new InMemoryGameRepository();
        var id = (await Service(repository).CreateGameAsync(TestGame.Seats(3), seed: 1, mapId: "antike")).Value.GameId;

        var restored = (await Service(repository).GetAsync(id))!;
        Assert.Equal("antike", restored.Map.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => new GameService(TestGame.Map, repository).GetAsync(id));
    }

    [Fact]
    public async Task Lobby_ValidatesMapAndStartsTheGameOnIt()
    {
        var games = Service(new InMemoryGameRepository());
        var lobbies = new LobbyService(games);

        Assert.Equal(LobbyErrors.InvalidOptions, lobbies.Create("Anna", 1, true, new LobbyOptions(Map: "atlantis")).Error!.Code);
        var created = lobbies.Create("Anna", 1, true, new LobbyOptions(Map: "antike")).Value;
        Assert.Equal(LobbyErrors.InvalidOptions, lobbies.SetOptions(created.Lobby.Id, created.Token!, new LobbyOptions(Map: "atlantis")).Error!.Code);

        var ben = lobbies.Join(created.Lobby.Code, "Ben").Value.Token!;
        lobbies.SetReady(created.Lobby.Id, ben, true);
        var gameId = (await lobbies.StartAsync(created.Lobby.Id, created.Token!, seed: 5)).Value.GameId!.Value;

        Assert.Equal("antike", (await games.GetAsync(gameId))!.Map.Id);
    }
}
