using System.Text.Json;
using Conquer.Engine.Maps;

namespace Conquer.Engine.Tests.Maps;

/// <summary>Invarianten der Karte „Antike“ (zweite Karte, ADR-0009).</summary>
public class AntikeMapTests
{
    private static readonly string MapJson = File.ReadAllText(TestData.Path("maps", "antike", "map.json"));
    private static readonly MapDefinition Map = MapLoader.Parse(MapJson);

    [Fact]
    public void HasIdAnd42TerritoriesInTheClassicContinentsWithBonuses()
    {
        Assert.Equal("antike", Map.Id);
        Assert.Equal(42, Map.Territories.Count);
        Assert.Equal(
            ["north-america", "south-america", "europe", "africa", "asia", "australia"],
            Map.Continents.Select(c => c.Id));
        Assert.Equal([8, 5, 8, 6, 11, 4], Map.Continents.Select(c => Map.TerritoriesOf(c.Id).Count));
        Assert.Equal([5, 3, 5, 3, 7, 2], Map.Continents.Select(c => c.Bonus));
    }

    [Fact]
    public void CardsAre14Per14Per14()
    {
        var counts = Map.Territories.GroupBy(t => t.Card).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(14, counts[CardSymbol.Infantry]);
        Assert.Equal(14, counts[CardSymbol.Cavalry]);
        Assert.Equal(14, counts[CardSymbol.Artillery]);
    }

    [Fact]
    public void MissionsAreIdenticalToClassic()
    {
        static string Missions(string file)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(TestData.Path("maps", file, "map.json")));
            return doc.RootElement.GetProperty("logic").GetProperty("missions").GetRawText();
        }

        Assert.Equal(Missions("classic"), Missions("antike"));
    }

    [Fact]
    public void EveryTerritoryHasGeometryAndGermanName_AndSeaRoutesAreEdges()
    {
        using var doc = JsonDocument.Parse(MapJson);
        var geometry = doc.RootElement.GetProperty("geometry");
        var names = doc.RootElement.GetProperty("i18n").GetProperty("de").GetProperty("territories");

        Assert.All(Map.Territories, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(geometry.GetProperty("territories").GetProperty(t.Id).GetProperty("svgPath").GetString()), t.Id);
            Assert.False(string.IsNullOrWhiteSpace(names.GetProperty(t.Id).GetString()), t.Id);
        });
        Assert.All(geometry.GetProperty("seaRoutes").EnumerateArray(), r =>
        {
            var (from, to) = (r.GetProperty("from").GetString()!, r.GetProperty("to").GetString()!);
            Assert.True(string.CompareOrdinal(from, to) < 0, $"{from}–{to} nicht sortiert");
            Assert.True(Map.AreAdjacent(from, to), $"{from}–{to} ist keine Kante");
        });
    }

    [Fact]
    public void EveryTerritoryHasANeighbor_AndBeringStraitIsAnEdge()
    {
        // Zusammenhang prüft MapLoader; hier: kein Gebiet isoliert, Kante über den Kartenrand ohne Linie vorhanden
        Assert.All(Map.Territories, t => Assert.NotEmpty(Map.NeighborsOf(t.Id)));
        Assert.True(Map.AreAdjacent("beringia", "hyperborea"));
    }

    [Theory]
    [InlineData("hispania", "roma")]
    [InlineData("thule", "vinland")]
    public void SeaRoutesRequestedByTheOwnerExist(string a, string b)
    {
        // E-48: Seewege über das westliche Mittelmeer und die Labradorsee
        Assert.True(Map.AreAdjacent(a, b));
    }
}
