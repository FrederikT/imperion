import { TestBed } from '@angular/core/testing';
import { GameClient, HUB_FACTORY, HubLike } from './game-client';
import { PlayerView, StateChangedMessage } from './protocol';

function view(version: number, currentPlayer = 0): PlayerView {
  return {
    gameId: 'g',
    version,
    mapId: 'classic',
    viewer: currentPlayer,
    phase: 'reinforce',
    turn: 1,
    currentPlayer,
    turnOrder: [0, 1],
    placementQuota: 3,
    players: [],
    territories: [],
    occupation: null,
    conqueredThisTurn: false,
    winner: null,
    drawPileCount: 42,
    discardPileCount: 0,
    tradeCount: 0,
    nextTradeValue: 4,
    tradeBonusUsedThisTurn: false,
    hand: [],
  };
}

class FakeHub implements HubLike {
  readonly calls: { method: string; args: unknown[] }[] = [];
  readonly handlers = new Map<string, (...args: never[]) => void>();
  reconnected: (() => void) | null = null;
  responses = new Map<string, unknown>();

  start(): Promise<void> {
    return Promise.resolve();
  }

  stop(): Promise<void> {
    return Promise.resolve();
  }

  invoke<T>(method: string, ...args: unknown[]): Promise<T> {
    this.calls.push({ method, args });
    return Promise.resolve(this.responses.get(method) as T);
  }

  on(method: string, handler: (...args: never[]) => void): void {
    this.handlers.set(method, handler);
  }

  onreconnected(handler: () => void): void {
    this.reconnected = handler;
  }

  push(message: StateChangedMessage): void {
    (this.handlers.get('StateChanged') as (m: StateChangedMessage) => void)(message);
  }
}

describe('GameClient', () => {
  let hub: FakeHub;
  let client: GameClient;

  beforeEach(async () => {
    hub = new FakeHub();
    TestBed.configureTestingModule({ providers: [{ provide: HUB_FACTORY, useValue: () => hub }] });
    client = TestBed.inject(GameClient);
    hub.responses.set('Attach', { ok: true, seats: [0, 1], view: view(3), errorCode: null });
    await client.attach('g', ['t0', 't1']);
  });

  it('attaches and exposes view and seats', () => {
    expect(client.view()?.version).toBe(3);
    expect(client.seats()).toEqual([0, 1]);
    expect(client.canAct()).toBe(true);
    expect(hub.calls[0]).toEqual({ method: 'Attach', args: ['g', ['t0', 't1']] });
  });

  it('applies only the next version and ignores older ones', () => {
    hub.push({ version: 4, events: [{ type: 'armiesPlaced' }], view: view(4) });
    hub.push({ version: 4, events: [{ type: 'duplicate' }], view: view(4) });
    hub.push({ version: 2, events: [], view: view(2) });

    expect(client.view()?.version).toBe(4);
    expect(client.lastEvents()).toEqual([{ type: 'armiesPlaced' }]);
    expect(client.log().map((e) => e.type)).toEqual(['armiesPlaced']);
  });

  it('loads the snapshot when a version is missing', async () => {
    hub.responses.set('GetSnapshot', view(7));

    hub.push({ version: 6, events: [], view: view(6) });
    await Promise.resolve();

    expect(hub.calls.some((c) => c.method === 'GetSnapshot')).toBe(true);
    expect(client.view()?.version).toBe(7);
  });

  it('submits with a fresh action id and the current version for the active seat', async () => {
    hub.responses.set('SubmitAction', {
      accepted: true,
      version: 4,
      errorCode: null,
      message: null,
    });

    await client.submit({ type: 'endTurn' });
    await client.submit({ type: 'endTurn' });

    const submits = hub.calls.filter((c) => c.method === 'SubmitAction');
    expect(submits[0].args[0]).toBe('g');
    expect(submits[0].args[1]).toBe(0);
    expect(submits[0].args[3]).toBe(3);
    expect(submits[0].args[4]).toEqual({ type: 'endTurn' });
    expect(submits[0].args[2]).not.toEqual(submits[1].args[2]);
  });

  it('reloads the snapshot after a stale version and reports the error', async () => {
    hub.responses.set('SubmitAction', {
      accepted: false,
      version: 9,
      errorCode: 'session.staleVersion',
      message: null,
    });
    hub.responses.set('GetSnapshot', view(9));

    await client.submit({ type: 'endTurn' });

    expect(client.error()).toBe('session.staleVersion');
    expect(client.view()?.version).toBe(9);
  });

  it('re-attaches after a reconnect', async () => {
    hub.reconnected?.();
    await Promise.resolve();

    expect(hub.calls.filter((c) => c.method === 'Attach').length).toBe(2);
  });

  it('cannot act when the active seat is not held', async () => {
    hub.responses.set('Attach', { ok: true, seats: [1], view: view(3, 0), errorCode: null });
    await client.attach('g', ['t1']);

    expect(client.canAct()).toBe(false);
  });
});
