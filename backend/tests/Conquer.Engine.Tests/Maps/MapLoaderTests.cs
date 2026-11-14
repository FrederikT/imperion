using Conquer.Engine.Maps;

namespace Conquer.Engine.Tests.Maps;

/// <summary>Kartenunabhängige Ladevalidierung (ADR-0003) an Minimalkarten.</summary>
public class MapLoaderTests
{
    private const string ValidLogic = """
        "continents": [ { "id": "c1", "legacyId": 1, "bonus": 2 }, { "id": "c2", "legacyId": 2, "bonus": 1 } ],
        "territories": [
          { "id": "a", "legacyId": 1, "continent": "c1", "card": "infantry" },
          { "id": "b", "legacyId": 2, "continent": "c1", "card": "cavalry" },
          { "id": "c", "legacyId": 3, "continent": "c2", "card": "artillery" }
        ],
        "edges": [ ["a", "b"], ["b", "c"] ],
        "missions": [ { "id": 1, "type": "continents", "continents": ["c1"], "plusAnyContinent": false } ]
        """;

    private static string Map(string logic, int schema = 1) =>
        $$"""{ "schemaVersion": {{schema}}, "id": "test", "logic": { {{logic}} }, "geometry": {} }""";

    [Fact]
    public void Parse_ValidMinimalMap()
    {
        var map = MapLoader.Parse(Map(ValidLogic));

        Assert.Equal("test", map.Id);
        Assert.Equal(["a", "c"], map.NeighborsOf("b"));
        Assert.False(map.AreAdjacent("a", "c"));
        Assert.Single(map.Missions);
    }

    [Fact]
    public void Parse_NormalizesEdgeOrientation()
    {
        var map = MapLoader.Parse(Map(ValidLogic.Replace("[\"b\", \"c\"]", "[\"c\", \"b\"]", StringComparison.Ordinal)));

        Assert.Contains(new Edge("b", "c"), map.Edges);
    }

    [Theory]
    [InlineData("[\"b\", \"c\"]", "[\"c\", \"c\"]", "Selbstkante")]
    [InlineData("[\"b\", \"c\"]", "[\"b\", \"x\"]", "unbekanntes Land 'x'")]
    [InlineData("[\"b\", \"c\"]", "[\"b\", \"a\"]", "Doppelte Kante a–b")]
    [InlineData("\"continent\": \"c2\"", "\"continent\": \"c9\"", "unbekannter Kontinent 'c9'")]
    [InlineData("\"card\": \"artillery\"", "\"card\": \"joker\"", "unbekannter Kartentyp 'joker'")]
    [InlineData("\"id\": \"b\"", "\"id\": \"a\"", "Doppelte Land-ID 'a'")]
    [InlineData("\"id\": \"c\"", "\"id\": \"joker-1\"", "Land 'joker-1': ID ist für Joker reserviert")]
    [InlineData("\"continents\": [\"c1\"]", "\"continents\": [\"c7\"]", "Mission 1: unbekannter Kontinent 'c7'")]
    public void Parse_RejectsInvalidLogic(string find, string replace, string expectedError)
    {
        var json = Map(ValidLogic.Replace(find, replace, StringComparison.Ordinal));

        var ex = Assert.Throws<MapValidationException>(() => MapLoader.Parse(json));

        Assert.Contains(ex.Errors, e => e.Contains(expectedError, StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_RejectsDisconnectedGraph()
    {
        var ex = Assert.Throws<MapValidationException>(() =>
            MapLoader.Parse(Map(ValidLogic.Replace(", [\"b\", \"c\"]", string.Empty, StringComparison.Ordinal))));

        Assert.Contains("Graph ist nicht zusammenhängend", ex.Errors);
    }

    [Fact]
    public void Parse_RejectsContinentWithoutTerritories()
    {
        var logic = ValidLogic.Replace("\"bonus\": 1 }", "\"bonus\": 1 }, { \"id\": \"c3\", \"legacyId\": 3, \"bonus\": 1 }", StringComparison.Ordinal);

        var ex = Assert.Throws<MapValidationException>(() => MapLoader.Parse(Map(logic)));

        Assert.Contains("Kontinent 'c3' hat keine Länder", ex.Errors);
    }

    [Fact]
    public void Parse_RejectsUnsupportedSchema()
    {
        var ex = Assert.Throws<MapValidationException>(() => MapLoader.Parse(Map(ValidLogic, schema: 2)));

        Assert.Contains("schemaVersion 2", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{ \"schemaVersion\": 1, \"id\": \"x\" }")]
    public void Parse_RejectsMalformedInput(string json)
    {
        Assert.Throws<MapValidationException>(() => MapLoader.Parse(json));
    }

    [Fact]
    public void Parse_CollectsAllErrors()
    {
        var logic = ValidLogic
            .Replace("[\"a\", \"b\"]", "[\"a\", \"a\"]", StringComparison.Ordinal)
            .Replace("\"card\": \"cavalry\"", "\"card\": \"joker\"", StringComparison.Ordinal);

        var ex = Assert.Throws<MapValidationException>(() => MapLoader.Parse(Map(logic)));

        Assert.True(ex.Errors.Count >= 2);
    }
}
