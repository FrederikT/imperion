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

/// <summary>Phase der Partie (Zustandsmaschine, ARCHITECTURE §2.1).</summary>
public enum GamePhase
{
    /// <summary>GR-G-05: reihum Einheiten aus dem Startkontingent setzen.</summary>
    InitialPlacement,

    /// <summary>GR-V-01 … GR-V-04: Verstärkungen des aktiven Spielers setzen.</summary>
    Reinforce,

    /// <summary>GR-A-01 … GR-A-05: Angriffe, beliebig oft, oder Ende der Angriffsphase.</summary>
    Attack,

    /// <summary>GR-A-06: Nach einer Eroberung muss nachgerückt werden; keine andere Aktion möglich.</summary>
    Occupy,

    /// <summary>GR-B-01 … GR-B-03: höchstens eine Truppenbewegung, danach (oder bei Verzicht) Zugende.</summary>
    Fortify,

    /// <summary>
    /// GR-K-05: Nach einer Eliminierung mit 6 oder mehr Handkarten muss sofort getauscht werden, bis weniger als 5
    /// übrig sind; die erhaltenen Einheiten werden sofort gesetzt, danach geht die Angriffsphase weiter.
    /// </summary>
    ForcedTrade,

    /// <summary>GR-S-02: Partie beendet; <see cref="GameState.Winner"/> ist gesetzt, keine Aktion mehr möglich.</summary>
    GameOver,

    /// <summary>
    /// GR-A-08 (E-28): Ein Angriff wartet auf die Würfelwahl des Verteidigers (<see cref="GameState.PendingAttack"/>);
    /// nur <see cref="Actions.ChooseDefense"/> des Verteidigers oder die Systemaktion <see cref="Actions.ResolveDefense"/>.
    /// </summary>
    AwaitDefense,
}

/// <summary>
/// GR-A-06: offenes Nachrücken nach einer Eroberung. <paramref name="MinArmies"/> Einheiten stehen bereits im
/// eroberten Land; <see cref="Actions.Occupy"/> legt die Gesamtzahl im Bereich Min … Max fest.
/// </summary>
/// <param name="MinArmies">Würfel der letzten Kampfrunde (Mindestzahl).</param>
/// <param name="MaxArmies">Einheiten im Quellland vor dem Nachrücken minus 1.</param>
public sealed record PendingOccupation(string From, string To, int MinArmies, int MaxArmies);

/// <summary>
/// GR-P-01 … GR-P-05 (E-32, ADR-0008): laufende Pause. <paramref name="Until"/> liefert der Server (die Engine liest keine
/// Uhr); <paramref name="ResumeVotes"/> sind die Sitze, die vorzeitig weiterspielen wollen.
/// </summary>
public sealed record PauseState(DateTimeOffset Until, int RequestedBy, ImmutableArray<int> ResumeVotes);

/// <summary>GR-A-08: offener Angriff, der auf die Würfelwahl von <paramref name="DefenderId"/> wartet (noch nicht gewürfelt).</summary>
public sealed record PendingAttack(string From, string To, int AttackerDice, int DefenderId);

/// <summary>
/// Spieler einer Partie. <see cref="Id"/> ist der Index in <see cref="GameState.Players"/> und entspricht der Sitzreihenfolge
/// beim Start; die Zugreihenfolge steht getrennt in <see cref="GameState.TurnOrder"/>.
/// </summary>
/// <param name="ColorId">Farb-ID aus dem Theme (<c>data/themes/classic/colors.json</c>), 1 … 6.</param>
/// <param name="StartingArmies">Startkontingent inklusive der beim Verteilen gesetzten Einheiten (GR-G-04).</param>
/// <param name="ArmiesToPlace">Noch zu setzende Einheiten: in der initialen Setzrunde der Rest des Startkontingents,
/// im Zug die noch nicht gesetzten Verstärkungen.</param>
/// <param name="Eliminated">GR-S-01: ohne Länder ausgeschieden; bleibt in <see cref="GameState.TurnOrder"/>, wird aber übersprungen.</param>
/// <param name="StalledTurns">GR-S-11: Zwangszugende in Folge; ein normal beendeter Zug oder Setzschritt setzt auf 0.</param>
/// <param name="Resigned">GR-S-12: aufgegeben; wird übersprungen, Länder bleiben als passive Armee stehen.</param>
public sealed record PlayerState(
    int Id, SeatKind Kind, int ColorId, int StartingArmies, int ArmiesToPlace, bool Eliminated = false, int StalledTurns = 0, bool Resigned = false);

/// <summary>
/// GR-S-08: Mission eines Sitzes (ID aus der Karte). <paramref name="Fallback"/>: Ersatzauftrag nach GR-S-05 gilt.
/// </summary>
public sealed record MissionAssignment(int MissionId, bool Fallback);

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

    /// <summary>Index in <see cref="TurnOrder"/> des Spielers, der am Zug ist (bzw. in der Setzrunde setzt).</summary>
    public required int TurnIndex { get; init; }

    /// <summary>Zugnummer: 0 während der initialen Setzrunde, ab 1 für die Züge der Partie.</summary>
    public required int Turn { get; init; }

    /// <summary>
    /// Einheiten, die der aktive Spieler im aktuellen Schritt noch setzen muss: in der Setzrunde
    /// <c>min(InitialPlacementPerTurn, Rest)</c>, in der Verstärkungsphase die restlichen Verstärkungen, sonst 0.
    /// <para>Invarianten (geprüft in <c>StateInvariantTests</c>): Setzrunde: 1 ≤ Quote ≤ ArmiesToPlace des Aktiven;
    /// Verstärken: Quote == ArmiesToPlace des Aktiven ≥ 1; Pflichttausch (GR-K-05): Quote == ArmiesToPlace des
    /// Aktiven ≥ 0; sonst Quote == 0. Andere Spieler haben außerhalb der Setzrunde ArmiesToPlace == 0. Ein Kartentausch
    /// (GR-V-03) erhöht beide Werte.</para>
    /// </summary>
    public required int PlacementQuota { get; init; }

    /// <summary>Länder ordinal nach ID sortiert, damit Iteration und Serialisierung deterministisch sind.</summary>
    public required ImmutableSortedDictionary<string, TerritoryState> Territories { get; init; }

    /// <summary>Nur in Phase <see cref="GamePhase.Occupy"/> gesetzt.</summary>
    public PendingOccupation? Occupation { get; init; }

    /// <summary>Nur in Phase <see cref="GamePhase.AwaitDefense"/> gesetzt.</summary>
    public PendingAttack? PendingAttack { get; init; }

    /// <summary>GR-P (ADR-0008): gesetzt, solange die Partie pausiert; unabhängig von der Phase.</summary>
    public PauseState? Pause { get; init; }

    /// <summary>Ob der aktive Spieler in diesem Zug mindestens ein Land erobert hat (GR-A-07).</summary>
    public bool ConqueredThisTurn { get; init; }

    /// <summary>GR-B-05: In der Bewegungsphase dieses Zugs wurde schon bewegt (nur bei <c>Unlimited</c> möglich).</summary>
    public bool FortifiedThisTurn { get; init; }

    /// <summary>Handkarten je Spieler-ID (Karten-ID = Land-ID). Verdeckt: nur der eigene Sitz sieht die eigene Hand.</summary>
    public required ImmutableArray<ImmutableArray<string>> Hands { get; init; }

    /// <summary>Nachziehstapel, oberste Karte zuerst. Reihenfolge verlässt den Server nie (ADR-0001).</summary>
    public required ImmutableArray<string> DrawPile { get; init; }

    /// <summary>Getauschte Karten; werden gemischt zum neuen Nachziehstapel, wenn dieser leer ist (GR-A-07).</summary>
    public required ImmutableArray<string> DiscardPile { get; init; }

    /// <summary>GR-K-02: Anzahl bisheriger Tausche in der Partie (für alle Spieler gemeinsam).</summary>
    public int TradeCount { get; init; }

    /// <summary>GR-K-04: ob der +2-Bonus in diesem Zug bereits vergeben wurde.</summary>
    public bool TradeBonusUsedThisTurn { get; init; }

    /// <summary>GR-S-02: Sieger, nur in Phase <see cref="GamePhase.GameOver"/>.</summary>
    public int? Winner { get; init; }

    public required RandomState Random { get; init; }

    /// <summary>
    /// GR-S-08: Missionen je Spieler-ID; leer außerhalb des Missionsmodus. Verdeckt: nur der eigene Sitz sieht die
    /// eigene Mission, bis Spielende (GR-S-09/GR-S-10).
    /// </summary>
    public ImmutableArray<MissionAssignment> Missions { get; init; } = [];

    public int CurrentPlayer => TurnOrder[TurnIndex];

    public int TerritoryCount(int playerId) => Territories.Values.Count(t => t.Owner == playerId);

    public int ArmiesOnBoard(int playerId) => Territories.Values.Where(t => t.Owner == playerId).Sum(t => t.Armies);
}
