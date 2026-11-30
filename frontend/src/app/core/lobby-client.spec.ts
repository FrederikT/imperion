import { TestBed } from '@angular/core/testing';
import { HubLike } from './game-client';
import { LOBBY_HUB_FACTORY, LobbyClient, LobbyView, lobbyErrorText } from './lobby-client';

/** Antworten aller Fake-Verbindungen (eine neue Verbindung nach onclose antwortet gleich). */
const shared = new Map<string, unknown>();

class FakeHub implements HubLike {
  readonly calls: { method: string; args: unknown[] }[] = [];
  readonly handlers = new Map<string, (...args: never[]) => void>();
  responses = shared;

  start = () => Promise.resolve();
  stop = () => Promise.resolve();
  invoke<T>(method: string, ...args: unknown[]): Promise<T> {
    this.calls.push({ method, args });
    return Promise.resolve(this.responses.get(method) as T);
  }
  on(method: string, handler: (...args: never[]) => void): void {
    this.handlers.set(method, handler);
  }
  reconnected: (() => void) | null = null;
  closed: (() => void) | null = null;
  onreconnecting = () => undefined;
  onreconnected(handler: () => void): void {
    this.reconnected = handler;
  }
  onclose(handler: () => void): void {
    this.closed = handler;
  }
  push(method: string, arg: unknown): void {
    (this.handlers.get(method) as unknown as (a: unknown) => void)(arg);
  }
}

const lobby = (version: number, seats: [string, string][] = [['a1', 'Anna']]): LobbyView => ({
  id: 'L',
  code: 'ABC234',
  public: true,
  options: {
    victory: 'worldDomination',
    cardValues: 'escalating',
    jokers: 'none',
    twoPlayer: 'noNeutral',
    fortify: 'connectedOnce',
  },
  seats: seats.map(([id, name], index) => ({
    index,
    id,
    name,
    kind: 'human',
    colorId: index + 1,
    ready: index === 0,
    leader: index === 0,
  })),
  gameId: null,
  version,
});

describe('LobbyClient', () => {
  let hub: FakeHub;
  let client: LobbyClient;

  let hubs: FakeHub[];

  beforeEach(() => {
    localStorage.clear();
    shared.clear();
    hubs = [];
    hub = new FakeHub();
    TestBed.configureTestingModule({
      providers: [
        {
          provide: LOBBY_HUB_FACTORY,
          useValue: () => {
            // erste Verbindung: die im Test vorbereitete, danach jeweils eine neue
            const next = hubs.length === 0 ? hub : new FakeHub();
            hubs.push(next);
            return next;
          },
        },
      ],
    });
    client = TestBed.inject(LobbyClient);
  });

  it('builds a new connection after the old one gave up (Review #48)', async () => {
    hub.responses.set('ListLobbies', []);
    await client.list();
    hubs[0].closed!();
    expect(client.state()).toBe('disconnected');

    await client.list();
    expect(hubs.length).toBe(2);
    expect(client.state()).toBe('connected');
  });

  it('closes the lobby when the seat was removed during a reconnect (Review #48)', async () => {
    hub.responses.set('CreateLobby', {
      ok: true,
      lobby: lobby(1),
      seat: 0,
      token: 'T',
      errorCode: null,
    });
    await client.create('Anna', 1, true);
    hub.responses.set('AttachLobby', {
      ok: false,
      lobby: null,
      seat: -1,
      token: null,
      errorCode: 'lobby.notMember',
    });
    localStorage.clear(); // auch ohne localStorage über die Mitgliedschaft im Speicher

    hub.reconnected!();
    await new Promise((r) => setTimeout(r));

    expect(hub.calls.at(-1)).toEqual({ method: 'AttachLobby', args: ['L', 'T'] });
    expect(client.closed()).toBe(true);
  });

  it('keeps the token and its seat id after creating, and uses them for later calls', async () => {
    hub.responses.set('CreateLobby', {
      ok: true,
      lobby: lobby(1),
      seat: 0,
      token: 'T',
      errorCode: null,
    });
    hub.responses.set('SetReady', { ok: true, errorCode: null });

    await client.create('Anna', 1, true);
    await client.setReady(true);

    expect(client.me()?.name).toBe('Anna');
    expect(client.loadMembership('L')).toEqual({ lobbyId: 'L', token: 'T', seatId: 'a1' });
    expect(hub.calls.at(-1)).toEqual({ method: 'SetReady', args: ['L', 'T', true] });
  });

  it('ignores older lobby views and other lobbies', async () => {
    hub.responses.set('JoinLobby', {
      ok: true,
      lobby: lobby(3, [
        ['a1', 'Anna'],
        ['b2', 'Ben'],
      ]),
      seat: 1,
      token: 'B',
      errorCode: null,
    });
    await client.join('abc234', 'Ben');

    hub.push(
      'LobbyChanged',
      lobby(2, [
        ['a1', 'Anna'],
        ['b2', 'Ben'],
      ]),
    );
    hub.push('LobbyChanged', { ...lobby(9), id: 'other' });
    expect(client.lobby()?.version).toBe(3);

    hub.push(
      'LobbyChanged',
      lobby(4, [
        ['a1', 'Anna'],
        ['b2', 'Ben'],
        ['c3', 'KI 1'],
      ]),
    );
    expect(client.lobby()?.seats.length).toBe(3);
    expect(client.me()?.id).toBe('b2');
  });

  it('notices being removed, by a missing seat or by LobbyRemoved', async () => {
    hub.responses.set('JoinLobby', {
      ok: true,
      lobby: lobby(3, [
        ['a1', 'Anna'],
        ['b2', 'Ben'],
      ]),
      seat: 1,
      token: 'B',
      errorCode: null,
    });
    await client.join('abc234', 'Ben');
    hub.push('LobbyRemoved', 'L');
    expect(client.closed()).toBe(true);

    await client.join('abc234', 'Ben');
    expect(client.closed()).toBe(false);
    hub.push('LobbyChanged', lobby(5, [['a1', 'Anna']]));
    expect(client.closed()).toBe(true);
  });

  it('removes seats by their id and forgets the membership after leaving', async () => {
    hub.responses.set('CreateLobby', {
      ok: true,
      lobby: lobby(1),
      seat: 0,
      token: 'T',
      errorCode: null,
    });
    hub.responses.set('RemoveSeat', { ok: true, errorCode: null });
    hub.responses.set('LeaveLobby', { ok: true, errorCode: null });
    await client.create('Anna', 1, true);

    await client.removeSeat('b2');
    expect(hub.calls.at(-1)).toEqual({ method: 'RemoveSeat', args: ['L', 'T', 'b2'] });
    await client.leave();

    expect(client.membership()).toBeNull();
    expect(client.loadMembership('L')).toBeNull();
  });

  it('reattaches with the stored token after a reload', async () => {
    localStorage.setItem('conquer.lobby.L', JSON.stringify({ token: 'T', seatId: 'a1' }));
    hub.responses.set('AttachLobby', {
      ok: true,
      lobby: lobby(7),
      seat: 0,
      token: null,
      errorCode: null,
    });

    const r = await client.attach('L');

    expect(r?.ok).toBe(true);
    expect(hub.calls[0]).toEqual({ method: 'AttachLobby', args: ['L', 'T'] });
    expect(client.me()?.leader).toBe(true);
    expect(await client.attach('unbekannt')).toBeNull();
  });

  it('translates error codes', () => {
    expect(lobbyErrorText('lobby.notFound')).toBe('Keine Lobby mit diesem Code.');
    expect(lobbyErrorText('x.y')).toContain('x.y');
    expect(lobbyErrorText(null)).toBeNull();
  });
});
