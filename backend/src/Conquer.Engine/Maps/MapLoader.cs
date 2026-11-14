using System.Text.Json;

namespace Conquer.Engine.Maps;

/// <summary>Fehler beim Laden oder Validieren einer Karte; enthält alle gefundenen Verstöße.</summary>
public sealed class MapValidationException : Exception
{
    public MapValidationException()
        : this([])
    {
    }

    public MapValidationException(string message)
        : this([message])
    {
    }

    public MapValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
        Errors = [message];
    }

    public MapValidationException(IReadOnlyList<string> errors)
        : base("Ungültige Karte: " + string.Join("; ", errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }
}

/// <summary>
/// Lädt den <c>logic</c>-Teil einer <c>map.json</c> (Schema 1) und prüft ihn kartenunabhängig (ADR-0003):
/// eindeutige IDs, gültige Bezüge, ungerichtete Kanten ohne Selbstkanten und Duplikate, Zusammenhang,
/// jeder Kontinent mit Ländern. Geometrie und Übersetzungen werden ignoriert.
/// </summary>
public static class MapLoader
{
    public const int SupportedSchemaVersion = 1;

    public static MapDefinition Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new MapValidationException("Kein gültiges JSON: " + ex.Message, ex);
        }

        using (doc)
        {
            try
            {
                return Read(doc.RootElement);
            }
            catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or FormatException)
            {
                throw new MapValidationException("Strukturfehler: " + ex.Message, ex);
            }
        }
    }

    private static MapDefinition Read(JsonElement root)
    {
        var schema = root.GetProperty("schemaVersion").GetInt32();
        if (schema != SupportedSchemaVersion)
        {
            throw new MapValidationException($"schemaVersion {schema} wird nicht unterstützt (erwartet {SupportedSchemaVersion}).");
        }

        var id = root.GetProperty("id").GetString() ?? string.Empty;
        var logic = root.GetProperty("logic");

        var continents = logic.GetProperty("continents").EnumerateArray()
            .Select(c => new Continent(Str(c, "id"), c.GetProperty("legacyId").GetInt32(), c.GetProperty("bonus").GetInt32()))
            .ToList();

        var errors = new List<string>();
        var territories = new List<Territory>();
        foreach (var t in logic.GetProperty("territories").EnumerateArray())
        {
            var card = Str(t, "card") switch
            {
                "infantry" => CardSymbol.Infantry,
                "cavalry" => CardSymbol.Cavalry,
                "artillery" => CardSymbol.Artillery,
                var other => Fail(errors, $"Land '{Str(t, "id")}': unbekannter Kartentyp '{other}'"),
            };
            territories.Add(new Territory(Str(t, "id"), t.GetProperty("legacyId").GetInt32(), Str(t, "continent"), card));
        }

        var edges = logic.GetProperty("edges").EnumerateArray()
            .Select(e =>
            {
                var pair = e.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToArray();
                if (pair.Length != 2)
                {
                    throw new FormatException("Kante muss genau zwei Länder enthalten.");
                }

                return string.CompareOrdinal(pair[0], pair[1]) <= 0 ? new Edge(pair[0], pair[1]) : new Edge(pair[1], pair[0]);
            })
            .ToList();

        var missions = logic.GetProperty("missions").EnumerateArray().Select(ReadMission).ToList();

        Validate(continents, territories, edges, missions, errors);
        if (errors.Count > 0)
        {
            throw new MapValidationException(errors);
        }

        return new MapDefinition(id, continents, territories, edges, missions);
    }

    private static Mission ReadMission(JsonElement m)
    {
        var id = m.GetProperty("id").GetInt32();
        return Str(m, "type") switch
        {
            "continents" => new ContinentsMission(
                id,
                [.. m.GetProperty("continents").EnumerateArray().Select(c => c.GetString() ?? string.Empty)],
                m.GetProperty("plusAnyContinent").GetBoolean()),
            "territories" => ReadTerritories(id, m),
            "eliminateColor" => new EliminateColorMission(id, m.GetProperty("colorId").GetInt32(), ReadTerritories(id, m.GetProperty("fallback"))),
            var other => throw new FormatException($"Mission {id}: unbekannter Typ '{other}'."),
        };
    }

    private static TerritoriesMission ReadTerritories(int id, JsonElement m)
    {
        if (Str(m, "type") != "territories")
        {
            throw new FormatException($"Mission {id}: Ersatzauftrag muss vom Typ 'territories' sein.");
        }

        return new TerritoriesMission(id, m.GetProperty("count").GetInt32(), m.GetProperty("minArmiesEach").GetInt32());
    }

    private static void Validate(
        List<Continent> continents,
        List<Territory> territories,
        List<Edge> edges,
        List<Mission> missions,
        List<string> errors)
    {
        Duplicates(continents.Select(c => c.Id), "Kontinent-ID", errors);
        Duplicates(territories.Select(t => t.Id), "Land-ID", errors);
        // GR-K-07: Joker-IDs sind reserviert, unabhängig davon, ob eine Partie Joker nutzt (Review #28)
        foreach (var t in territories.Where(t => Rules.CardDeck.IsJoker(t.Id)))
        {
            errors.Add($"Land '{t.Id}': ID ist für Joker reserviert");
        }

        Duplicates(missions.Select(m => m.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)), "Missions-ID", errors);

        var continentIds = continents.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var territoryIds = territories.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);

        if (territories.Count == 0)
        {
            errors.Add("Karte ohne Länder");
        }

        foreach (var c in continents.Where(c => c.Bonus < 0))
        {
            errors.Add($"Kontinent '{c.Id}': negativer Bonus");
        }

        foreach (var t in territories.Where(t => !continentIds.Contains(t.ContinentId)))
        {
            errors.Add($"Land '{t.Id}': unbekannter Kontinent '{t.ContinentId}'");
        }

        foreach (var c in continents.Where(c => !territories.Any(t => t.ContinentId == c.Id)))
        {
            errors.Add($"Kontinent '{c.Id}' hat keine Länder");
        }

        var seen = new HashSet<Edge>();
        foreach (var e in edges)
        {
            if (e.A == e.B)
            {
                errors.Add($"Selbstkante bei '{e.A}'");
            }

            foreach (var end in new[] { e.A, e.B }.Where(x => !territoryIds.Contains(x)))
            {
                errors.Add($"Kante {e.A}–{e.B}: unbekanntes Land '{end}'");
            }

            if (!seen.Add(e))
            {
                errors.Add($"Doppelte Kante {e.A}–{e.B}");
            }
        }

        foreach (var m in missions.OfType<ContinentsMission>())
        {
            foreach (var c in m.ContinentIds.Where(c => !continentIds.Contains(c)))
            {
                errors.Add($"Mission {m.Id}: unbekannter Kontinent '{c}'");
            }
        }

        if (errors.Count == 0 && !IsConnected(territories, edges))
        {
            errors.Add("Graph ist nicht zusammenhängend");
        }
    }

    private static bool IsConnected(List<Territory> territories, List<Edge> edges)
    {
        var adj = territories.ToDictionary(t => t.Id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var e in edges)
        {
            adj[e.A].Add(e.B);
            adj[e.B].Add(e.A);
        }

        var visited = new HashSet<string>(StringComparer.Ordinal) { territories[0].Id };
        var queue = new Queue<string>(visited);
        while (queue.TryDequeue(out var cur))
        {
            foreach (var n in adj[cur].Where(visited.Add))
            {
                queue.Enqueue(n);
            }
        }

        return visited.Count == territories.Count;
    }

    private static void Duplicates(IEnumerable<string> ids, string what, List<string> errors)
    {
        foreach (var dup in ids.GroupBy(x => x, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            errors.Add($"Doppelte {what} '{dup.Key}'");
        }
    }

    private static CardSymbol Fail(List<string> errors, string message)
    {
        errors.Add(message);
        return CardSymbol.Infantry;
    }

    private static string Str(JsonElement e, string name) =>
        e.GetProperty(name).GetString() ?? throw new FormatException($"Feld '{name}' fehlt oder ist null.");
}
