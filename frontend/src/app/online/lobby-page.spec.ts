import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { data } from '../../testing/map-fixture';
import { LobbyClient, LobbyView, Membership } from '../core/lobby-client';
import { MapDataService } from '../core/map-data';
import { TokenStore } from '../core/token-store';
import { LobbyPage } from './lobby-page';

const view = (gameId: string | null, version: number): LobbyView => ({
  id: 'L',
  code: 'ABC234',
  public: true,
  options: {
    victory: 'worldDomination',
    cardValues: 'escalating',
    jokers: 'none',
    twoPlayer: 'noNeutral',
  },
  seats: [
    { index: 0, id: 'a1', name: 'Anna', kind: 'human', colorId: 1, ready: true, leader: true },
    { index: 1, id: 'b2', name: 'Ben', kind: 'human', colorId: 2, ready: true, leader: false },
  ],
  gameId,
  version,
});

describe('LobbyPage', () => {
  it('stores only the own token and opens the game exactly once after the start', async () => {
    const lobby = signal<LobbyView | null>(view(null, 1));
    const membership = signal<Membership | null>({ lobbyId: 'L', token: 'T-ben', seatId: 'b2' });
    let forgotten = 0;
    const client = {
      lobby,
      membership,
      closed: signal(false),
      state: signal('connected'),
      me: signal(view(null, 1).seats[1]),
      forget: () => {
        forgotten++;
        membership.set(null);
      },
      attach: async () => null,
      chat: signal([]),
      sendChat: async () => ({ ok: true, errorCode: null }),
    };
    const saved: [string, string[]][] = [];
    await TestBed.configureTestingModule({
      imports: [LobbyPage],
      providers: [
        provideRouter([]),
        { provide: LobbyClient, useValue: client },
        { provide: MapDataService, useValue: { load: async () => data } },
        {
          provide: TokenStore,
          useValue: {
            save: (g: string, t: string[]) => saved.push([g, t]),
            rememberLast: () => undefined,
          },
        },
      ],
    }).compileComponents();
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(LobbyPage);
    fixture.componentRef.setInput('id', 'L');
    await fixture.whenStable();

    lobby.set(view('G', 2));
    await fixture.whenStable();
    lobby.set(view('G', 3)); // weiteres LobbyChanged nach dem Start
    await fixture.whenStable();

    expect(saved).toEqual([['G', ['T-ben']]]);
    expect(forgotten).toBe(1);
    expect(navigate).toHaveBeenCalledTimes(1);
    expect(navigate).toHaveBeenCalledWith(['/game', 'G']);
  });
});
