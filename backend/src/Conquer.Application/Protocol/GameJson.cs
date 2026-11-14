using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Conquer.Engine;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.State;

namespace Conquer.Application.Protocol;

/// <summary>
/// JSON-Format für Aktionen, Ereignisse, Sichten und Snapshots. Polymorphie über die Eigenschaft <c>type</c>
/// (camelCase des Typnamens), ohne Attribute in der Engine. Aktionen von Clients dürfen keine unbekannten
/// Felder enthalten (ADR-0005: z. B. keine Verteidigerwahl).
/// </summary>
public static class GameJson
{
    public const string TypeProperty = "type";

    /// <summary>Optionen für alles, was Clients sehen oder senden.</summary>
    public static JsonSerializerOptions Options { get; } = Create(disallowUnknown: true);

    /// <summary>Optionen für serverinterne Snapshots und das Ereignisprotokoll (enthalten Zufallszustand und Stapel).</summary>
    public static JsonSerializerOptions SnapshotOptions { get; } = Create(disallowUnknown: true);

    /// <summary>Schemaversion der Snapshots; eine Abweichung beim Laden ist ein Fehler, kein stiller Datenverlust.</summary>
    public const int SnapshotSchemaVersion = 1;

    public static string TypeName(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return JsonNamingPolicy.CamelCase.ConvertName(type.Name);
    }

    /// <summary>Liest eine Aktion; liefert <c>null</c> und eine Meldung bei ungültigem JSON oder unbekanntem Typ/Feld.</summary>
    public static GameAction? ParseAction(JsonElement json, out string? error)
    {
        if (json.ValueKind != JsonValueKind.Object)
        {
            error = "Aktion muss ein JSON-Objekt sein.";
            return null;
        }

        try
        {
            var action = json.Deserialize<GameAction>(Options);
            error = action is null ? "Leere Aktion." : null;
            return action;
        }
        catch (JsonException ex)
        {
            error = ex.Message;
            return null;
        }
        catch (NotSupportedException ex)
        {
            error = ex.Message;
            return null;
        }
    }

    public static string SerializeSnapshot(GameState state) =>
        JsonSerializer.Serialize(new SnapshotEnvelope(SnapshotSchemaVersion, state), SnapshotOptions);

    public static GameState DeserializeSnapshot(string json)
    {
        var envelope = JsonSerializer.Deserialize<SnapshotEnvelope>(json, SnapshotOptions) ?? throw new JsonException("Leerer Snapshot.");
        if (envelope.Schema != SnapshotSchemaVersion)
        {
            throw new JsonException($"Snapshot-Schema {envelope.Schema} wird nicht unterstützt (erwartet {SnapshotSchemaVersion}).");
        }

        var state = envelope.State ?? throw new JsonException("Snapshot ohne Zustand.");

        // Ordinale Sortierung wiederherstellen (Determinismus der Iteration, ADR-0001).
        return state with { Territories = state.Territories.WithComparers(StringComparer.Ordinal) };
    }

    private static JsonSerializerOptions Create(bool disallowUnknown)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            // Berechnete Eigenschaften (ohne Setter) nicht schreiben; sonst schlüge das Lesen mit Disallow fehl.
            if (info.Kind == JsonTypeInfoKind.Object && info.Type == typeof(GameState))
            {
                foreach (var property in info.Properties.Where(p => p.Set is null).ToList())
                {
                    info.Properties.Remove(property);
                }
            }

            if (info.Type == typeof(GameAction))
            {
                info.PolymorphismOptions = Polymorphism(typeof(GameAction), typeof(GameRules).Assembly);
            }
            else if (info.Type == typeof(GameEvent))
            {
                info.PolymorphismOptions = Polymorphism(typeof(GameEvent), typeof(GameRules).Assembly, typeof(GameJson).Assembly);
            }
        });

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = resolver,
            AllowOutOfOrderMetadataProperties = true,
            UnmappedMemberHandling = disallowUnknown ? JsonUnmappedMemberHandling.Disallow : JsonUnmappedMemberHandling.Skip,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }

    private static JsonPolymorphismOptions Polymorphism(Type baseType, params Assembly[] assemblies)
    {
        var options = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = TypeProperty,
            UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization,
            IgnoreUnrecognizedTypeDiscriminators = false,
        };
        foreach (var type in assemblies.SelectMany(a => a.GetTypes())
                     .Where(t => t is { IsAbstract: false, IsPublic: true } && baseType.IsAssignableFrom(t))
                     .OrderBy(t => t.Name, StringComparer.Ordinal))
        {
            options.DerivedTypes.Add(new JsonDerivedType(type, TypeName(type)));
        }

        return options;
    }

    /// <summary>Alle bekannten Aktionstypen (für Clients und Tests).</summary>
    public static ImmutableArray<string> ActionTypes { get; } =
        [.. typeof(GameRules).Assembly.GetTypes().Where(t => t is { IsAbstract: false, IsPublic: true } && typeof(GameAction).IsAssignableFrom(t))
            .Select(TypeName).Order(StringComparer.Ordinal)];
}

/// <summary>Hülle eines Snapshots mit Schemaversion.</summary>
internal sealed record SnapshotEnvelope(int Schema, GameState? State);
