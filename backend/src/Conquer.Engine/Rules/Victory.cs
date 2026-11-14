using Conquer.Engine.Maps;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>Siegbedingung (E-1, ARCHITECTURE §2.1); Missionen sind als weitere Implementierung vorgesehen.</summary>
public interface IVictoryCondition
{
    /// <summary>Sieger oder <c>null</c>, solange die Partie weiterläuft.</summary>
    int? Winner(MapDefinition map, GameState state);
}

/// <summary>GR-S-02 Weltherrschaft: Sieger ist, wer alle Länder besitzt.</summary>
public sealed class WorldDominationVictory : IVictoryCondition
{
    public static WorldDominationVictory Instance { get; } = new();

    public int? Winner(MapDefinition map, GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var owners = state.Territories.Values.Select(t => t.Owner).Distinct().ToList();
        return owners.Count == 1 ? owners[0] : null;
    }
}

/// <summary>Auswahl der Siegbedingung aus dem RuleSet.</summary>
internal static class VictoryRules
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1859", Justification = "Erweiterungsstelle für Missionen (E-1)")]
    public static IVictoryCondition For(GameState state) => state.Rules.Victory switch
    {
        VictoryRule.WorldDomination => WorldDominationVictory.Instance,
        _ => throw new InvalidOperationException($"Siegbedingung {state.Rules.Victory} ist nicht implementiert."),
    };
}
