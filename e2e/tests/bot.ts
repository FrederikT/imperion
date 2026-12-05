import * as signalR from '@microsoft/signalr';
import { randomUUID } from 'node:crypto';

/**
 * Deterministischer Test-Bot über den echten Hub (keine KI im Sinne von AI.md, Strategie wie `SimpleBot` der Engine-Tests).
 * Er spielt die Partie nach dem UI-Teil des E2E-Tests zu Ende; der Server prüft jede Aktion.
 */

interface Territory {
  id: string;
  owner: number;
  armies: number;
}

export interface View {
  version: number;
  phase: string;
  turn: number;
  currentPlayer: number;
  placementQuota: number;
  territories: Territory[];
  occupation: { minArmies: number; maxArmies: number } | null;
  pendingAttack?: { to: string; defenderId: number } | null;
  winner: number | null;
  hand: string[];
  turnOrder: number[];
  players: { id: number; name: string; kind: string; cards: number }[];
}

export interface MapLogic {
  territories: { id: string; card: string }[];
  edges: [string, string][];
}

type Action = Record<string, unknown> & { type: string };

/** Spielweise des Bots. */
export interface BotOptions {
  /** Höchstens so viele Eroberungen je Zug (Standard: unbegrenzt). Bremst den Bot, damit er nicht vorzeitig gewinnt. */
  maxConquestsPerTurn?: number;
}

export class Bot {
  private readonly neighbors = new Map<string, string[]>();
  private readonly cards = new Map<string, string>();
  private turnKey = '';
  private conquests = 0;

  constructor(
    map: MapLogic,
    private readonly options: BotOptions = {},
  ) {
    for (const t of map.territories) {
      this.neighbors.set(t.id, []);
      this.cards.set(t.id, t.card);
    }
    for (const [a, b] of map.edges) {
      this.neighbors.get(a)!.push(b);
      this.neighbors.get(b)!.push(a);
    }
    for (const list of this.neighbors.values()) {
      list.sort();
    }
  }

  next(view: View): Action {
    const me = view.currentPlayer;
    const at = new Map(view.territories.map((t) => [t.id, t]));
    const foreign = (id: string) => this.neighbors.get(id)!.filter((n) => at.get(n)!.owner !== me);
    const own = view.territories.filter((t) => t.owner === me);
    const byId = (a: { id: string }, b: { id: string }) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0);
    const turnKey = `${view.turn}:${me}`;
    if (turnKey !== this.turnKey) {
      this.turnKey = turnKey;
      this.conquests = 0;
    }

    switch (view.phase) {
      case 'reinforce':
      case 'forcedTrade': {
        const set = this.findSet(view.hand);
        if (set) {
          return { type: 'tradeCards', card1: set[0], card2: set[1], card3: set[2] };
        }
        if (view.placementQuota === 0) {
          throw new Error('Pflichttausch ohne gültigen Satz');
        }
      }
      // fallthrough: setzen
      case 'initialPlacement': {
        // Alles auf das Frontland mit dem größten Vorsprung vor seinem schwächsten fremden Nachbarn
        const lead = (t: Territory) =>
          t.armies - Math.min(...foreign(t.id).map((n) => at.get(n)!.armies));
        const front = own
          .filter((t) => foreign(t.id).length > 0)
          .sort((a, b) => lead(b) - lead(a) || byId(a, b))[0];
        return {
          type: 'placeArmies',
          territoryId: (front ?? own.sort(byId)[0]).id,
          count: view.placementQuota,
        };
      }
      case 'attack': {
        if (this.conquests >= (this.options.maxConquestsPerTurn ?? Infinity)) {
          return { type: 'endAttack' };
        }
        const options = own
          .filter((t) => t.armies >= 3)
          .flatMap((t) =>
            foreign(t.id)
              .filter((n) => at.get(n)!.armies < t.armies)
              .map((n) => ({ from: t, to: at.get(n)! })),
          )
          .sort(
            (a, b) =>
              b.from.armies - b.to.armies - (a.from.armies - a.to.armies) ||
              byId(a.from, b.from) ||
              byId(a.to, b.to),
          );
        const best = options[0];
        return best
          ? {
              type: 'attack',
              from: best.from.id,
              to: best.to.id,
              dice: Math.min(3, best.from.armies - 1),
            }
          : { type: 'endAttack' };
      }
      case 'occupy':
        this.conquests++;
        return { type: 'occupy', armies: view.occupation!.maxArmies };
      case 'fortify': {
        // Binnenland mit den meisten Einheiten an ein benachbartes eigenes Frontland (direkt benachbart genügt hier)
        const interior = own
          .filter((t) => t.armies > 1 && foreign(t.id).length === 0)
          .sort((a, b) => b.armies - a.armies || byId(a, b))[0];
        const target = interior
          ? this.neighbors
              .get(interior.id)!
              .map((n) => at.get(n)!)
              .filter((t) => t.owner === me && foreign(t.id).length > 0)
              .sort((a, b) => b.armies - a.armies || byId(a, b))[0]
          : undefined;
        return interior && target
          ? { type: 'fortify', from: interior.id, to: target.id, armies: interior.armies - 1 }
          : { type: 'endTurn' };
      }
      default:
        throw new Error(`Keine Aktion in Phase ${view.phase}`);
    }
  }

  private findSet(hand: string[]): string[] | null {
    for (let a = 0; a < hand.length; a++) {
      for (let b = a + 1; b < hand.length; b++) {
        for (let c = b + 1; c < hand.length; c++) {
          const ids = [hand[a], hand[b], hand[c]];
          // Joker (GR-K-06) ersetzen jedes Symbol
          const symbols = new Set(ids.map((id) => this.cards.get(id)));
          if (
            ids.some((id) => id.startsWith('joker-')) ||
            symbols.size === 1 ||
            symbols.size === 3
          ) {
            return [hand[a], hand[b], hand[c]];
          }
        }
      }
    }
    return null;
  }
}

/**
 * Spielt über eine eigene Hub-Verbindung mit allen Sitzen, bis `until` gilt oder die Partie endet. Liefert die letzte
 * Ansicht.
 */
export async function playToEnd(
  baseURL: string,
  gameId: string,
  tokens: string[],
  map: MapLogic,
  maxActions = 50_000,
  until: (view: View) => boolean = (v) => v.phase === 'gameOver',
  options: BotOptions = {},
): Promise<{ view: View; actions: number }> {
  const connection = new signalR.HubConnectionBuilder()
    .withUrl(`${baseURL}/hubs/game`)
    .configureLogging(signalR.LogLevel.Warning)
    .build();
  connection.on('StateChanged', () => undefined); // Zustand holt der Bot per GetSnapshot
  await connection.start();
  try {
    const attached = await connection.invoke<{ ok: boolean; view: View }>('Attach', gameId, tokens);
    if (!attached.ok) {
      throw new Error('Attach fehlgeschlagen');
    }
    const bot = new Bot(map, options);
    let view = attached.view;
    let actions = 0;
    let aiSince = { version: -1, at: 0 };
    while (!until(view) && view.phase !== 'gameOver') {
      // E-50: Menschliche Verteidiger wählen auch am gemeinsamen Gerät; der Bot nimmt das Maximum
      if (view.phase === 'awaitDefense' && view.pendingAttack) {
        const { to, defenderId } = view.pendingAttack;
        const armies = view.territories.find((t) => t.id === to)!.armies;
        const result = await connection.invoke<{ accepted: boolean; errorCode: string | null }>(
          'SubmitAction',
          gameId,
          defenderId,
          randomUUID(),
          view.version,
          { type: 'chooseDefense', dice: Math.min(2, armies) },
        );
        if (!result.accepted) {
          throw new Error(`Verteidigung abgelehnt: ${result.errorCode}`);
        }
        view = (await connection.invoke<View>('GetSnapshot', gameId))!;
        continue;
      }
      if (view.players.find((p) => p.id === view.currentPlayer)?.kind === 'ai') {
        // KI-Sitze spielt der Server (E-17); warten, bis wieder ein Mensch am Zug ist
        if (view.version !== aiSince.version) {
          aiSince = { version: view.version, at: Date.now() };
        } else if (Date.now() - aiSince.at > 60_000) {
          throw new Error(`KI hängt in Zug ${view.turn} (Version ${view.version})`);
        }
        await new Promise((r) => setTimeout(r, 50));
        view = (await connection.invoke<View>('GetSnapshot', gameId))!;
        continue;
      }
      if (++actions > maxActions) {
        throw new Error(`Partie endet nicht (Zug ${view.turn})`);
      }
      const action = bot.next(view);
      const result = await connection.invoke<{ accepted: boolean; errorCode: string | null }>(
        'SubmitAction',
        gameId,
        view.currentPlayer,
        randomUUID(),
        view.version,
        action,
      );
      if (!result.accepted) {
        throw new Error(`Aktion ${JSON.stringify(action)} abgelehnt: ${result.errorCode}`);
      }
      view = (await connection.invoke<View>('GetSnapshot', gameId))!;
    }
    return { view, actions };
  } finally {
    await connection.stop();
  }
}
