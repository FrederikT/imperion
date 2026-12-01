import { TestBed } from '@angular/core/testing';
import { GameClient, HUB_FACTORY, HubLike, newActionId } from './game-client';
import {
  AiStalledMessage,
  PlayerView,
  SeatSubstitutedMessage,
  StateChangedMessage,
} from './protocol';
import { MAX_SAVED_GAMES, TokenStore } from './token-store';

function view(version: number, currentPlayer = 0, gameId = 'g'): PlayerView {
  return {
    gameId,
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
    rules: {
      victory: 'worldDomination',
      cardValues: 'escalating',
      jokers: 'none',
      twoPlayer: 'noNeutral',
      fortify: 'connectedOnce',
    },
    mission: null,
    revealedMissions: [],
  };
}

class FakeHub implements HubLike {
  readonly calls: { method: string; args: unknown[] }[] = [];
  readonly handlers = new Map<string, (...args: never[]) => void>();
  reconnecting: (() => void) | null = null;
  reconnected: (() => void) | null = null;
  closed: (() => void) | null = null;
  responses = new Map<string, unknown>();
  /** Wird vor der Antwort aufgerufen (simuliert einen Push im selben Frame). */
  beforeResponse: ((method: string) => void) | null = null;

  /** Fehler beim nächsten Verbindungsaufbau (Server nicht erreichbar). */
  startError: Error | null = null;
  /** Hält den Verbindungsaufbau an, bis die Funktion aufgerufen wird. */
  startGate: Promise<void> | null = null;
  stops = 0;

  async start(): Promise<void> {
    if (this.startGate) {
      await this.startGate;
    }
    if (this.startError) {
      throw this.startError;
    }
  }

  stop(): Promise<void> {
    this.stops++;
    return Promise.resolve();
  }

  invoke<T>(method: string, ...args: unknown[]): Promise<T> {
    this.calls.push({ method, args });
    this.beforeResponse?.(method);
    return Promise.resolve(this.responses.get(method) as T);
  }

  on(method: string, handler: (...args: never[]) => void): void {
    this.handlers.set(method, handler);
  }

  onreconnecting(handler: () => void): void {
    this.reconnecting = handler;
  }

  onreconnected(handler: () => void): void {
    this.reconnected = handler;
  }

  onclose(handler: () => void): void {
    this.closed = handler;
  }

  pushStalled(message: AiStalledMessage): void {
    (this.handlers.get('AiStalled') as (m: AiStalledMessage) => void)(message);
  }

  pushSubstituted(message: SeatSubstitutedMessage): void {
    (this.handlers.get('SeatSubstituted') as (m: SeatSubstitutedMessage) => void)(message);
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

  it('reconnects by itself after the connection gave up, with growing delays (F-53)', async () => {
    vi.useFakeTimers();
    try {
      hub.startError = new Error('offline');
      hub.closed!();
      expect(client.state()).toBe('disconnected');
      const attaches = () => hub.calls.filter((c) => c.method === 'Attach').length;

      await vi.advanceTimersByTimeAsync(1_999);
      expect(client.retrying()).toBe(true);
      await vi.advanceTimersByTimeAsync(1);
      expect(attaches()).toBe(1); // erster Versuch nach 2 s, Server nicht erreichbar

      hub.startError = null;
      hub.responses.set('Attach', { ok: true, seats: [0, 1], view: view(7), errorCode: null });
      await vi.advanceTimersByTimeAsync(4_999);
      expect(attaches()).toBe(1);
      await vi.advanceTimersByTimeAsync(1); // zweiter Versuch nach weiteren 5 s
      expect(attaches()).toBe(2);
      expect(client.state()).toBe('connected');
      expect(client.retrying()).toBe(false);
      expect(client.view()?.version).toBe(7);

      await vi.advanceTimersByTimeAsync(60_000);
      expect(attaches()).toBe(2); // danach keine weiteren Versuche
    } finally {
      vi.useRealTimers();
    }
  });

  it('stops retrying when the server no longer accepts the game (Review #52)', async () => {
    vi.useFakeTimers();
    try {
      hub.closed!();
      hub.responses.set('Attach', {
        ok: false,
        seats: [],
        view: null,
        errorCode: 'session.unknownGame',
      });
      await vi.advanceTimersByTimeAsync(2_000);
      expect(client.lost()).toBe('session.unknownGame');
      expect(client.view()).toBeNull();
      expect(client.retrying()).toBe(false);

      await vi.advanceTimersByTimeAsync(120_000);
      expect(hub.calls.filter((c) => c.method === 'Attach').length).toBe(2);
    } finally {
      vi.useRealTimers();
    }
  });

  it('ends with a note when SignalR reconnects but the game is gone', async () => {
    hub.responses.set('Attach', {
      ok: false,
      seats: [],
      view: null,
      errorCode: 'session.unknownGame',
    });
    hub.reconnected!();
    await vi.waitFor(() => expect(client.lost()).toBe('session.unknownGame'));
    expect(client.view()).toBeNull();
    expect(client.canAct()).toBe(false);
  });

  it('stops retrying after disconnect', async () => {
    vi.useFakeTimers();
    try {
      hub.startError = new Error('offline');
      hub.closed!();
      await client.disconnect();
      hub.startError = null;
      await vi.advanceTimersByTimeAsync(120_000);
      expect(hub.calls.filter((c) => c.method === 'Attach').length).toBe(1);
      expect(client.retrying()).toBe(false);
    } finally {
      vi.useRealTimers();
    }
  });

  it('drops a connection that was still starting when disconnect ran (Review #52)', async () => {
    let open!: () => void;
    hub.startGate = new Promise<void>((resolve) => (open = resolve));
    hub.closed!();
    const attempt = client.reconnect();
    await client.disconnect();
    open();
    expect(await attempt).toBe(false);
    expect(client.state()).toBe('disconnected');
    expect(client.view()).toBeNull();
    expect(hub.stops).toBeGreaterThan(0);
    expect(hub.calls.filter((c) => c.method === 'Attach').length).toBe(1);
  });

  it('attaches and exposes view and seats', () => {
    expect(client.view()?.version).toBe(3);
    expect(client.seats()).toEqual([0, 1]);
    expect(client.canAct()).toBe(true);
    expect(hub.calls[0]).toEqual({ method: 'Attach', args: ['g', ['t0', 't1']] });
  });

  it('offers no actions while an AI seat is on the move, even with its token (E-17)', () => {
    const players = [
      {
        id: 0,
        name: 'Anna',
        kind: 'human' as const,
        colorId: 1,
        eliminated: false,
        resigned: false,
        territories: 21,
        armies: 30,
        cards: 0,
        armiesToPlace: 0,
      },
      {
        id: 1,
        name: 'KI',
        kind: 'ai' as const,
        colorId: 2,
        eliminated: false,
        resigned: false,
        territories: 21,
        armies: 30,
        cards: 0,
        armiesToPlace: 0,
      },
    ];
    hub.push({ version: 4, events: [], view: { ...view(4, 1), players } });

    expect(client.canAct()).toBe(false);
    expect(client.aiToMove()).toBe(true);

    hub.push({ version: 5, events: [], view: { ...view(5, 0), players } });
    expect(client.canAct()).toBe(true);
    expect(client.aiToMove()).toBe(false);
  });

  it('shows a substituted turn until the player returns or the turn ends (F-55)', () => {
    hub.push({ version: 4, events: [], view: { ...view(4, 1), turn: 3 } });
    hub.pushSubstituted({ gameId: 'g', version: 4, seat: 1, turn: 3, active: true });
    expect(client.substituted()?.seat).toBe(1);

    hub.pushSubstituted({ gameId: 'g', version: 4, seat: 1, turn: 3, active: false });
    expect(client.substituted()).toBeNull();

    hub.pushSubstituted({ gameId: 'g', version: 4, seat: 1, turn: 3, active: true });
    hub.push({ version: 5, events: [], view: { ...view(5, 0), turn: 4 } });
    expect(client.substituted()).toBeNull(); // Zug vorbei
  });

  it('shows a stalled AI until a newer version arrives (Issue #34)', () => {
    const seat = {
      eliminated: false,
      resigned: false,
      territories: 21,
      armies: 30,
      cards: 0,
      armiesToPlace: 0,
    };
    const players = [
      { ...seat, id: 0, name: 'Anna', kind: 'human' as const, colorId: 1 },
      { ...seat, id: 1, name: 'KI', kind: 'ai' as const, colorId: 2 },
    ];
    hub.push({ version: 4, events: [], view: { ...view(4, 1), players } });
    hub.pushStalled({ gameId: 'g', version: 4, seat: 1, reason: 'ai.failed' });
    expect(client.aiStalled()?.reason).toBe('ai.failed');

    hub.push({ version: 5, events: [], view: { ...view(5, 1), players } });
    expect(client.aiStalled()).toBeNull();
  });

  it('ignores a stalled message of another game and forgets it on a game switch (Review #38)', async () => {
    const seat = {
      eliminated: false,
      resigned: false,
      territories: 21,
      armies: 30,
      cards: 0,
      armiesToPlace: 0,
    };
    const players = [
      { ...seat, id: 0, name: 'Anna', kind: 'human' as const, colorId: 1 },
      { ...seat, id: 1, name: 'KI', kind: 'ai' as const, colorId: 2 },
    ];
    hub.push({ version: 4, events: [], view: { ...view(4, 1), players } });
    hub.pushStalled({ gameId: 'other', version: 4, seat: 1, reason: 'ai.failed' });
    expect(client.aiStalled()).toBeNull();

    hub.pushStalled({ gameId: 'g', version: 4, seat: 1, reason: 'ai.limit' });
    expect(client.aiStalled()?.reason).toBe('ai.limit');

    hub.responses.set('Attach', {
      ok: true,
      seats: [0],
      view: { ...view(4, 1, 'g2'), players },
      errorCode: null,
    });
    await client.attach('g2', ['t']);
    expect(client.aiStalled()).toBeNull();
  });

  it('applies only the next version and ignores older ones', () => {
    hub.push({ version: 4, events: [{ type: 'armiesPlaced' }], view: view(4) });
    hub.push({ version: 4, events: [{ type: 'duplicate' }], view: view(4) });
    hub.push({ version: 2, events: [], view: view(2) });

    expect(client.view()?.version).toBe(4);
    expect(client.lastEvents()).toEqual([{ type: 'armiesPlaced' }]);
    expect(client.log().map((e) => e.type)).toEqual(['armiesPlaced']);
  });

  it('loads the snapshot once when versions are missing', async () => {
    hub.responses.set('GetSnapshot', view(8));

    hub.push({ version: 6, events: [], view: view(6) });
    hub.push({ version: 7, events: [], view: view(7) });
    await Promise.resolve();
    await Promise.resolve();

    expect(hub.calls.filter((c) => c.method === 'GetSnapshot').length).toBe(1);
    expect(client.view()?.version).toBe(8);
  });

  it('never replaces a newer view with an older snapshot (race with a push)', async () => {
    hub.responses.set('GetSnapshot', view(4));
    hub.beforeResponse = (method) => {
      if (method === 'GetSnapshot') {
        hub.push({ version: 4, events: [], view: view(4) });
        hub.push({ version: 5, events: [], view: view(5) });
      }
    };

    hub.push({ version: 9, events: [], view: view(9) }); // Lücke → Snapshot (v4), währenddessen kommen v4/v5
    await Promise.resolve();
    await Promise.resolve();

    expect(client.view()?.version).toBe(5);
  });

  it('never replaces a newer view with an older attach response', async () => {
    hub.beforeResponse = (method) => {
      if (method === 'Attach') {
        hub.push({ version: 4, events: [], view: view(4) });
      }
    };
    hub.responses.set('Attach', { ok: true, seats: [0, 1], view: view(3), errorCode: null });

    await client.attach('g', ['t0', 't1']); // Reconnect-Fall: gleiche Partie

    expect(client.view()?.version).toBe(4);
  });

  it('keeps the turn deadline that arrives before the attach response (F-60)', async () => {
    client.disconnect();
    hub.beforeResponse = (method) => {
      if (method === 'Attach') {
        (hub.handlers.get('TurnDeadline') as (m: unknown) => void)({
          gameId: 'g',
          seat: 0,
          turn: 1,
          remainingSeconds: 120,
        });
      }
    };

    await client.attach('g', ['t0', 't1']);

    expect(client.turnDeadline()?.seat).toBe(0);
  });

  it('ignores pushes before the first attach', () => {
    const fresh = TestBed.runInInjectionContext(() => new GameClient());
    fresh.applyStateChanged({ version: 1, events: [], view: view(1) });

    expect(fresh.view()).toBeNull();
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

  it('tracks reconnecting and re-attaches after a reconnect', async () => {
    hub.reconnecting?.();
    expect(client.state()).toBe('reconnecting');
    expect(client.canAct()).toBe(false);

    hub.reconnected?.();
    await Promise.resolve();

    expect(client.state()).toBe('connected');
    expect(hub.calls.filter((c) => c.method === 'Attach').length).toBe(2);
  });

  it('reports a closed connection and can reconnect afterwards', async () => {
    hub.closed?.();

    expect(client.state()).toBe('disconnected');
    expect(client.error()).toBe('connection.lost');
    await client.attach('g', ['t0']);
    expect(client.state()).toBe('connected');
  });

  it('resets everything on disconnect and when switching games', async () => {
    hub.push({ version: 4, events: [{ type: 'armiesPlaced' }], view: view(4) });

    await client.disconnect();
    expect(client.view()).toBeNull();
    expect(client.log()).toEqual([]);
    expect(client.seats()).toEqual([]);

    hub.responses.set('Attach', { ok: true, seats: [1], view: view(1, 1, 'h'), errorCode: null });
    await client.attach('h', ['x']);
    expect(client.view()?.gameId).toBe('h');
    expect(client.view()?.version).toBe(1);
  });

  it('cannot act when the active seat is not held', async () => {
    hub.responses.set('Attach', { ok: true, seats: [1], view: view(3, 0), errorCode: null });
    await client.attach('g', ['t1']);

    expect(client.canAct()).toBe(false);
  });
  describe('pause requests (GR-P, Review #73)', () => {
    const request = (id: string, expiresInMs = 30_000) => ({
      gameId: 'g',
      requestId: id,
      seat: 1,
      minutes: 5,
      expiresAt: new Date(Date.now() + expiresInMs).toISOString(),
      pending: [0],
    });
    const pushRequest = (m: ReturnType<typeof request>) =>
      (hub.handlers.get('PauseRequested') as (x: ReturnType<typeof request>) => void)(m);

    it('drops a request after it expired even without the end push', () => {
      vi.useFakeTimers();
      try {
        pushRequest(request('r1', 30_000));
        expect(client.pauseRequest()?.requestId).toBe('r1');
        vi.advanceTimersByTime(31_000);
        expect(client.pauseRequest()).toBeNull();
      } finally {
        vi.useRealTimers();
      }
    });

    it('forgets the request on a new attach and when the server no longer knows it', async () => {
      pushRequest(request('r2'));
      await client.attach('g', ['t0', 't1']);
      expect(client.pauseRequest()).toBeNull();

      pushRequest(request('r3'));
      hub.responses.set('AnswerPause', { ok: false, errorCode: 'pause.noRequest' });
      await client.pause('AnswerPause', 'r3', true);
      expect(client.pauseRequest()).toBeNull();
    });

    it('shows a rejection only for a few seconds', () => {
      vi.useFakeTimers();
      try {
        (hub.handlers.get('PauseRequestEnded') as (x: unknown) => void)({
          gameId: 'g',
          requestId: 'r4',
          reason: 'rejected',
        });
        expect(client.pauseRequestEnded()?.reason).toBe('rejected');
        vi.advanceTimersByTime(8000);
        expect(client.pauseRequestEnded()).toBeNull();
      } finally {
        vi.useRealTimers();
      }
    });
  });

  it('reloads the snapshot when the server asks for a resync (Issue #60)', async () => {
    hub.responses.set('GetSnapshot', view(9));
    (hub.handlers.get('Resync') as (m: { gameId: string }) => void)({ gameId: 'g' });
    await Promise.resolve();
    await Promise.resolve();
    expect(hub.calls.some((c) => c.method === 'GetSnapshot')).toBe(true);
  });
});

describe('newActionId', () => {
  it('produces RFC-4122 version 4 ids, also without randomUUID', () => {
    const pattern = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/;
    expect(newActionId()).toMatch(pattern);

    const original = crypto.randomUUID;
    Object.defineProperty(crypto, 'randomUUID', { value: undefined, configurable: true });
    try {
      const a = newActionId();
      const b = newActionId();
      expect(a).toMatch(pattern);
      expect(a).not.toBe(b);
    } finally {
      Object.defineProperty(crypto, 'randomUUID', { value: original, configurable: true });
    }
  });
});

describe('TokenStore', () => {
  beforeEach(() => localStorage.clear());

  it('stores tokens per game', () => {
    const store = new TokenStore();
    store.save('a', ['t1', 't2']);

    expect(new TokenStore().load('a')).toEqual(['t1', 't2']);
    expect(new TokenStore().load('b')).toEqual([]);
  });

  it('lists own games newest first with a label and forgets them (F-37)', () => {
    const store = new TokenStore();
    store.save('a', ['t1'], 'Anna, Ben');
    store.save('b', ['t2'], 'Online: Cem, Dora');

    expect(store.games().map((g) => [g.id, g.label])).toEqual([
      ['b', 'Online: Cem, Dora'],
      ['a', 'Anna, Ben'],
    ]);

    store.forget('b');
    expect(store.games().map((g) => g.id)).toEqual(['a']);
    expect(store.load('b')).toEqual([]);
  });

  it('lists tokens saved before the index existed', () => {
    localStorage.setItem('conquer.tokens.old', JSON.stringify(['t']));
    const store = new TokenStore();
    store.save('new', ['t2'], 'Neu');
    expect(store.games().map((g) => [g.id, g.label])).toEqual([
      ['new', 'Neu'],
      ['old', ''],
    ]);
  });

  it('skips index entries with an invalid date', () => {
    localStorage.setItem('conquer.tokens.a', JSON.stringify(['t']));
    localStorage.setItem(
      'conquer.games',
      JSON.stringify([{ id: 'a', savedAt: 'kaputt', label: 'x' }]),
    );
    expect(new TokenStore().games()).toEqual([{ id: 'a', savedAt: '', label: '' }]);
  });

  it('keeps at most the newest saved games', () => {
    const store = new TokenStore();
    for (let i = 0; i < MAX_SAVED_GAMES + 2; i++) {
      store.save(`g${i}`, ['t']);
    }
    expect(store.games().length).toBe(MAX_SAVED_GAMES);
    expect(localStorage.getItem('conquer.tokens.g0')).toBeNull();
  });

  it('ignores malformed storage content', () => {
    localStorage.setItem('conquer.tokens.x', '{"no":"array"}');
    localStorage.setItem('conquer.tokens.y', 'kaputt');

    expect(new TokenStore().load('x')).toEqual([]);
    expect(new TokenStore().load('y')).toEqual([]);
  });
});
