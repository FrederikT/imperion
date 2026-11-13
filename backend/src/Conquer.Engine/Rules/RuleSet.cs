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
    ConnectedOnce,
    AdjacentOnce,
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
/// Für M1 ist je Option nur der Standard implementiert; <see cref="Unsupported"/> nennt vorgesehene, aber noch
/// nicht umgesetzte Werte, die beim Partiestart abgelehnt werden.
/// </summary>
public sealed record RuleSet
{
    public const int MinInitialPlacementPerTurn = 1;
    public const int MaxInitialPlacementPerTurn = 5;

    /// <summary>Classic-Standard laut Entscheidungen E-1 … E-6.</summary>
    public static RuleSet Classic { get; } = new();

    public VictoryRule Victory { get; init; } = VictoryRule.WorldDomination;

    public FortifyRule Fortify { get; init; } = FortifyRule.ConnectedOnce;

    public CardValueRule CardValues { get; init; } = CardValueRule.Escalating;

    public JokerRule Jokers { get; init; } = JokerRule.None;

    public DefenderDiceRule DefenderDice { get; init; } = DefenderDiceRule.AutomaticMax;

    public TwoPlayerRule TwoPlayer { get; init; } = TwoPlayerRule.NoNeutral;

    /// <summary>Einheiten je Spieler und Runde in der initialen Setzrunde (GR-G-05).</summary>
    public int InitialPlacementPerTurn { get; init; } = 1;

    /// <summary>Namen der gesetzten, aber noch nicht implementierten Optionen (leer = unterstützt).</summary>
    public IReadOnlyList<string> Unsupported()
    {
        var list = new List<string>();
        if (Victory != VictoryRule.WorldDomination)
        {
            list.Add($"{nameof(Victory)}={Victory}");
        }

        if (Fortify != FortifyRule.ConnectedOnce)
        {
            list.Add($"{nameof(Fortify)}={Fortify}");
        }

        if (CardValues != CardValueRule.Escalating)
        {
            list.Add($"{nameof(CardValues)}={CardValues}");
        }

        if (Jokers != JokerRule.None)
        {
            list.Add($"{nameof(Jokers)}={Jokers}");
        }

        if (DefenderDice != DefenderDiceRule.AutomaticMax)
        {
            list.Add($"{nameof(DefenderDice)}={DefenderDice}");
        }

        if (TwoPlayer != TwoPlayerRule.NoNeutral)
        {
            list.Add($"{nameof(TwoPlayer)}={TwoPlayer}");
        }

        return list;
    }
}
