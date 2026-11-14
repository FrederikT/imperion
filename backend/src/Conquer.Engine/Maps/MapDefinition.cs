namespace Conquer.Engine.Maps;

/// <summary>Kartentyp (Symbol) einer Karte. <see cref="Joker"/> gehört zu keinem Land (GR-K-06/GR-K-07).</summary>
public enum CardSymbol
{
    Infantry,
    Cavalry,
    Artillery,
    Joker,
}

/// <summary>Kontinent mit stabiler ID und Bonus für vollständigen Besitz.</summary>
public sealed record Continent(string Id, int LegacyId, int Bonus);

/// <summary>Land mit stabiler ID, Kontinentzuordnung und Kartensymbol.</summary>
public sealed record Territory(string Id, int LegacyId, string ContinentId, CardSymbol Card);

/// <summary>Ungerichtete Kante; <see cref="A"/> ist ordinal kleiner als <see cref="B"/>.</summary>
public sealed record Edge(string A, string B);

/// <summary>
/// Logischer Teil einer Karte (ADR-0003): nur Regeln, keine Geometrie und keine Anzeigenamen.
/// Instanzen entstehen über <see cref="MapLoader"/> und sind nach dem Laden validiert.
/// </summary>
public sealed class MapDefinition
{
    private readonly Dictionary<string, Territory> _territories;
    private readonly Dictionary<string, Continent> _continents;
    private readonly Dictionary<string, HashSet<string>> _neighbors;

    internal MapDefinition(
        string id,
        IReadOnlyList<Continent> continents,
        IReadOnlyList<Territory> territories,
        IReadOnlyList<Edge> edges,
        IReadOnlyList<Mission> missions)
    {
        Id = id;
        Continents = continents;
        Territories = territories;
        Edges = edges;
        Missions = missions;
        _territories = territories.ToDictionary(t => t.Id, StringComparer.Ordinal);
        _continents = continents.ToDictionary(c => c.Id, StringComparer.Ordinal);
        _neighbors = territories.ToDictionary(t => t.Id, _ => new HashSet<string>(StringComparer.Ordinal), StringComparer.Ordinal);
        foreach (var e in edges)
        {
            _neighbors[e.A].Add(e.B);
            _neighbors[e.B].Add(e.A);
        }
    }

    public string Id { get; }

    public IReadOnlyList<Continent> Continents { get; }

    public IReadOnlyList<Territory> Territories { get; }

    public IReadOnlyList<Edge> Edges { get; }

    public IReadOnlyList<Mission> Missions { get; }

    public Territory GetTerritory(string id) =>
        _territories.TryGetValue(id, out var t) ? t : throw new KeyNotFoundException($"Unbekanntes Land '{id}'.");

    public Continent GetContinent(string id) =>
        _continents.TryGetValue(id, out var c) ? c : throw new KeyNotFoundException($"Unbekannter Kontinent '{id}'.");

    public bool ContainsTerritory(string id) => _territories.ContainsKey(id);

    /// <summary>Nachbarn eines Landes, ordinal sortiert (deterministische Reihenfolge).</summary>
    public IReadOnlyList<string> NeighborsOf(string territoryId)
    {
        if (!_neighbors.TryGetValue(territoryId, out var set))
        {
            throw new KeyNotFoundException($"Unbekanntes Land '{territoryId}'.");
        }

        return [.. set.Order(StringComparer.Ordinal)];
    }

    public bool AreAdjacent(string a, string b) =>
        _neighbors.TryGetValue(a, out var set) && set.Contains(b);

    public IReadOnlyList<Territory> TerritoriesOf(string continentId) =>
        [.. Territories.Where(t => string.Equals(t.ContinentId, continentId, StringComparison.Ordinal))];
}
