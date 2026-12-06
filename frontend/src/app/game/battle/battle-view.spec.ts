import { TestBed } from '@angular/core/testing';
import { PlayerView } from '../../core/protocol';
import { data, makeView } from '../../../testing/map-fixture';
import { BattleRoll, BattleView, DICE_3D, ROLL_MS, pairOutcomes } from './battle-view';
import type { DieSpec } from './dice-3d';

describe('pairOutcomes', () => {
  it('lets the defender win ties and leaves unpaired dice unrated (GR-A-04)', () => {
    expect(
      pairOutcomes({ attacker: [6, 4, 2], defender: [5, 4], attackerLosses: 1, defenderLosses: 1 }),
    ).toEqual({ attacker: ['win', 'lose', 'idle'], defender: ['lose', 'win'] });
  });
});

describe('BattleView', () => {
  async function render(
    view: PlayerView,
    roll: BattleRoll | null = null,
    providers: unknown[] = [],
  ) {
    await TestBed.configureTestingModule({
      imports: [BattleView],
      providers: providers as never[],
    }).compileComponents();
    const fixture = TestBed.createComponent(BattleView);
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('from', 'brazil');
    fixture.componentRef.setInput('to', 'north-africa');
    fixture.componentRef.setInput('roll', roll);
    const out: unknown[] = [];
    fixture.componentInstance.attack.subscribe((d) => out.push(['attack', d]));
    fixture.componentInstance.retreat.subscribe(() => out.push(['retreat']));
    fixture.componentInstance.occupy.subscribe((n) => out.push(['occupy', n]));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const button = (name: string | RegExp) =>
      [...element.querySelectorAll('button')].find((b) => {
        const label = b.getAttribute('aria-label') ?? b.textContent?.trim() ?? '';
        return typeof name === 'string' ? label === name : name.test(label);
      })!;
    return { fixture, element, out, button };
  }

  it('is a labelled modal dialog with both sides', async () => {
    const { element } = await render(makeView({ phase: 'attack' }, { brazil: 5 }));
    const dialog = element.querySelector('[role="dialog"]')!;
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(element.querySelector('#battle-title')?.textContent).toContain('Brasilien gegen');
    expect(element.querySelector('.side.attacker .side-armies')?.textContent).toContain('5');
    expect(element.querySelector('.side.defender .side-role')?.textContent).toBe('Verteidigung');
  });

  it('rolls with at most the dice the source allows', async () => {
    const { button, fixture, out } = await render(makeView({ phase: 'attack' }, { brazil: 3 }));
    expect(fixture.componentInstance.dice()).toBe(2);
    expect(button('Ein Würfel mehr').disabled).toBe(true);
    button('Ein Würfel weniger').click();
    await fixture.whenStable();
    button('Würfeln').click();
    expect(out).toEqual([['attack', 1]]);
  });

  it('shows the result with rated dice after the minimum roll time', async () => {
    const { fixture, element, button } = await render(makeView({ phase: 'attack' }, { brazil: 5 }));
    vi.useFakeTimers();
    try {
      button('Würfeln').click();
      fixture.componentRef.setInput('busy', true);
      await vi.advanceTimersByTimeAsync(10);
      expect(element.textContent).toContain('Die Würfel rollen');

      fixture.componentRef.setInput('roll', {
        attacker: [6, 3, 1],
        defender: [4, 3],
        attackerLosses: 1,
        defenderLosses: 1,
      });
      fixture.componentRef.setInput('busy', false);
      await vi.advanceTimersByTimeAsync(ROLL_MS);
      await fixture.whenStable();
      expect(element.textContent).toContain('Verluste: Angriff 1, Verteidigung 1');
      const states = [...element.querySelectorAll('.attacker .die')].map((d) => d.className);
      expect(states).toEqual(['die win', 'die lose', 'die idle']);
      expect(element.querySelector('.attacker .die')?.getAttribute('aria-label')).toBe('6');
      expect(button('Noch einmal würfeln')).toBeDefined();
    } finally {
      vi.useRealTimers();
    }
  });

  it('rolls the server values as 3D dice and reveals the conquest only afterwards (F-66)', async () => {
    let played: readonly DieSpec[] = [];
    let land: () => void = () => undefined;
    const dice3d = {
      play: (dice: readonly DieSpec[]) => {
        played = dice;
        return new Promise<void>((resolve) => (land = resolve));
      },
      stop: () => land(),
      dispose: () => undefined,
    };
    const { fixture, element, button } = await render(
      makeView({ phase: 'attack' }, { brazil: 5 }),
      null,
      [{ provide: DICE_3D, useValue: async () => dice3d }],
    );
    button('Würfeln').click();
    fixture.componentRef.setInput('view', {
      ...makeView({ phase: 'attack' }, { brazil: 5 }),
      phase: 'occupy',
      occupation: { from: 'brazil', to: 'north-africa', minArmies: 3, maxArmies: 4 },
    });
    fixture.componentRef.setInput('roll', {
      attacker: [6, 3, 1],
      defender: [2],
      attackerLosses: 0,
      defenderLosses: 1,
    });
    await fixture.whenStable();

    expect(played.map((d) => [d.value, d.from])).toEqual([
      [6, 'left'],
      [3, 'left'],
      [1, 'left'],
      [2, 'right'],
    ]);
    expect(element.querySelector('.battle')?.classList).toContain('rolling3d');
    expect(element.textContent).toContain('Die Würfel rollen');
    expect(element.textContent).not.toContain('ist erobert');

    land();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
    expect(element.querySelector('.battle')?.classList).not.toContain('rolling3d');
    expect(element.textContent).toContain('ist erobert');
  });

  it('rolls every new roll as 3D dice without controls while watching (E-53)', async () => {
    const played: number[][] = [];
    let land: () => void = () => undefined;
    const dice3d = {
      play: (dice: readonly DieSpec[]) => {
        played.push(dice.map((d) => d.value));
        return new Promise<void>((resolve) => (land = resolve));
      },
      stop: () => land(),
      dispose: () => undefined,
    };
    const roll = (a: number): BattleRoll => ({
      attacker: [a],
      defender: [1],
      attackerLosses: 0,
      defenderLosses: 1,
    });
    await TestBed.configureTestingModule({
      imports: [BattleView],
      providers: [{ provide: DICE_3D, useValue: async () => dice3d }],
    }).compileComponents();
    const fixture = TestBed.createComponent(BattleView);
    fixture.componentRef.setInput('view', makeView({ phase: 'attack', currentPlayer: 1 }));
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('from', 'north-africa');
    fixture.componentRef.setInput('to', 'brazil');
    fixture.componentRef.setInput('watch', true);
    fixture.componentRef.setInput('defenderId', 0);
    fixture.componentRef.setInput('roll', roll(6));
    const closed: unknown[] = [];
    fixture.componentInstance.retreat.subscribe(() => closed.push(true));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(played).toEqual([[6, 1]]);
    expect(element.textContent).toContain('Die Würfel rollen');
    expect(element.querySelector('.stepper')).toBeNull();
    land();
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
    expect(element.textContent).toContain('Verluste: Angriff 0, Verteidigung 1');
    expect(element.textContent).not.toContain('ist erobert');

    // Das Ziel gehört jetzt dem Angreifer: Die Zuschauansicht meldet die Eroberung (Review #105)
    fixture.componentRef.setInput(
      'view',
      makeView({ phase: 'occupy', currentPlayer: 1 }, {}, { brazil: 1 }),
    );
    await fixture.whenStable();
    expect(element.querySelector('.conquered-text')?.textContent).toContain(
      'Brasilien ist erobert',
    );
    expect(element.querySelector('[role="status"]')?.textContent).toContain(
      'Brasilien ist erobert',
    );

    fixture.componentRef.setInput('roll', roll(4));
    await fixture.whenStable();
    expect(played).toEqual([
      [6, 1],
      [4, 1],
    ]);

    element
      .querySelector('.battle')!
      .dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(closed).toEqual([true]);
  });

  it('falls back to the result when the 3D dice fail and stops them on skip (F-66)', async () => {
    let stopped = 0;
    let fail = true;
    const dice3d = {
      play: () =>
        fail ? Promise.reject(new Error('kein Kontext')) : new Promise<void>(() => undefined),
      stop: () => stopped++,
      dispose: () => undefined,
    };
    const view = makeView({ phase: 'attack' }, { brazil: 5 });
    const { fixture, element, button } = await render(view, null, [
      { provide: DICE_3D, useValue: async () => dice3d },
    ]);
    const roll = (a: number): BattleRoll => ({
      attacker: [a],
      defender: [1],
      attackerLosses: 0,
      defenderLosses: 1,
    });
    const settle = async () => {
      await new Promise((resolve) => setTimeout(resolve));
      await fixture.whenStable();
    };

    button('Würfeln').click();
    fixture.componentRef.setInput('roll', roll(6));
    await settle();
    expect(element.querySelector('.battle')?.classList).not.toContain('rolling3d');
    expect(element.textContent).toContain('Verluste: Angriff 0, Verteidigung 1');

    fail = false;
    button('Noch einmal würfeln').click();
    fixture.componentRef.setInput('busy', true);
    await settle();
    fixture.componentRef.setInput('roll', roll(5));
    await settle();
    fixture.componentRef.setInput('busy', false); // Antwort kommt nach dem Wurf: kein 2D-Timer
    vi.useFakeTimers();
    try {
      await vi.advanceTimersByTimeAsync(ROLL_MS * 2);
    } finally {
      vi.useRealTimers();
    }
    await settle();
    expect(element.querySelector('.battle')?.classList).toContain('rolling3d');
    button('Überspringen').click();
    await settle();
    expect(stopped).toBe(1);
    expect(element.querySelector('.battle')?.classList).not.toContain('rolling3d');
    expect(element.querySelector('.attacker .die')?.getAttribute('aria-label')).toBe('5');
  });

  it('retreats with the button and with Escape', async () => {
    const { element, button, out } = await render(makeView({ phase: 'attack' }, { brazil: 5 }));
    button('Rückzug').click();
    element.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    expect(out).toEqual([['retreat'], ['retreat']]);
  });

  it('offers only closing when the source has a single army left', async () => {
    const { element, button } = await render(makeView({ phase: 'attack' }, { brazil: 1 }));
    expect(element.textContent).toContain('kann nicht weiter angreifen');
    expect(button('Schließen')).toBeDefined();
    expect(button(/würfeln/i)).toBeUndefined();
  });

  it('occupies with the slider value and cannot be dismissed with Escape', async () => {
    const view = makeView({
      phase: 'occupy',
      occupation: { from: 'brazil', to: 'north-africa', minArmies: 2, maxArmies: 4 },
    });
    const { element, button, out, fixture } = await render(view);
    expect(element.textContent).toContain('ist erobert');
    const range = element.querySelector<HTMLInputElement>('input[type="range"]')!;
    expect([range.min, range.max, range.value]).toEqual(['2', '4', '4']);
    range.value = '3';
    range.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    element.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    button('Nachrücken').click();
    expect(out).toEqual([['occupy', 3]]);
  });

  it('skips the roll with a button and shows neutral dice while rolling', async () => {
    const { fixture, element, button } = await render(makeView({ phase: 'attack' }, { brazil: 5 }));
    button('Würfeln').click();
    await fixture.whenStable();
    expect(
      [...element.querySelectorAll('.attacker .die')].every((d) => d.classList.contains('rolling')),
    ).toBe(true);
    expect(element.querySelector('.die.rolling')?.getAttribute('aria-label')).toBe('Würfel');
    button('Überspringen').click();
    await fixture.whenStable();
    expect(element.querySelector('.die.rolling')).toBeNull();
  });

  it('has no roll phase under reduced motion', async () => {
    const original = globalThis.matchMedia;
    globalThis.matchMedia = ((q: string) => ({
      matches: q.includes('reduce'),
    })) as typeof matchMedia;
    try {
      const { fixture, element, button } = await render(
        makeView({ phase: 'attack' }, { brazil: 5 }),
      );
      button('Würfeln').click();
      await fixture.whenStable();
      expect(element.textContent).not.toContain('Die Würfel rollen');
    } finally {
      globalThis.matchMedia = original;
    }
  });

  it('shows a rejected action inside the dialog', async () => {
    const { fixture, element } = await render(makeView({ phase: 'attack' }, { brazil: 5 }));
    fixture.componentRef.setInput('error', 'Zu wenige Einheiten.');
    await fixture.whenStable();
    expect(element.querySelector('[role="dialog"] [role="alert"]')?.textContent).toContain(
      'Zu wenige Einheiten.',
    );
  });

  it('keeps a lower dice choice and only clamps it when the source shrinks', async () => {
    const { fixture, button } = await render(makeView({ phase: 'attack' }, { brazil: 5 }));
    button('Ein Würfel weniger').click();
    await fixture.whenStable();
    expect(fixture.componentInstance.dice()).toBe(2);
    fixture.componentRef.setInput('view', makeView({ phase: 'attack' }, { brazil: 4 }));
    await fixture.whenStable();
    expect(fixture.componentInstance.dice()).toBe(2);
    fixture.componentRef.setInput('view', makeView({ phase: 'attack' }, { brazil: 2 }));
    await fixture.whenStable();
    expect(fixture.componentInstance.dice()).toBe(1);
  });
});
