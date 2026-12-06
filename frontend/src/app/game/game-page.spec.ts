import { computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { cardsWith, colorsJson, data, makeView, mapJson, player } from '../../testing/map-fixture';
import { GameClient } from '../core/game-client';
import { MapData, MapDataService } from '../core/map-data';
import { GameEvent, PlayerView } from '../core/protocol';
import { SettingsService } from '../core/settings';
import { TokenStore } from '../core/token-store';
import { DEFENSE_HOLD_MS, GamePage, needsHandover, WATCHED_ROLL_MS } from './game-page';

const GAME_ID = '2a9f7526-9638-4b8f-89e9-09dad83ed99a';
const hand = cardsWith('infantry').slice(0, 2);

describe('needsHandover', () => {
  const view = (overrides: Partial<PlayerView>) => makeView({ turn: 1, ...overrides });

  it('hands over between human seats after the initial placement', () => {
    expect(needsHandover(view({ currentPlayer: 1 }), [0, 1])).toBe(true);
    expect(needsHandover(view({ turn: 0, phase: 'initialPlacement' }), [0, 1])).toBe(false);
    expect(needsHandover(view({ phase: 'gameOver' }), [0, 1])).toBe(false);
  });

  it('skips AI seats, eliminated humans and seats of other devices', () => {
    const ai = [player(0, 'Anna'), { ...player(1, 'Robo'), kind: 'ai' as const }];
    expect(needsHandover(view({ players: ai, currentPlayer: 1 }), [0, 1])).toBe(false);
    expect(needsHandover(view({ players: ai, currentPlayer: 0 }), [0, 1])).toBe(false);
    const out = [player(0, 'Anna'), { ...player(1, 'Ben'), eliminated: true }];
    expect(needsHandover(view({ players: out }), [0, 1])).toBe(false);
    expect(needsHandover(view({ currentPlayer: 1 }), [0])).toBe(false);
  });

  it('hands over once per seat in the initial placement to show the mission (E-45)', () => {
    const setup = view({
      turn: 0,
      phase: 'initialPlacement',
      currentPlayer: 1,
      mission: { missionId: 3, fallback: false },
    });
    expect(needsHandover(setup, [0, 1])).toBe(true);
    expect(needsHandover(setup, [0, 1], new Set([1]))).toBe(false);
    expect(needsHandover({ ...setup, mission: null }, [0, 1])).toBe(false);
  });
});

describe('GamePage hotseat handover', () => {
  async function render(initial: PlayerView, mapData: MapData = data) {
    const view = signal<PlayerView | null>(initial);
    const seats = signal([0, 1]);
    const state = signal<'connected'>('connected');
    const client = {
      view,
      seats,
      state,
      lastEvents: signal<GameEvent[]>([]),
      log: signal<GameEvent[]>([]),
      chat: signal([]), // online-Ansicht (nur ein Sitz auf diesem Gerät)
      error: signal<string | null>(null),
      currentPlayer: computed(() => view()?.players.find((p) => p.id === view()?.currentPlayer)),
      canAct: computed(() => {
        const v = view();
        return (
          !!v &&
          seats().includes(v.currentPlayer) &&
          v.players.find((p) => p.id === v.currentPlayer)?.kind !== 'ai'
        );
      }),
      aiToMove: signal(false),
      retrying: signal(false),
      lost: signal<string | null>(null),
      pauseRequest: signal(null),
      pauseRequestEnded: signal(null),
      turnDeadline: signal<{ seat: number; turn: number; endsAt: number } | null>(null),
      aiStalled: signal<{ version: number; seat: number; reason: string } | null>(null),
      substituted: signal<{
        gameId: string;
        version: number;
        seat: number;
        turn: number;
        active: boolean;
      } | null>(null),
      attach: async () => ({ ok: true }),
      disconnect: async () => undefined,
      submit: async () => ({ accepted: true }),
    };
    await TestBed.configureTestingModule({
      imports: [GamePage],
      providers: [
        provideRouter([]),
        { provide: GameClient, useValue: client },
        { provide: MapDataService, useValue: { load: async () => mapData } },
        { provide: TokenStore, useValue: { load: () => ['t0', 't1'] } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(GamePage);
    fixture.componentRef.setInput('id', GAME_ID);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    return { fixture, element, view };
  }

  it('shows the style of the game map and returns to the setting on leaving (E-34, E-43)', async () => {
    const root = document.documentElement;
    const classic = await render(makeView());
    TestBed.tick();
    expect(root.dataset['mapStyle']).toBeUndefined();
    classic.fixture.destroy();
    TestBed.resetTestingModule();

    const antike = await render(makeView(), new MapData({ ...mapJson, id: 'antike' }, colorsJson));
    TestBed.tick();
    expect(root.dataset['mapStyle']).toBe('antike');
    antike.fixture.destroy();
    TestBed.tick();
    expect(root.dataset['mapStyle']).toBeUndefined();
  });

  it('shows the remaining turn time only for the turn the server reported (F-60)', async () => {
    const { fixture, element, view } = await render(makeView({ turn: 3, currentPlayer: 0 }));
    const client = TestBed.inject(GameClient) as unknown as {
      turnDeadline: { set(v: { seat: number; turn: number; endsAt: number } | null): void };
    };

    client.turnDeadline.set({ seat: 0, turn: 3, endsAt: Date.now() + 125_000 });
    await fixture.whenStable();
    expect(element.querySelector('.turn-timer')?.textContent).toMatch(/2:0\d/); // Uhr der Komponente tickt sekundenweise

    view.set(makeView({ turn: 3, currentPlayer: 1 })); // anderer Sitz: alte Restzeit nicht zeigen
    await fixture.whenStable();
    expect(element.querySelector('.turn-timer')).toBeNull();
  });

  it('marks the own turn and announces the last 30 seconds once (F-60, WCAG 2.2.1)', async () => {
    const { fixture, element } = await render(makeView({ turn: 3, currentPlayer: 0 }));
    const client = TestBed.inject(GameClient) as unknown as {
      turnDeadline: { set(v: { seat: number; turn: number; endsAt: number } | null): void };
    };

    client.turnDeadline.set({ seat: 0, turn: 3, endsAt: Date.now() + 25_000 });
    await fixture.whenStable();
    const timer = element.querySelector('.turn-timer');
    expect(timer?.classList).toContain('own');
    expect(timer?.classList).toContain('urgent');
    expect(timer?.textContent).toContain('Deine Zeit');
    expect(element.textContent).toContain('Noch 30 Sekunden für deinen Zug.');
  });

  it('hides hand and actions until the next human confirms, also after a reload', async () => {
    const { fixture, element, view } = await render(makeView({ turn: 1, hand }));
    document.body.appendChild(element);

    // Erstes Laden mitten in der Partie: erst Übergabe, keine Karten sichtbar
    expect(element.querySelector('[role="dialog"]')?.textContent).toContain('Übergabe an Anna');
    expect(element.querySelector('app-hand-panel .hand')).toBeNull();
    expect(element.querySelector('.neatline')?.hasAttribute('inert')).toBe(true);

    const client = TestBed.inject(GameClient);
    client.error.set('action.notAdjacent');
    (element.querySelector('[role="dialog"] button') as HTMLButtonElement).click();
    await fixture.whenStable();
    await new Promise((r) => setTimeout(r));
    expect(element.querySelector('[role="dialog"]')).toBeNull();
    expect(element.querySelector('app-hand-panel .hand')).not.toBeNull();
    expect(document.activeElement?.id).toBe('panel-title');
    expect(client.error()).toBeNull();

    // Zugwechsel zu Ben: wieder verdeckt
    view.set(
      makeView({ version: 2, turn: 1, currentPlayer: 1, hand: cardsWith('cavalry').slice(0, 1) }),
    );
    await fixture.whenStable();
    expect(element.querySelector('[role="dialog"]')?.textContent).toContain('Übergabe an Ben');
    expect(element.querySelector('app-hand-panel .hand')).toBeNull();
    element.remove();
  });

  it('explains where missions and cards come from when there are none (F-68)', async () => {
    const { fixture, element } = await render(makeView({ turn: 1, hand: [] }));
    (element.querySelector('[role="dialog"] button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(element.querySelector('.mission')).toBeNull();
    expect(element.querySelector('.mission-off')?.textContent).toContain('Ohne geheime Missionen');
    expect(element.querySelector('.hand-empty')?.textContent).toContain(
      'mindestens ein Land eroberst',
    );
  });

  it('shows the own mission only after the handover and reveals all missions at the end', async () => {
    const rules = {
      victory: 'missions' as const,
      cardValues: 'escalating' as const,
      jokers: 'none' as const,
      twoPlayer: 'noNeutral' as const,
      fortify: 'connectedOnce' as const,
    };
    const { fixture, element, view } = await render(
      makeView({
        turn: 1,
        rules,
        mission: { missionId: 4, fallback: false },
        missionProgress: [
          { kind: 'continent', continentId: 'asia', have: 3, need: 12 },
          { kind: 'continent', continentId: 'africa', have: 6, need: 6 },
        ],
      }),
    );

    // Erstes Laden: Übergabe offen, keine Mission sichtbar
    expect(element.querySelector('[role="dialog"]')?.textContent).toContain('Karten und Mission');
    expect(element.querySelector('.mission')).toBeNull();

    (element.querySelector('[role="dialog"] button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(element.querySelector('.mission')?.textContent).toContain('Erobere Asien und Afrika.');
    // F-68: Fortschritt je Teilziel, erfülltes Ziel mit Haken
    const goals = [...element.querySelectorAll('.mission-goals li')].map((li) =>
      li.textContent?.trim(),
    );
    expect(goals).toEqual(['Asien: 3 von 12 Ländern', '✓ Afrika: 6 von 6 Ländern']);
    expect(element.querySelector('.mission-off')).toBeNull();

    // Zugwechsel: die Sicht enthält schon Bens Mission, sie bleibt bis zur Bestätigung verdeckt
    view.set(
      makeView({
        version: 2,
        turn: 1,
        currentPlayer: 1,
        rules,
        mission: { missionId: 8, fallback: false },
      }),
    );
    await fixture.whenStable();
    expect(element.querySelector('.mission')).toBeNull();
    expect(element.textContent).not.toContain('Besitze 24 Länder.');

    // Spielende: alle Missionen aufgedeckt, keine eigene Missionsbox mehr
    view.set(
      makeView({
        version: 3,
        turn: 2,
        phase: 'gameOver',
        winner: 0,
        rules,
        mission: { missionId: 4, fallback: false },
        revealedMissions: [
          { missionId: 4, fallback: false },
          { missionId: 10, fallback: true },
        ],
      }),
    );
    await fixture.whenStable();
    const list = element.querySelector('.gameover .missions')?.textContent ?? '';
    expect(list).toContain('Anna');
    expect(list).toContain('Erobere Asien und Afrika.');
    expect(list).toContain('Ben');
    expect(list).toContain('Ersatzauftrag');
    expect(element.querySelector('.mission')).toBeNull();
  });

  it('shows each seat its mission once after a handover in the initial placement (E-45)', async () => {
    const rules = {
      victory: 'missions' as const,
      cardValues: 'escalating' as const,
      jokers: 'none' as const,
      twoPlayer: 'noNeutral' as const,
      fortify: 'connectedOnce' as const,
    };
    const setup = (version: number, currentPlayer: number) =>
      makeView({
        version,
        turn: 0,
        phase: 'initialPlacement',
        currentPlayer,
        rules,
        mission: { missionId: 4, fallback: false },
      });
    const { fixture, element, view } = await render(setup(1, 0));
    // Vor der Bestätigung verdeckt
    expect(element.querySelector('[role="dialog"]')).not.toBeNull();
    expect(element.querySelector('.mission')).toBeNull();

    fixture.componentInstance.confirmHandover();
    await fixture.whenStable();
    expect(element.textContent).toContain('Asien und Afrika');

    // Nächster Sitz: eigene Übergabe; danach kommt Sitz 0 ohne Übergabe wieder dran, die Mission bleibt verdeckt
    view.set(setup(2, 1));
    await fixture.whenStable();
    expect(element.querySelector('[role="dialog"]')).not.toBeNull();
    fixture.componentInstance.confirmHandover();
    view.set(setup(3, 0));
    await fixture.whenStable();
    expect(element.querySelector('[role="dialog"]')).toBeNull();
    expect(element.querySelector('.mission')).toBeNull();
  });

  it('shows the mission during the initial placement against the AI without handover (E-45)', async () => {
    const players = [player(0, 'Anna'), { ...player(1, 'Robo'), kind: 'ai' as const }];
    const { fixture, element } = await render(
      makeView({
        turn: 0,
        phase: 'initialPlacement',
        players,
        rules: {
          victory: 'missions',
          cardValues: 'escalating',
          jokers: 'none',
          twoPlayer: 'noNeutral',
          fortify: 'connectedOnce',
        },
        mission: { missionId: 4, fallback: false },
      }),
    );
    await fixture.whenStable();
    expect(element.querySelector('[role="dialog"]')).toBeNull();
    expect(element.textContent).toContain('Asien und Afrika');
  });

  it('clears the selection after every placement, even when versions are skipped', async () => {
    // Nach schnellen KI-Zügen kommt per Snapshot wieder dieselbe Menschin am Zug an (gleicher Spieler, neue Version)
    const { fixture, element, view } = await render(
      makeView({ turn: 0, phase: 'initialPlacement', placementQuota: 1 }),
    );
    fixture.componentInstance.onActivated('brazil');
    await fixture.whenStable();
    expect(fixture.componentInstance.selection().source).toBe('brazil');

    view.set(makeView({ version: 4, turn: 0, phase: 'initialPlacement', placementQuota: 1 }));
    await fixture.whenStable();

    expect(fixture.componentInstance.selection().source).toBeNull();
    expect(element.textContent).toContain('Wähle ein eigenes Land');
  });

  it('drops the selection after an initial placement even if the answer arrives late', async () => {
    const { fixture } = await render(
      makeView({ turn: 0, phase: 'initialPlacement', placementQuota: 1 }),
    );
    fixture.componentInstance.onActivated('brazil');
    await fixture.componentInstance.submit({
      type: 'placeArmies',
      territoryId: 'brazil',
      count: 1,
    });

    expect(fixture.componentInstance.selection().source).toBeNull();
  });

  it('does not restore the selection when the last placement already started turn 1', async () => {
    // Der Server verteilt den neuen Stand vor der Antwort: beim Eintreffen der Antwort ist schon Verstärken
    const { fixture, view } = await render(
      makeView({ turn: 0, phase: 'initialPlacement', placementQuota: 1 }),
    );
    const client = TestBed.inject(GameClient) as unknown as { submit: () => Promise<unknown> };
    client.submit = async () => {
      view.set(makeView({ version: 5, turn: 1, phase: 'reinforce', currentPlayer: 1 }));
      await fixture.whenStable();
      return { accepted: true };
    };
    fixture.componentInstance.onActivated('brazil');

    await fixture.componentInstance.submit({
      type: 'placeArmies',
      territoryId: 'brazil',
      count: 1,
    });

    expect(fixture.componentInstance.selection().source).toBeNull();
  });

  it('keeps the screen reader quiet while the AI moves', async () => {
    const { fixture, element } = await render(makeView({ turn: 1 }));
    const client = TestBed.inject(GameClient) as unknown as {
      aiToMove: ReturnType<typeof signal<boolean>>;
      lastEvents: ReturnType<typeof signal<GameEvent[]>>;
    };
    client.lastEvents.set([{ type: 'turnEnded', playerId: 0 }]);
    client.aiToMove.set(true);
    await fixture.whenStable();

    expect(fixture.componentInstance.announcement()).toBe('');
    expect(element.querySelector('header .status')?.getAttribute('aria-live')).toBe('off');

    client.aiToMove.set(false);
    await fixture.whenStable();
    expect(fixture.componentInstance.announcement()).toContain('beendet den Zug');
    expect(element.querySelector('header .status')?.getAttribute('aria-live')).toBe('polite');
  });

  it('announces a stalled AI with the seat name (Issue #34)', async () => {
    const { fixture, element } = await render(makeView({ turn: 1 }));
    const client = TestBed.inject(GameClient) as unknown as {
      aiStalled: ReturnType<
        typeof signal<{ version: number; seat: number; reason: string } | null>
      >;
    };
    client.aiStalled.set({ version: 1, seat: 1, reason: 'ai.failed' });
    await fixture.whenStable();

    const alert = element.querySelector('.ai-stalled');
    expect(alert?.getAttribute('role')).toBe('alert');
    expect(alert?.textContent).toContain('kommt nicht weiter');
  });

  it('does not hand over during the initial placement', async () => {
    const { fixture, element, view } = await render(
      makeView({ turn: 0, phase: 'initialPlacement', placementQuota: 1 }),
    );
    view.set(makeView({ version: 2, turn: 0, phase: 'initialPlacement', currentPlayer: 1 }));
    await fixture.whenStable();
    expect(element.querySelector('[role="dialog"]')).toBeNull();
    expect(element.querySelector('app-play-panel')).not.toBeNull();
  });

  it('shows readable texts for rejected actions and a game-over note', async () => {
    const { fixture, element, view } = await render(
      makeView({ turn: 0, phase: 'initialPlacement' }),
    );
    TestBed.inject(GameClient).error.set('action.notAdjacent');
    view.set(makeView({ version: 8, turn: 5, currentPlayer: 1 }));
    await fixture.whenStable();
    expect(element.querySelector('[role="dialog"]')).not.toBeNull();
    // Spielende schließt eine offene Übergabe
    view.set(makeView({ version: 9, turn: 5, phase: 'gameOver', winner: 0 }));
    await fixture.whenStable();
    expect(element.querySelector('.error')?.textContent).toContain('nicht benachbart');
    expect(element.querySelector('.gameover')?.textContent).toContain('Anna gewinnt');
    expect(element.querySelector('app-play-panel')?.textContent).toContain(
      'Die Partie ist beendet.',
    );
  });

  it('opens the battle view, blocks the page behind it and retreats (Schritt 10.4)', async () => {
    const { fixture, element } = await render(
      makeView({ turn: 1, phase: 'attack' }, { brazil: 5 }),
    );
    const page = fixture.componentInstance;
    page.confirmHandover();
    page.selection.set({ source: 'brazil', target: 'north-africa' });
    page.openBattle();
    await fixture.whenStable();
    expect(element.querySelector('app-battle-view [role="dialog"]')).not.toBeNull();
    expect(element.querySelector('.below')?.hasAttribute('inert')).toBe(true);
    expect(element.querySelector('.neatline')?.hasAttribute('inert')).toBe(true);

    page.retreat();
    await fixture.whenStable();
    expect(element.querySelector('app-battle-view')).toBeNull();
    expect(page.selection()).toEqual({ source: null, target: null });
  });

  it('keeps the battle open while occupying and names the defender from the log', async () => {
    const view = makeView({
      turn: 1,
      phase: 'occupy',
      occupation: { from: 'brazil', to: 'north-africa', minArmies: 3, maxArmies: 4 },
    });
    const { fixture, element } = await render(view);
    fixture.componentInstance.confirmHandover();
    (TestBed.inject(GameClient).log as ReturnType<typeof signal<GameEvent[]>>).set([
      {
        type: 'territoryConquered',
        from: 'brazil',
        to: 'north-africa',
        defenderId: 1,
        minArmies: 3,
      },
    ]);
    await fixture.whenStable();
    expect(element.querySelector('.side.defender .side-owner')?.textContent).toContain(
      view.players[1].name,
    );
  });

  it('takes only the dice of the open battle and announces phases but not after occupying', async () => {
    const { fixture, view } = await render(makeView({ turn: 1, phase: 'attack' }, { brazil: 5 }));
    const page = fixture.componentInstance;
    const client = TestBed.inject(GameClient);
    const events = client.lastEvents as ReturnType<typeof signal<GameEvent[]>>;
    page.confirmHandover();
    page.selection.set({ source: 'brazil', target: 'north-africa' });
    page.openBattle();
    await fixture.whenStable();

    const roll = (from: string, to: string) => ({
      type: 'diceRolled',
      from,
      to,
      attackerDice: [6],
      defenderDice: [1],
      attackerLosses: 0,
      defenderLosses: 1,
    });
    events.set([roll('peru', 'brazil')]);
    await fixture.whenStable();
    expect(page.battleRoll()).toBeNull();
    events.set([roll('brazil', 'north-africa')]);
    await fixture.whenStable();
    expect(page.battleRoll()?.defenderLosses).toBe(1);

    // Eroberung → Nachrücken → wieder Angreifen: keine neue Ansage
    page.banner.set(null);
    view.set(
      makeView({
        turn: 1,
        phase: 'occupy',
        occupation: { from: 'brazil', to: 'north-africa', minArmies: 1, maxArmies: 4 },
      }),
    );
    await fixture.whenStable();
    view.set(makeView({ turn: 1, phase: 'attack' }));
    await fixture.whenStable();
    expect(page.banner()).toBeNull();

    // Wechsel nach Bewegen: Ansage mit Name und Phase
    view.set(makeView({ turn: 1, phase: 'fortify' }));
    await fixture.whenStable();
    expect(page.banner()?.text).toContain('Bewegen');
  });

  it('switches the theme from the header, but not on the ancient map (E-49)', async () => {
    const { fixture, element } = await render(makeView({ turn: 1, phase: 'attack' }));
    const settings = TestBed.inject(SettingsService);
    settings.update({ theme: 'light' });
    await fixture.whenStable();
    const toggle = () =>
      [...element.querySelectorAll('header button')].find((b) => b.textContent!.includes('Dunkel'));
    toggle()!.dispatchEvent(new MouseEvent('click'));
    await fixture.whenStable();
    expect(settings.settings().theme).toBe('dark');
    expect(toggle()!.getAttribute('aria-pressed')).toBe('true');

    fixture.componentInstance.mapData.set(new MapData({ ...mapJson, id: 'antike' }, colorsJson));
    await fixture.whenStable();
    expect(toggle()).toBeUndefined();
  });

  it('lets a defender on the same device choose while the attacker waits (E-50)', async () => {
    const { fixture, element } = await render(
      makeView({
        turn: 1,
        phase: 'awaitDefense',
        pendingAttack: { from: 'brazil', to: 'north-africa', attackerDice: 3, defenderId: 1 },
      }),
    );
    const page = fixture.componentInstance;
    page.confirmHandover();
    page.selection.set({ source: 'brazil', target: 'north-africa' });
    page.openBattle();
    await fixture.whenStable();

    expect(page.defense()?.defenderId).toBe(1);
    expect(page.battle()).toBeNull();
    expect(element.querySelector('app-defense-dialog')).not.toBeNull();

    // gewählt wird für den Sitz des Verteidigers, nicht für den Sitz am Zug
    const client = TestBed.inject(GameClient);
    const submit = vi.spyOn(client, 'submit');
    await page.chooseDefense(2);
    expect(submit).toHaveBeenCalledWith({ type: 'chooseDefense', dice: 2 }, 1);
  });

  it('keeps the defense dialog behind a pending handover (Review E-50)', async () => {
    const { fixture, element } = await render(
      makeView({
        turn: 1,
        phase: 'awaitDefense',
        pendingAttack: { from: 'brazil', to: 'north-africa', attackerDice: 3, defenderId: 1 },
      }),
    );
    expect(fixture.componentInstance.handoverTo()).not.toBeNull();
    expect(element.querySelector('app-defense-dialog')).toBeNull();
  });

  it('shows battles of others in the battle view while watching (E-50, E-53)', async () => {
    const robo = { ...player(1, 'Robo'), kind: 'ai' as const };
    const { fixture, element, view } = await render(
      makeView({ turn: 1, phase: 'attack', currentPlayer: 1, players: [player(0, 'Anna'), robo] }),
    );
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    try {
      const page = fixture.componentInstance;
      const events = TestBed.inject(GameClient).lastEvents as ReturnType<
        typeof signal<GameEvent[]>
      >;
      // Dieses Gerät hält nur Sitz 0; Sitz 1 ist die KI
      (TestBed.inject(GameClient).seats as ReturnType<typeof signal<number[]>>).set([0]);
      events.set([
        {
          type: 'diceRolled',
          attackerId: 1,
          defenderId: 0,
          from: 'north-africa',
          to: 'brazil',
          attackerDice: [6, 3],
          defenderDice: [5],
          attackerLosses: 0,
          defenderLosses: 1,
        },
      ]);
      await fixture.whenStable();
      const shown = element.querySelector('app-battle-view')!;
      expect(shown.querySelector('.scrim.watching')).not.toBeNull();
      expect(shown.querySelector('[role="dialog"]')!.hasAttribute('aria-modal')).toBe(false);
      expect(shown.textContent).toContain('Brasilien');
      expect(shown.textContent).not.toContain('Würfeln');
      expect(document.activeElement?.closest('app-battle-view')).toBeNull();

      // „Schließen“ blendet den Kampf aus
      [...shown.querySelectorAll('button')]
        .find((b) => b.textContent?.includes('Schließen'))!
        .click();
      await fixture.whenStable();
      expect(element.querySelector('app-battle-view')).toBeNull();

      // Würfe des eigenen offenen Kampfes zeigt die eigene Kampfansicht, nicht der Zuschaumodus
      view.set(makeView({ turn: 1, phase: 'attack' }));
      await fixture.whenStable();
      page.confirmHandover();
      page.selection.set({ source: 'brazil', target: 'north-africa' });
      page.openBattle();
      await fixture.whenStable();
      events.set([
        {
          type: 'diceRolled',
          attackerId: 0,
          defenderId: 1,
          from: 'brazil',
          to: 'north-africa',
          attackerDice: [4],
          defenderDice: [2],
          attackerLosses: 0,
          defenderLosses: 1,
        },
      ]);
      await fixture.whenStable();
      expect(page.watchedRoll()).toBeNull();
      expect(element.querySelector('.scrim.watching')).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });

  it('closes a watched battle a while after the last roll (E-53)', async () => {
    const robo = { ...player(1, 'Robo'), kind: 'ai' as const };
    const { fixture, element } = await render(
      makeView({ turn: 1, phase: 'attack', currentPlayer: 1, players: [player(0, 'Anna'), robo] }),
    );
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    try {
      const events = TestBed.inject(GameClient).lastEvents as ReturnType<
        typeof signal<GameEvent[]>
      >;
      // Dieses Gerät hält nur Sitz 0; Sitz 1 ist die KI
      (TestBed.inject(GameClient).seats as ReturnType<typeof signal<number[]>>).set([0]);
      events.set([
        {
          type: 'diceRolled',
          attackerId: 1,
          defenderId: 0,
          from: 'north-africa',
          to: 'brazil',
          attackerDice: [6],
          defenderDice: [5],
          attackerLosses: 0,
          defenderLosses: 1,
        },
      ]);
      await fixture.whenStable();
      expect(element.querySelector('.scrim.watching')).not.toBeNull();
      vi.advanceTimersByTime(WATCHED_ROLL_MS);
      await fixture.whenStable();
      expect(element.querySelector('.scrim.watching')).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });

  it('keeps the last defended roll visible before the next defense dialog (E-55)', async () => {
    const robo = { ...player(1, 'Robo'), kind: 'ai' as const };
    const players = [player(0, 'Anna'), robo];
    const { fixture, element, view } = await render(
      makeView({ turn: 1, phase: 'attack', currentPlayer: 1, players }),
    );
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    try {
      const events = TestBed.inject(GameClient).lastEvents as ReturnType<
        typeof signal<GameEvent[]>
      >;
      (TestBed.inject(GameClient).seats as ReturnType<typeof signal<number[]>>).set([0]);
      events.set([
        {
          type: 'diceRolled',
          attackerId: 1,
          defenderId: 0,
          from: 'north-africa',
          to: 'brazil',
          attackerDice: [6, 4, 2],
          defenderDice: [5, 3],
          attackerLosses: 1,
          defenderLosses: 1,
        },
      ]);
      await fixture.whenStable();
      // Der nächste Angriff kommt, bevor das Ergebnis zu sehen war: erst die Würfel, dann der Dialog
      view.set(
        makeView({
          turn: 1,
          phase: 'awaitDefense',
          currentPlayer: 1,
          players,
          pendingAttack: { from: 'north-africa', to: 'brazil', attackerDice: 3, defenderId: 0 },
        }),
      );
      await fixture.whenStable();
      expect(element.querySelector('app-defense-dialog')).toBeNull();
      expect(element.querySelector('.scrim.watching')).not.toBeNull();

      vi.advanceTimersByTime(DEFENSE_HOLD_MS);
      await fixture.whenStable();
      const dialog = element.querySelector('app-defense-dialog')!;
      expect(dialog.textContent).toContain('Letzte Runde: 6-4-2 gegen 5-3');
      expect(element.querySelector('.scrim.watching')).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });

  it('opens a defense dialog at once after a roll on another land (Review #107)', async () => {
    const robo = { ...player(1, 'Robo'), kind: 'ai' as const };
    const players = [player(0, 'Anna'), robo];
    const { fixture, element, view } = await render(
      makeView({ turn: 1, phase: 'attack', currentPlayer: 1, players }),
    );
    (TestBed.inject(GameClient).seats as ReturnType<typeof signal<number[]>>).set([0]);
    (TestBed.inject(GameClient).lastEvents as ReturnType<typeof signal<GameEvent[]>>).set([
      {
        type: 'diceRolled',
        attackerId: 1,
        defenderId: 0,
        from: 'north-africa',
        to: 'brazil',
        attackerDice: [6],
        defenderDice: [5],
        attackerLosses: 0,
        defenderLosses: 1,
      },
    ]);
    await fixture.whenStable();
    view.set(
      makeView({
        turn: 1,
        phase: 'awaitDefense',
        currentPlayer: 1,
        players,
        pendingAttack: { from: 'central-america', to: 'venezuela', attackerDice: 2, defenderId: 0 },
      }),
    );
    await fixture.whenStable();
    expect(element.querySelector('app-defense-dialog')).not.toBeNull();
  });

  it('shows the own drawn card until confirmed, but not a redacted one', async () => {
    const { fixture, element } = await render(makeView({ turn: 1, phase: 'fortify' }));
    const page = fixture.componentInstance;
    const events = TestBed.inject(GameClient).lastEvents as ReturnType<typeof signal<GameEvent[]>>;
    page.confirmHandover();

    events.set([{ type: 'cardDrawnRedacted', playerId: 1 }]);
    await fixture.whenStable();
    expect(page.drawnCard()).toBeNull();

    events.set([{ type: 'cardDrawn', playerId: 0, cardId: 'brazil' }]);
    await fixture.whenStable();
    const dialog = element.querySelector('[aria-labelledby="drawn-card-title"]')!;
    expect(dialog.textContent).toContain('Brasilien');
    expect(page.blocked()).toBe(true);

    expect(document.activeElement).toBe(dialog.querySelector('button'));
    (dialog.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(element.querySelector('[aria-labelledby="drawn-card-title"]')).toBeNull();
  });

  it('shows the result as a dialog that can be hidden to look at the map (Schritt 10.5)', async () => {
    const { fixture, element } = await render(makeView({ turn: 9, phase: 'gameOver', winner: 0 }));
    const dialog = () => element.querySelector('section.gameover[role="dialog"]');
    expect(dialog()?.textContent).toContain('gewinnt die Partie!');
    expect(element.querySelector('.neatline')?.hasAttribute('inert')).toBe(true);

    [...element.querySelectorAll('button')]
      .find((b) => b.textContent?.trim() === 'Karte ansehen')!
      .click();
    await fixture.whenStable();
    expect(dialog()).toBeNull();
    expect(element.querySelector('.neatline')?.hasAttribute('inert')).toBe(false);

    await new Promise((r) => setTimeout(r));
    expect(document.activeElement?.textContent?.trim()).toBe('Ergebnis zeigen'); // Fokus nicht verloren

    [...element.querySelectorAll('button')]
      .find((b) => b.textContent?.trim() === 'Ergebnis zeigen')!
      .click();
    await fixture.whenStable();
    expect(dialog()).not.toBeNull();

    // Escape blendet wie „Karte ansehen“ aus
    dialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();
    expect(dialog()).toBeNull();
  });

  it('says when the AI plays the turn of an absent player (F-55)', async () => {
    const { fixture, element } = await render(makeView({ turn: 3, currentPlayer: 1 }));
    const client = TestBed.inject(GameClient) as unknown as {
      substituted: ReturnType<
        typeof signal<{
          gameId: string;
          version: number;
          seat: number;
          turn: number;
          active: boolean;
        } | null>
      >;
    };
    fixture.componentInstance.confirmHandover();
    client.substituted.set({ gameId: 'g', version: 1, seat: 1, turn: 3, active: true });
    await fixture.whenStable();
    const note = element.querySelector('.substituted');
    expect(note?.getAttribute('role')).toBe('status');
    expect(note?.textContent).toContain('ist nicht verbunden. Die KI spielt diesen Zug.');
  });

  it('offers a reconnect button while retrying and reports a game that is gone (F-53)', async () => {
    const { fixture, element } = await render(makeView({ turn: 3, currentPlayer: 1 }));
    const client = TestBed.inject(GameClient) as unknown as {
      retrying: ReturnType<typeof signal<boolean>>;
      lost: ReturnType<typeof signal<string | null>>;
    };
    expect(element.querySelector('.connection button')).toBeNull();
    client.retrying.set(true);
    await fixture.whenStable();
    expect(element.querySelector('.connection button')?.textContent).toContain(
      'Jetzt neu verbinden',
    );

    client.lost.set('session.unknownGame');
    await fixture.whenStable();
    expect(element.textContent).toContain('Die Partie ist auf dem Server nicht mehr vorhanden.');
  });
});
