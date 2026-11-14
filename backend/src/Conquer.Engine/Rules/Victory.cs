using Conquer.Engine.Maps;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>Siegbedingung (E-1, ARCHITECTURE §2.1).</summary>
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

/// <summary>
/// GR-S-03: Missionsmodus. Sieger ist, wer die Weltherrschaft hat (E-11) oder als aktiver Spieler seine Mission erfüllt.
/// Die Prüfung nach jeder Aktion und bei Zugbeginn (GR-S-08) übernimmt <see cref="MissionRules.WinnerAfterAction"/>.
/// </summary>
public sealed class MissionVictory : IVictoryCondition
{
    public static MissionVictory Instance { get; } = new();

    public int? Winner(MapDefinition map, GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return WorldDominationVictory.Instance.Winner(map, state)
               ?? (state.Turn >= 1 && MissionRules.IsFulfilled(map, state, state.CurrentPlayer) ? state.CurrentPlayer : null);
    }
}

/// <summary>Auswahl der Siegbedingung aus dem RuleSet.</summary>
internal static class VictoryRules
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1859", Justification = "Erweiterungsstelle für weitere Siegbedingungen (E-1)")]
    public static IVictoryCondition For(GameState state) => state.Rules.Victory switch
    {
        VictoryRule.WorldDomination => WorldDominationVictory.Instance,
        VictoryRule.Missions => MissionVictory.Instance,
        _ => throw new InvalidOperationException($"Siegbedingung {state.Rules.Victory} ist nicht implementiert."),
    };
}
