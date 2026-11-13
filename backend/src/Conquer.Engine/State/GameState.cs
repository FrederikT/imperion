using System.Collections.Immutable;
using Conquer.Engine.Randomness;
using Conquer.Engine.Rules;

namespace Conquer.Engine.State;

/// <summary>Art eines Sitzes. <see cref="Neutral"/> ist für <c>TwoPlayer = NeutralArmy</c> vorgesehen (E-5).</summary>
public enum SeatKind
{
    Human,
    Ai,
    Neutral,
}

/// <summary>Phase der Partie (Zustandsmaschine, ARCHITECTURE §2.1). Weitere Phasen folgen mit den Schritten 7.2 ff.</summary>
public enum GamePhase
{
    InitialPlacement,
}

/// <summary>
/// Spieler einer Partie. <see cref="Id"/> ist der Index in <see cref="GameState.Players"/> und entspricht der Sitzreihenfolge
/// beim Start; die Zugreihenfolge steht getrennt in <see cref="GameState.TurnOrder"/>.
/// </summary>
/// <param name="ColorId">Farb-ID aus dem Theme (<c>data/themes/classic/colors.json</c>), 1 … 6.</param>
/// <param name="StartingArmies">Startkontingent inklusive der beim Verteilen gesetzten Einheiten (GR-G-04).</param>
/// <param name="ArmiesToPlace">Noch zu setzende Einheiten.</param>
public sealed record PlayerState(int Id, SeatKind Kind, int ColorId, int StartingArmies, int ArmiesToPlace);

/// <summary>Besitz und Truppen eines Landes.</summary>
public sealed record TerritoryState(int Owner, int Armies);

/// <summary>
/// Unveränderlicher Spielzustand (ADR-0001). Enthält den Zustand des Zufallsgenerators; Clients erhalten nie diesen
/// Typ, sondern eine Sicht-Projektion (ARCHITECTURE §3).
/// </summary>
public sealed record GameState
{
    /// <summary>Monoton steigend; 0 direkt nach dem Aufbau.</summary>
    public required long Version { get; init; }

    public required string MapId { get; init; }

    public required RuleSet Rules { get; init; }

    public required GamePhase Phase { get; init; }

    public required ImmutableArray<PlayerState> Players { get; init; }

    /// <summary>Spieler-IDs in Zugreihenfolge (GR-G-02).</summary>
    public required ImmutableArray<int> TurnOrder { get; init; }

    /// <summary>Index in <see cref="TurnOrder"/> des Spielers, der am Zug ist.</summary>
    public required int TurnIndex { get; init; }

    /// <summary>Länder ordinal nach ID sortiert, damit Iteration und Serialisierung deterministisch sind.</summary>
    public required ImmutableSortedDictionary<string, TerritoryState> Territories { get; init; }

    public required RandomState Random { get; init; }

    public int CurrentPlayer => TurnOrder[TurnIndex];

    public int TerritoryCount(int playerId) => Territories.Values.Count(t => t.Owner == playerId);

    public int ArmiesOnBoard(int playerId) => Territories.Values.Where(t => t.Owner == playerId).Sum(t => t.Armies);
}
