using System.Collections.Immutable;
using Conquer.Engine.State;

namespace Conquer.Engine.Events;

/// <summary>Ereignis der Engine; öffentlich sichtbar, sofern nicht anders vermerkt (ARCHITECTURE §3).</summary>
public abstract record GameEvent;

/// <summary>
/// Ereignis mit verdeckter Information (Kartenidentität): vollständig nur für <see cref="Recipient"/>; andere Sitze
/// erhalten eine geschwärzte Fassung (ARCHITECTURE §3, MULTIPLAYER §4).
/// </summary>
public abstract record PrivateGameEvent(int Recipient) : GameEvent;

/// <summary>GR-G-02: Zugreihenfolge ausgelost; der erste Eintrag beginnt.</summary>
public sealed record TurnOrderDetermined(ImmutableArray<int> TurnOrder) : GameEvent;

/// <summary>GR-G-03: Land beim Aufbau zugeteilt.</summary>
public sealed record TerritoryAssigned(string TerritoryId, int Owner, int Armies) : GameEvent;

/// <summary>GR-G-04: Startkontingent und noch zu setzende Einheiten eines Spielers.</summary>
public sealed record StartingArmiesGranted(int PlayerId, int StartingArmies, int ArmiesToPlace) : GameEvent;

/// <summary>GR-G-05: Ein Spieler ist in der Setzrunde an der Reihe und setzt <paramref name="Quota"/> Einheiten.</summary>
public sealed record PlacementTurnStarted(int PlayerId, int Quota) : GameEvent;

/// <summary>Einheiten wurden gesetzt; <paramref name="ArmiesNow"/> ist der neue Bestand des Landes.</summary>
public sealed record ArmiesPlaced(int PlayerId, string TerritoryId, int Count, int ArmiesNow) : GameEvent;

/// <summary>GR-G-05: Alle Startkontingente sind gesetzt.</summary>
public sealed record InitialPlacementCompleted : GameEvent;

/// <summary>Ein Zug beginnt (Zugnummer ab 1).</summary>
public sealed record TurnStarted(int PlayerId, int Turn) : GameEvent;

/// <summary>Bonus eines vollständig besessenen Kontinents (GR-V-02).</summary>
public sealed record ContinentBonus(string ContinentId, int Bonus);

/// <summary>GR-V-01/GR-V-02: Verstärkung zu Zugbeginn mit Aufschlüsselung.</summary>
public sealed record ReinforcementsGranted(int PlayerId, int Base, ImmutableArray<ContinentBonus> ContinentBonuses, int Total) : GameEvent;

/// <summary>Phasenwechsel innerhalb eines Zuges.</summary>
public sealed record PhaseChanged(int PlayerId, GamePhase From, GamePhase To) : GameEvent;

/// <summary>GR-A-04: Kampfrunde; Würfel absteigend sortiert, öffentlich.</summary>
public sealed record DiceRolled(int AttackerId, int DefenderId, string From, string To,
    ImmutableArray<int> AttackerDice, ImmutableArray<int> DefenderDice, int AttackerLosses, int DefenderLosses) : GameEvent;

/// <summary>GR-A-06: Land erobert; <paramref name="MinArmies"/> Einheiten sind bereits nachgerückt.</summary>
public sealed record TerritoryConquered(int AttackerId, int DefenderId, string From, string To, int MinArmies, int MaxArmies) : GameEvent;

/// <summary>
/// Einheiten von einem eigenen Land in ein anderes bewegt (Nachrücken oder Truppenbewegung).
/// Bei der Truppenbewegung ist <paramref name="TotalArmies"/> die bewegte Anzahl. Beim Nachrücken ist es die <b>Gesamtzahl</b> im eroberten Land, kein Delta: die
/// Mindestzahl aus <see cref="TerritoryConquered"/> ist darin enthalten. Clients übernehmen Bestände aus der Sicht,
/// nicht durch Aufsummieren von Ereignissen.
/// </summary>
public sealed record ArmiesMoved(int PlayerId, string From, string To, int TotalArmies) : GameEvent;

/// <summary>Ein Zug endet (GR-B-03); danach folgt <see cref="TurnStarted"/> des nächsten Spielers.</summary>
public sealed record TurnEnded(int PlayerId, int Turn) : GameEvent;

/// <summary>GR-S-01: Spieler ohne Länder ist ausgeschieden.</summary>
public sealed record PlayerEliminated(int PlayerId, int EliminatedBy) : GameEvent;

/// <summary>GR-S-11: Der Server hat den Zug des hängenden KI-Sitzes beendet (<paramref name="StalledTurns"/>. Mal in Folge).</summary>
public sealed record TurnForceEnded(int PlayerId, int Turn, int StalledTurns) : GameEvent;

/// <summary>GR-A-08: Angriff wartet auf die Würfelwahl des Verteidigers (öffentlich: Würfelzahl, nicht das Ergebnis).</summary>
public sealed record DefenseRequested(int AttackerId, int DefenderId, string From, string To, int AttackerDice) : GameEvent;

/// <summary>GR-P-01: Die Partie ist bis <paramref name="Until"/> pausiert.</summary>
public sealed record GamePaused(int RequestedBy, DateTimeOffset Until) : GameEvent;

/// <summary>GR-P-03: Ein Sitz will vorzeitig weiterspielen.</summary>
public sealed record ResumeVoted(int PlayerId) : GameEvent;

/// <summary>GR-P-03/GR-P-04: Die Pause ist beendet.</summary>
public sealed record GameResumed : GameEvent;

/// <summary>GR-S-14: Die Zeit des Zugs ist abgelaufen; der Zug wurde beendet.</summary>
public sealed record TurnTimedOut(int PlayerId, int Turn) : GameEvent;

/// <summary>GR-S-12: Der Sitz hat aufgegeben.</summary>
public sealed record PlayerResigned(int PlayerId) : GameEvent;

/// <summary>GR-S-02: Partie gewonnen.</summary>
public sealed record GameWon(int PlayerId, int Turn) : GameEvent;

/// <summary>GR-K-01 … GR-K-02: Karten getauscht (getauschte Karten sind öffentlich).</summary>
public sealed record CardsTraded(int PlayerId, ImmutableArray<string> Cards, int TradeNumber, int Armies) : GameEvent;

/// <summary>GR-K-04: +2 Einheiten direkt auf ein eigenes Land einer getauschten Karte.</summary>
public sealed record TradeBonusPlaced(int PlayerId, string TerritoryId, int Armies) : GameEvent;

/// <summary>GR-A-07: Karte am Zugende gezogen (verdeckt für andere).</summary>
public sealed record CardDrawn(int PlayerId, string CardId) : PrivateGameEvent(PlayerId);

/// <summary>GR-A-07: Ablagestapel gemischt und als neuer Nachziehstapel verwendet.</summary>
public sealed record DeckReshuffled(int Cards) : GameEvent;

/// <summary>GR-K-05: Handkarten des Ausgeschiedenen gehen an den Eliminierer (verdeckt für andere).</summary>
public sealed record CardsTransferred(int FromPlayer, int ToPlayer, ImmutableArray<string> Cards) : PrivateGameEvent(ToPlayer);

/// <summary>GR-S-08: Mission beim Aufbau zugeteilt (verdeckt für andere).</summary>
public sealed record MissionAssigned(int PlayerId, int MissionId, bool Fallback) : PrivateGameEvent(PlayerId);

/// <summary>GR-S-05: Für den Spieler gilt ab jetzt der Ersatzauftrag (verdeckt für andere).</summary>
public sealed record MissionChanged(int PlayerId, int MissionId, bool Fallback) : PrivateGameEvent(PlayerId);

/// <summary>GR-S-10: Bei Spielende werden alle Missionen aufgedeckt (Index = Spieler-ID).</summary>
public sealed record MissionsRevealed(ImmutableArray<MissionAssignment> Missions) : GameEvent;
