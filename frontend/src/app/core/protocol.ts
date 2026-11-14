/**
 * Typen des Hub-Protokolls (MULTIPLAYER §3, Server: Conquer.Application.Protocol, Conquer.Server.Hubs).
 * Der Client enthält keine Spielregeln; er zeigt Sichten an und sendet Absichten.
 */

export type SeatKind = 'human' | 'ai' | 'neutral';

export type GamePhase =
  'initialPlacement' | 'reinforce' | 'attack' | 'occupy' | 'fortify' | 'forcedTrade' | 'gameOver';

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
}

export interface TerritoryView {
  id: string;
  owner: number;
  armies: number;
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
  conqueredThisTurn: boolean;
  winner: number | null;
  drawPileCount: number;
  discardPileCount: number;
  tradeCount: number;
  nextTradeValue: number;
  tradeBonusUsedThisTurn: boolean;
  hand: string[];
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

export type GameAction =
  | { type: 'placeArmies'; territoryId: string; count: number }
  | { type: 'attack'; from: string; to: string; dice: number }
  | { type: 'occupy'; armies: number }
  | { type: 'endAttack' }
  | { type: 'fortify'; from: string; to: string; armies: number }
  | { type: 'endTurn' }
  | { type: 'tradeCards'; card1: string; card2: string; card3: string; bonusTerritory?: string };

export interface SeatRequest {
  name: string;
  kind: SeatKind;
  colorId: number;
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
