using System.Collections.Immutable;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>Aufschlüsselung der Verstärkung zu Zugbeginn.</summary>
public sealed record ReinforcementBreakdown(int Base, ImmutableArray<ContinentBonus> ContinentBonuses)
{
    public int Total => Base + ContinentBonuses.Sum(b => b.Bonus);
}

/// <summary>
/// Verstärkung (E-2): GR-V-01 Grundverstärkung <c>max(3, ⌊eigene Länder / 3⌋)</c>, GR-V-02 Bonus je vollständig
/// besessenem Kontinent. Kartentausch (GR-V-03) kommt mit Schritt 7.6 hinzu.
/// </summary>
public static class Reinforcement
{
    public const int Minimum = 3;
    public const int TerritoriesPerArmy = 3;

    /// <summary>GR-V-01.</summary>
    public static int Base(int ownedTerritories)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ownedTerritories);
        return Math.Max(Minimum, ownedTerritories / TerritoriesPerArmy);
    }

    /// <summary>GR-V-01 + GR-V-02 für einen Spieler; Kontinente in Kartenreihenfolge.</summary>
    public static ReinforcementBreakdown Calculate(MapDefinition map, GameState state, int playerId)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        if (!string.Equals(map.Id, state.MapId, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Karte '{map.Id}' passt nicht zur Partie ('{state.MapId}').", nameof(map));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(playerId);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(playerId, state.Players.Length);

        var bonuses = map.Continents
            .Where(c => map.TerritoriesOf(c.Id).All(t => state.Territories[t.Id].Owner == playerId))
            .Select(c => new ContinentBonus(c.Id, c.Bonus))
            .ToImmutableArray();

        return new ReinforcementBreakdown(Base(state.TerritoryCount(playerId)), bonuses);
    }
}
