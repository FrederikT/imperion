using System.Text.Json;
using Conquer.Engine.Maps;

namespace Conquer.Engine.Tests.Maps;

/// <summary>Invarianten der Classic-Karte (MAP_DATA.md §3, MD-1 … MD-9).</summary>
public class ClassicMapTests
{
    private static readonly string MapJson = File.ReadAllText(TestData.Path("maps", "classic", "map.json"));
    private static readonly MapDefinition Map = MapLoader.Parse(MapJson);

    [Fact]
    public void MD1_Has42TerritoriesIn6ContinentsWithClassicSizes()
    {
        Assert.Equal(42, Map.Territories.Count);
        Assert.Equal(
            ["north-america", "south-america", "europe", "africa", "asia", "australia"],
            Map.Continents.Select(c => c.Id));
        Assert.Equal([9, 4, 7, 6, 12, 4], Map.Continents.Select(c => Map.TerritoriesOf(c.Id).Count));
    }

    [Fact]
    public void MD2_ContinentBonuses()
    {
        Assert.Equal([5, 2, 5, 3, 7, 2], Map.Continents.Select(c => c.Bonus));
    }

    [Fact]
    public void MD3_EdgesAreUndirectedWithoutSelfEdgesOrDuplicates()
    {
        Assert.All(Map.Edges, e => Assert.True(string.CompareOrdinal(e.A, e.B) < 0, $"{e.A}–{e.B} nicht sortiert"));
        Assert.Equal(Map.Edges.Count, Map.Edges.Distinct().Count());
        Assert.All(Map.Territories, t => Assert.All(Map.NeighborsOf(t.Id), n => Assert.Contains(t.Id, Map.NeighborsOf(n))));
        Assert.Equal(83, Map.Edges.Count);
    }

    [Fact]
    public void MD4_GraphIsConnected()
    {
        var visited = new HashSet<string>(StringComparer.Ordinal) { "alaska" };
        var queue = new Queue<string>(visited);
        while (queue.TryDequeue(out var cur))
        {
            foreach (var n in Map.NeighborsOf(cur).Where(visited.Add))
            {
                queue.Enqueue(n);
            }
        }

        Assert.Equal(Map.Territories.Count, visited.Count);
    }

    [Fact]
    public void MD5_CardsAre14Per14Per14_OnePerTerritory()
    {
        var counts = Map.Territories.GroupBy(t => t.Card).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(14, counts[CardSymbol.Infantry]);
        Assert.Equal(14, counts[CardSymbol.Cavalry]);
        Assert.Equal(14, counts[CardSymbol.Artillery]);
    }

    [Fact]
    public void MD6_FifteenMissionsReferenceExistingContinentsAndThemeColors()
    {
        using var colors = JsonDocument.Parse(File.ReadAllText(TestData.Path("themes", "classic", "colors.json")));
        var colorIds = colors.RootElement.GetProperty("colors").EnumerateArray().Select(c => c.GetProperty("id").GetInt32()).ToHashSet();

        Assert.Equal([1, 2, 3, 4, 5, 6], colorIds.Order());
        Assert.Equal(Enumerable.Range(1, 15), Map.Missions.Select(m => m.Id));
        Assert.All(Map.Missions.OfType<ContinentsMission>().SelectMany(m => m.ContinentIds), c => Map.GetContinent(c));

        var eliminate = Map.Missions.OfType<EliminateColorMission>().ToList();
        Assert.Equal(6, eliminate.Count);
        Assert.Equal(colorIds.Order(), eliminate.Select(m => m.ColorId).Order());
        Assert.All(eliminate, m => Assert.Equal(new TerritoriesMission(m.Id, 24, 1), m.Fallback));
    }

    [Fact]
    public void MD6_MissionParametersMatchRules()
    {
        Assert.Equal(new TerritoriesMission(8, 24, 1), Map.Missions[7]);
        Assert.Equal(new TerritoriesMission(9, 18, 2), Map.Missions[8]); // GR-S-06
        var first = Assert.IsType<ContinentsMission>(Map.Missions[0]);
        Assert.Equal(["europe", "australia"], first.ContinentIds);
        Assert.True(first.PlusAnyContinent); // GR-S-04
    }

    [Theory]
    [InlineData("central-america", "venezuela")]
    [InlineData("scandinavia", "ukraine")]
    public void MD7_CorrectedEdgesArePresentInBothDirections(string a, string b)
    {
        Assert.True(Map.AreAdjacent(a, b));
        Assert.True(Map.AreAdjacent(b, a));
    }

    [Fact]
    public void MD7_CorrectionsAreDocumentedInFile()
    {
        using var doc = JsonDocument.Parse(MapJson);
        var corrections = doc.RootElement.GetProperty("corrections").EnumerateArray()
            .Select(c => (c.GetProperty("legacyFrom").GetInt32(), c.GetProperty("legacyTo").GetInt32()))
            .ToList();
        Assert.Equal([(3, 13), (19, 17)], corrections);
    }

    [Fact]
    public void MD8_EveryTerritoryHasGeometryAndLabelPosition()
    {
        using var doc = JsonDocument.Parse(MapJson);
        var geometry = doc.RootElement.GetProperty("geometry").GetProperty("territories");

        Assert.Equal(
            Map.Territories.Select(t => t.Id).Order(StringComparer.Ordinal),
            geometry.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.All(geometry.EnumerateObject(), p =>
        {
            Assert.StartsWith("M", p.Value.GetProperty("svgPath").GetString(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(2, p.Value.GetProperty("labelPosition").GetArrayLength());
        });
    }

    [Fact]
    public void MD9_TwentyFourSeaRoutesEachMatchAnEdge()
    {
        using var doc = JsonDocument.Parse(MapJson);
        var routes = doc.RootElement.GetProperty("geometry").GetProperty("seaRoutes").EnumerateArray()
            .Select(r => (From: r.GetProperty("from").GetString()!, To: r.GetProperty("to").GetString()!))
            .ToList();

        Assert.Equal(24, routes.Count);
        Assert.Equal(routes.Count, routes.Distinct().Count());
        Assert.All(routes, r => Assert.True(Map.AreAdjacent(r.From, r.To), $"{r.From}–{r.To} ist keine Kante"));
        Assert.DoesNotContain(routes, r => r is ("alaska", "kamchatka"));
    }

    [Fact]
    public void Territories_HaveUniqueLegacyIds1To42()
    {
        Assert.Equal(Enumerable.Range(1, 42), Map.Territories.Select(t => t.LegacyId));
    }
}
