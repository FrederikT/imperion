namespace Conquer.Engine.Actions;

/// <summary>Aktion eines Spielers; wird von <see cref="GameRules.Apply"/> validiert und angewendet (ADR-0001).</summary>
public abstract record GameAction;

/// <summary>
/// Setzt <paramref name="Count"/> Einheiten auf ein eigenes Land: in der initialen Setzrunde (GR-G-05) aus dem
/// Startkontingent, in der Verstärkungsphase (GR-V-04) aus den Verstärkungen. Höchstens so viele, wie der aktuelle
/// Schritt noch verlangt (<see cref="State.GameState.PlacementQuota"/>).
/// </summary>
public sealed record PlaceArmies(string TerritoryId, int Count) : GameAction;

/// <summary>
/// Eine Kampfrunde (GR-A-01 … GR-A-04): Angriff von <paramref name="From"/> auf das benachbarte fremde Land
/// <paramref name="To"/> mit <paramref name="Dice"/> Würfeln (1 … min(3, Einheiten − 1)). Die Würfelzahl des
/// Verteidigers bestimmt die Engine (E-6, ADR-0005); eine Aktion kann sie nicht angeben.
/// </summary>
public sealed record Attack(string From, string To, int Dice) : GameAction;

/// <summary>GR-A-06: Nachrücken nach einer Eroberung mit <paramref name="Armies"/> Einheiten.</summary>
public sealed record Occupy(int Armies) : GameAction;

/// <summary>Beendet die Angriffsphase (Angreifen darf übersprungen werden, GAME_RULES §3).</summary>
public sealed record EndAttack : GameAction;
