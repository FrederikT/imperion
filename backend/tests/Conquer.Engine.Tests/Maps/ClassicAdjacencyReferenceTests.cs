using Conquer.Engine.Maps;

namespace Conquer.Engine.Tests.Maps;

/// <summary>
/// E-7: Alle Verbindungen der Classic-Karte gegen eine unabhängig gepflegte Referenzliste des klassischen
/// Spielbretts (83 Kanten). Die Liste ist bewusst hier von Hand geführt und nicht aus <c>map.json</c> abgeleitet,
/// damit ein Fehler im Generator oder in den Legacy-Daten auffällt (Konsistenz, Vollständigkeit, Bidirektionalität).
/// Eine einseitige Legacy-Verbindung kann nur im Generator entstehen; sie fällt im exakten Abgleich
/// <see cref="E7_MapEdgesMatchReferenceExactly"/> auf. Der Bidirektionalitätstest sichert die Symmetrie von
/// <see cref="MapDefinition"/>.
/// </summary>
public class ClassicAdjacencyReferenceTests
{
    private static readonly MapDefinition Map = MapLoader.Parse(File.ReadAllText(TestData.Path("maps", "classic", "map.json")));

    private static readonly (string A, string B)[] Reference =
    [
        // Nordamerika (19, inkl. Übergänge)
        ("alaska", "alberta"), ("alaska", "northwest-territory"), ("alaska", "kamchatka"),
        ("alberta", "northwest-territory"), ("alberta", "ontario"), ("alberta", "western-united-states"),
        ("central-america", "eastern-united-states"), ("central-america", "western-united-states"),
        ("central-america", "venezuela"),
        ("eastern-united-states", "ontario"), ("eastern-united-states", "quebec"),
        ("eastern-united-states", "western-united-states"),
        ("greenland", "northwest-territory"), ("greenland", "ontario"), ("greenland", "quebec"),
        ("greenland", "iceland"),
        ("northwest-territory", "ontario"), ("ontario", "quebec"), ("ontario", "western-united-states"),

        // Südamerika (6)
        ("argentina", "brazil"), ("argentina", "peru"), ("brazil", "peru"), ("brazil", "venezuela"),
        ("brazil", "north-africa"), ("peru", "venezuela"),

        // Europa (19)
        ("great-britain", "iceland"), ("great-britain", "northern-europe"), ("great-britain", "scandinavia"),
        ("great-britain", "western-europe"), ("iceland", "scandinavia"),
        ("northern-europe", "scandinavia"), ("northern-europe", "southern-europe"), ("northern-europe", "ukraine"),
        ("northern-europe", "western-europe"), ("scandinavia", "ukraine"),
        ("southern-europe", "ukraine"), ("southern-europe", "western-europe"), ("southern-europe", "egypt"),
        ("southern-europe", "north-africa"), ("southern-europe", "middle-east"),
        ("ukraine", "afghanistan"), ("ukraine", "middle-east"), ("ukraine", "ural"),
        ("western-europe", "north-africa"),

        // Afrika (11)
        ("congo", "east-africa"), ("congo", "north-africa"), ("congo", "south-africa"),
        ("east-africa", "egypt"), ("east-africa", "madagascar"), ("east-africa", "north-africa"),
        ("east-africa", "south-africa"), ("east-africa", "middle-east"),
        ("egypt", "north-africa"), ("egypt", "middle-east"), ("madagascar", "south-africa"),

        // Asien (23)
        ("afghanistan", "china"), ("afghanistan", "india"), ("afghanistan", "middle-east"), ("afghanistan", "ural"),
        ("china", "india"), ("china", "mongolia"), ("china", "siam"), ("china", "siberia"), ("china", "ural"),
        ("india", "middle-east"), ("india", "siam"),
        ("irkutsk", "kamchatka"), ("irkutsk", "mongolia"), ("irkutsk", "siberia"), ("irkutsk", "yakutsk"),
        ("japan", "kamchatka"), ("japan", "mongolia"), ("kamchatka", "mongolia"), ("kamchatka", "yakutsk"),
        ("mongolia", "siberia"), ("siam", "indonesia"), ("siberia", "ural"), ("siberia", "yakutsk"),

        // Australien (5)
        ("eastern-australia", "new-guinea"), ("eastern-australia", "western-australia"),
        ("indonesia", "new-guinea"), ("indonesia", "western-australia"), ("new-guinea", "western-australia"),
    ];

    private static HashSet<Edge> ReferenceEdges() =>
        Reference.Select(p => string.CompareOrdinal(p.A, p.B) < 0 ? new Edge(p.A, p.B) : new Edge(p.B, p.A)).ToHashSet();

    [Fact]
    public void E7_ReferenceListItselfIsConsistent()
    {
        Assert.Equal(83, Reference.Length);
        Assert.Equal(83, ReferenceEdges().Count); // keine Duplikate, auch nicht in Gegenrichtung
        Assert.DoesNotContain(Reference, p => p.A == p.B);
        Assert.Equal(
            Map.Territories.Select(t => t.Id).Order(StringComparer.Ordinal),
            Reference.SelectMany(p => new[] { p.A, p.B }).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void E7_MapEdgesMatchReferenceExactly()
    {
        var actual = Map.Edges.ToHashSet();
        var expected = ReferenceEdges();

        Assert.Empty(expected.Except(actual)); // Vollständigkeit: keine fehlende Kante
        Assert.Empty(actual.Except(expected)); // Konsistenz: keine zusätzliche Kante
    }

    [Fact]
    public void E7_EveryReferenceEdgeIsBidirectional()
    {
        Assert.All(Reference, p =>
        {
            Assert.True(Map.AreAdjacent(p.A, p.B), $"{p.A} → {p.B}");
            Assert.True(Map.AreAdjacent(p.B, p.A), $"{p.B} → {p.A}");
        });
    }

    [Fact]
    public void E7_NeighborCountsMatchReference()
    {
        var expected = Reference.SelectMany(p => new[] { p.A, p.B }).GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());

        Assert.All(Map.Territories, t => Assert.Equal(expected.GetValueOrDefault(t.Id), Map.NeighborsOf(t.Id).Count));
        Assert.All(Map.Territories, t => Assert.NotEmpty(Map.NeighborsOf(t.Id)));
    }

    [Fact]
    public void E7_NonNeighborsAreNotAdjacent()
    {
        // Stichproben für häufige Verwechslungen auf dem Brett
        Assert.False(Map.AreAdjacent("alaska", "greenland"));
        Assert.False(Map.AreAdjacent("brazil", "congo"));
        Assert.False(Map.AreAdjacent("egypt", "south-africa"));
        Assert.False(Map.AreAdjacent("scandinavia", "western-europe"));
        Assert.False(Map.AreAdjacent("siam", "new-guinea"));
        Assert.False(Map.AreAdjacent("japan", "china"));
    }
}
