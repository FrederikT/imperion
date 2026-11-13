namespace Conquer.Engine.Actions;

/// <summary>Aktion eines Spielers; wird von <see cref="GameRules.Apply"/> validiert und angewendet (ADR-0001).</summary>
public abstract record GameAction;

/// <summary>
/// Setzt <paramref name="Count"/> Einheiten auf ein eigenes Land: in der initialen Setzrunde (GR-G-05) aus dem
/// Startkontingent, in der Verstärkungsphase (GR-V-04) aus den Verstärkungen. Höchstens so viele, wie der aktuelle
/// Schritt noch verlangt (<see cref="State.GameState.PlacementQuota"/>).
/// </summary>
public sealed record PlaceArmies(string TerritoryId, int Count) : GameAction;
