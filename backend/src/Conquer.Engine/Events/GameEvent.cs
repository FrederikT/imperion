using System.Collections.Immutable;

namespace Conquer.Engine.Events;

/// <summary>Ereignis der Engine; öffentlich sichtbar, sofern nicht anders vermerkt (ARCHITECTURE §3).</summary>
public abstract record GameEvent;

/// <summary>GR-G-02: Zugreihenfolge ausgelost; der erste Eintrag beginnt.</summary>
public sealed record TurnOrderDetermined(ImmutableArray<int> TurnOrder) : GameEvent;

/// <summary>GR-G-03: Land beim Aufbau zugeteilt.</summary>
public sealed record TerritoryAssigned(string TerritoryId, int Owner, int Armies) : GameEvent;

/// <summary>GR-G-04: Startkontingent und noch zu setzende Einheiten eines Spielers.</summary>
public sealed record StartingArmiesGranted(int PlayerId, int StartingArmies, int ArmiesToPlace) : GameEvent;
