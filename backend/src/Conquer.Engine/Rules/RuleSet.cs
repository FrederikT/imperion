namespace Conquer.Engine.Rules;

/// <summary>Siegbedingung (E-1, GR-S-02/GR-S-03).</summary>
public enum VictoryRule
{
    WorldDomination,
    Missions,
}

/// <summary>Truppenbewegung am Zugende (E-3, GR-B-01).</summary>
public enum FortifyRule
{
    /// <summary>Standard: eine Bewegung über eine Kette eigener Länder, danach endet der Zug.</summary>
    ConnectedOnce,

    /// <summary>Eine Bewegung in ein angrenzendes eigenes Land, danach endet der Zug.</summary>
    AdjacentOnce,

    /// <summary>Legacy: beliebig viele Einzelschritte zu angrenzenden eigenen Ländern; der Zug endet mit „Zug beenden“.</summary>
    Unlimited,
}

/// <summary>Tauschwerte der Karten (E-4, GR-K-02/GR-K-03).</summary>
public enum CardValueRule
{
    Escalating,
    Fixed,
}

/// <summary>Joker im Kartenstapel (E-4, KL-01).</summary>
public enum JokerRule
{
    None,
    Classic,
}

/// <summary>Würfelzahl des Verteidigers (E-6, ADR-0005).</summary>
public enum DefenderDiceRule
{
    AutomaticMax,
    Manual,
}

/// <summary>Zwei-Spieler-Variante (E-5, GR-G-06, KL-03).</summary>
public enum TwoPlayerRule
{
    NoNeutral,
    NeutralArmy,
}

/// <summary>
/// Regeloptionen einer Partie (`GAME_MODES.md`). Beim Partiestart festgelegt und danach unveränderlich.
/// Implementiert sind die Standards sowie <see cref="VictoryRule.Missions"/>, <see cref="CardValueRule.Fixed"/> und
/// <see cref="JokerRule.Classic"/> (M2), <see cref="TwoPlayerRule.NeutralArmy"/> (M3, E-21) und alle
/// <see cref="FortifyRule"/>-Werte (14.1) und <see cref="DefenderDiceRule.Manual"/> (14.4); <see cref="Unsupported"/> nennt vorgesehene, aber noch nicht umgesetzte
/// Werte, die beim Partiestart abgelehnt werden.
/// </summary>
public sealed record RuleSet
{
    public const int MinInitialPlacementPerTurn = 1;
    /// <summary>Größer als jedes Startkontingent (höchstens 40, GR-G-04): „alle auf einmal“ (E-46).</summary>
    public const int MaxInitialPlacementPerTurn = 40;

    /// <summary>In Setup und Lobby wählbare Schrittgrößen der Startaufstellung (E-46); 1 ist die Regel (GR-G-05).</summary>
    public static readonly System.Collections.Immutable.ImmutableArray<int> InitialPlacementSteps = [1, 3, 5, MaxInitialPlacementPerTurn];

    /// <summary>Classic-Standard laut Entscheidungen E-1 … E-6.</summary>
    public static RuleSet Classic { get; } = new();

    public VictoryRule Victory { get; init; } = VictoryRule.WorldDomination;

    public FortifyRule Fortify { get; init; } = FortifyRule.ConnectedOnce;

    public CardValueRule CardValues { get; init; } = CardValueRule.Escalating;

    public JokerRule Jokers { get; init; } = JokerRule.None;

    public DefenderDiceRule DefenderDice { get; init; } = DefenderDiceRule.AutomaticMax;

    public TwoPlayerRule TwoPlayer { get; init; } = TwoPlayerRule.NoNeutral;

    /// <summary>GR-S-14 (F-60, E-33): Minuten je Zug; 0 = kein Zeitlimit. Nur Werte aus <see cref="TurnTimeLimits"/>.</summary>
    public int TurnTimeLimitMinutes { get; init; }

    /// <summary>Wählbare Zeitlimits je Zug in Minuten (E-33).</summary>
    public static readonly System.Collections.Immutable.ImmutableArray<int> TurnTimeLimits = [0, 2, 5, 10];

    /// <summary>Einheiten je Spieler und Runde in der initialen Setzrunde (GR-G-05).</summary>
    public int InitialPlacementPerTurn { get; init; } = 1;

    /// <summary>Namen der gesetzten, aber noch nicht implementierten Optionen (leer = unterstützt).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822", Justification = "Erweiterungsstelle für künftige Optionen; Aufrufer nutzen die Instanz")]
    public IReadOnlyList<string> Unsupported()
    {
        // Alle Werte sind umgesetzt (DefenderDice = Manual seit 14.4); die Liste bleibt Erweiterungsstelle.
        return [];
    }
}
