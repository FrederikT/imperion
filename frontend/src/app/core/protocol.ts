/**
 * Typen des Hub-Protokolls (MULTIPLAYER §3, Server: Conquer.Application.Protocol, Conquer.Server.Hubs).
 * Der Client enthält keine Spielregeln; er zeigt Sichten an und sendet Absichten.
 */

export type SeatKind = 'human' | 'ai' | 'neutral';

export type GamePhase =
  | 'initialPlacement'
  | 'reinforce'
  | 'attack'
  | 'occupy'
  | 'fortify'
  | 'forcedTrade'
  | 'gameOver'
  | 'awaitDefense';

export interface PlayerSummary {
  id: number;
  name: string;
  kind: SeatKind;
  colorId: number;
  eliminated: boolean;
  territories: number;
  armies: number;
  cards: number;
  armiesToPlace: number;
  /** GR-S-12: aufgegeben (passive Armee, kommt nicht mehr an die Reihe) */
  resigned: boolean;
  /** Würfelstil (F-67), `null`/fehlend = Standard */
  dice?: string | null;
  /** Kartenmuster (E-44), `null`/fehlend = Standard des Sitzes */
  pattern?: string | null;
}

export interface TerritoryView {
  id: string;
  owner: number;
  armies: number;
}

/** GR-P: laufende Pause; `until` als ISO-Zeitpunkt des Servers. */
export interface PauseState {
  until: string;
  requestedBy: number;
  resumeVotes: number[];
}

/** Push: offene Pause-Anfrage (GR-P-01) mit noch fehlenden Zusagen. */
export interface PauseRequestedMessage {
  gameId: string;
  requestId: string;
  seat: number;
  minutes: number;
  expiresAt: string;
  pending: number[];
}

/** Push: Pause-Anfrage beendet. */
export interface PauseRequestEndedMessage {
  gameId: string;
  requestId: string;
  reason: 'started' | 'rejected' | 'expired' | 'failed';
}

export interface PauseResponse {
  ok: boolean;
  errorCode: string | null;
}

export interface PendingAttack {
  from: string;
  to: string;
  attackerDice: number;
  defenderId: number;
}

export interface PendingOccupation {
  from: string;
  to: string;
  minArmies: number;
  maxArmies: number;
}

/** Sicht eines Sitzes; enthält nie Zufallszustand, Stapelreihenfolge oder fremde Hände. */
export interface PlayerView {
  gameId: string;
  version: number;
  mapId: string;
  viewer: number | null;
  phase: GamePhase;
  turn: number;
  currentPlayer: number;
  turnOrder: number[];
  placementQuota: number;
  players: PlayerSummary[];
  territories: TerritoryView[];
  occupation: PendingOccupation | null;
  /** GR-A-08: Angriff wartet auf die Würfelwahl des Verteidigers (nur in `awaitDefense`) */
  pendingAttack?: PendingAttack | null;
  /** GR-P (ADR-0008): laufende Pause */
  pause?: PauseState | null;
  conqueredThisTurn: boolean;
  /** GR-B-05: in diesem Zug schon bewegt */
  fortifiedThisTurn?: boolean;
  winner: number | null;
  drawPileCount: number;
  discardPileCount: number;
  tradeCount: number;
  /** `null` bei festen Tauschwerten (GR-K-03): der Wert hängt von den Symbolen ab. */
  nextTradeValue: number | null;
  tradeBonusUsedThisTurn: boolean;
  hand: string[];
  rules: RuleOptions;
  /** Nur die eigene Mission (GR-S-09); `null` ohne Missionsmodus oder für Zuschauer. */
  mission: MissionAssignment | null;
  /** Alle Missionen (Index = Spieler-ID), erst bei Spielende (GR-S-10). */
  revealedMissions: MissionAssignment[];
  /** F-68: Teilziele der eigenen Mission (vom Server berechnet); leer ohne Mission. */
  missionProgress?: MissionGoal[];
}

/** Teilziel einer Mission (F-68). Bei `eliminate` ist `have` die Zahl der Länder, die der Gegner noch hält. */
export interface MissionGoal {
  kind: 'continent' | 'anyContinent' | 'territories' | 'eliminate';
  continentId: string | null;
  have: number;
  need: number;
}

export type VictoryRule = 'worldDomination' | 'missions';
export type CardValueRule = 'escalating' | 'fixed';
export type JokerRule = 'none' | 'classic';
export type TwoPlayerRule = 'noNeutral' | 'neutralArmy';
/** Bewegung am Zugende (GR-B-01, E-3). */
export type FortifyRule = 'connectedOnce' | 'adjacentOnce' | 'unlimited';

/** Wählbare Karten (ADR-0009); `classic` heißt in der Oberfläche „Modern“. */
export type MapId = 'classic' | 'antike';
export const MAP_NAMES: Record<MapId, string> = { classic: 'Modern', antike: 'Antike' };

/** Schrittgrößen der Startaufstellung (E-46, wie `RuleSet.InitialPlacementSteps`); 1 ist die Regel (GR-G-05). */
export const PLACEMENT_STEPS = [
  [1, '1 Einheit je Schritt (Regel)'],
  [3, '3 Einheiten je Schritt (Hausregel)'],
  [5, '5 Einheiten je Schritt (Hausregel)'],
  [40, 'Alle auf einmal (Hausregel)'],
] as const;

/** Im Setup wählbare Regeloptionen (E-12). */
export interface GameOptions {
  /** Karte (ADR-0009); fehlend = `classic`. */
  map?: MapId;
  victory: VictoryRule;
  cardValues: CardValueRule;
  jokers: JokerRule;
  /** Nur bei 2 Spielern wählbar (GR-G-07, E-21). */
  twoPlayer: TwoPlayerRule;
  fortify: FortifyRule;
  /** Einheiten je Schritt der Startaufstellung (GR-G-05, E-46); 1 = Regel, 40 = alle; fehlend = 1. */
  initialPlacementPerTurn?: number;
  /** Zug-Timer in Minuten (F-60, nur Lobby); 0 oder fehlend = aus. */
  turnTimeLimitMinutes?: number;
}

/** Push: Restzeit des laufenden Zugs (GR-S-14). */
export interface TurnDeadlineMessage {
  gameId: string;
  seat: number;
  turn: number;
  remainingSeconds: number;
}

/** Regeloptionen der Partie (Server: RuleSet); weitere Felder sind für die Anzeige ohne Bedeutung. */
export type RuleOptions = GameOptions & Record<string, unknown>;

export interface MissionAssignment {
  missionId: number;
  fallback: boolean;
}

/** Ereignis der Engine; `type` ist der camelCase-Name (z. B. `diceRolled`). */
export interface GameEvent {
  type: string;
  [key: string]: unknown;
}

export interface StateChangedMessage {
  version: number;
  events: GameEvent[];
  view: PlayerView;
}

/** Push, wenn die KI den Zug `turn` des abwesenden Menschen auf Sitz `seat` spielt (F-55). */
export interface SeatSubstitutedMessage {
  gameId: string;
  version: number;
  seat: number;
  turn: number;
  /** `false`: Die Vertretung ist beendet, der Mensch ist zurück. */
  active: boolean;
}

/** Push, wenn die KI in Version `version` am Zug ist, aber nicht weiterkommt (Issue #34). */
export interface AiStalledMessage {
  gameId: string;
  version: number;
  seat: number;
  reason: 'ai.rejected' | 'ai.limit' | 'ai.failed';
}

export type GameAction =
  | { type: 'placeArmies'; territoryId: string; count: number }
  | { type: 'attack'; from: string; to: string; dice: number }
  | { type: 'occupy'; armies: number }
  | { type: 'chooseDefense'; dice: number }
  | { type: 'voteResume' }
  | { type: 'endAttack' }
  | { type: 'resumeAttack' }
  | { type: 'fortify'; from: string; to: string; armies: number }
  | { type: 'endTurn' }
  | { type: 'tradeCards'; card1: string; card2: string; card3: string; bonusTerritory?: string };

export interface SeatRequest {
  name: string;
  kind: SeatKind;
  colorId: number;
  dice?: string | null;
  /** Kartenmuster (E-44), `null`/fehlend = Standard des Sitzes */
  pattern?: string | null;
}

export interface CreateGameResponse {
  ok: boolean;
  gameId: string;
  tokens: string[];
  errorCode: string | null;
  message: string | null;
}

export interface AttachResponse {
  ok: boolean;
  seats: number[];
  view: PlayerView | null;
  errorCode: string | null;
}

export interface SubmitResponse {
  accepted: boolean;
  version: number;
  errorCode: string | null;
  message: string | null;
}
