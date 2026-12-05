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

/// <summary>GR-A-08: Der Verteidiger eines offenen Angriffs wählt <paramref name="Dice"/> Würfel (1 … min(2, Einheiten)).</summary>
public sealed record ChooseDefense(int Dice) : GameAction;

/// <summary>GR-P-03: Stimme für vorzeitiges Weiterspielen während einer Pause (die einzige Aktion, die dann erlaubt ist).</summary>
public sealed record VoteResume : GameAction;

/// <summary>GR-A-06: Nachrücken nach einer Eroberung mit <paramref name="Armies"/> Einheiten.</summary>
public sealed record Occupy(int Armies) : GameAction;

/// <summary>Beendet die Angriffsphase (Angreifen darf übersprungen werden, GAME_RULES §3).</summary>
public sealed record EndAttack : GameAction;

/// <summary>
/// GR-B-05 (E-47): zurück in die Angriffsphase, solange in der Bewegungsphase dieses Zugs noch nichts bewegt wurde
/// (Schutz vor einem versehentlichen „Angriff beenden“).
/// </summary>
public sealed record ResumeAttack : GameAction;

/// <summary>
/// GR-B-01/GR-B-02: eine Bewegung von <paramref name="Armies"/> Einheiten zwischen zwei eigenen, über eigene Länder
/// verbundenen Ländern; im Quellland bleibt mindestens 1 Einheit. Beendet den Zug (GR-B-03).
/// </summary>
public sealed record Fortify(string From, string To, int Armies) : GameAction;

/// <summary>GR-B-03: Verzicht auf die Bewegung; beendet den Zug.</summary>
public sealed record EndTurn : GameAction;

/// <summary>
/// GR-V-03/GR-K-01 … GR-K-04: tauscht drei eigene Handkarten gegen Einheiten (in Verstärkung oder Pflichttausch).
/// <paramref name="BonusTerritory"/> wählt das eigene Land einer getauschten Karte für den +2-Bonus; ohne Angabe nimmt
/// die Engine das erste berechtigte in Kartenreihenfolge.
/// </summary>
public sealed record TradeCards(string Card1, string Card2, string Card3, string? BonusTerritory = null) : GameAction;
