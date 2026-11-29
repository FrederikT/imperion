import { TestBed } from '@angular/core/testing';
import { GameAction, PlayerView } from '../core/protocol';
import { cardsWith, data, makeView } from '../../testing/map-fixture';
import { HandPanel } from './hand-panel';

describe('HandPanel', () => {
  async function render(view: PlayerView, canAct = true) {
    await TestBed.configureTestingModule({ imports: [HandPanel] }).compileComponents();
    const fixture = TestBed.createComponent(HandPanel);
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('canAct', canAct);
    const actions: GameAction[] = [];
    fixture.componentInstance.act.subscribe((a) => actions.push(a));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const cards = () => [...element.querySelectorAll<HTMLButtonElement>('button.card')];
    const trade = () =>
      [...element.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Tauschen')!;
    return { fixture, element, actions, cards, trade };
  }

  it('shows nothing without cards', async () => {
    const { element } = await render(makeView({ hand: [] }));
    expect(element.querySelector('section')).toBeNull();
  });

  it('shows each card with land, type and a count in the title', async () => {
    const [i1] = cardsWith('infantry');
    const { element, cards } = await render(makeView({ hand: ['joker-1', i1] }));
    expect(element.querySelector('h2')?.textContent).toMatch(/Deine Karten \(2\)/);
    expect(cards().map((c) => c.querySelector('.card-type')?.textContent)).toEqual([
      'zählt als jedes Symbol',
      'Infanterie',
    ]);
    expect(cards()[0].dataset['symbol']).toBe('joker');
    expect(cards()[0].getAttribute('aria-pressed')).toBe('false');
  });

  it('explains fixed trade values and accepts sets with a joker', async () => {
    const [i1] = cardsWith('infantry');
    const [c1] = cardsWith('cavalry');
    const view = makeView({ phase: 'reinforce', hand: ['joker-1', i1, c1], nextTradeValue: null });
    const { actions, element, cards, trade, fixture } = await render(view);

    expect(element.textContent).toContain('je nach Kombination');
    for (const card of cards()) {
      card.click();
    }
    await fixture.whenStable();
    expect(cards().every((c) => c.getAttribute('aria-pressed') === 'true')).toBe(true);
    trade().click();
    await fixture.whenStable();

    expect(actions).toEqual([{ type: 'tradeCards', card1: 'joker-1', card2: i1, card3: c1 }]);
  });

  it('flags an invalid set and trades a valid one', async () => {
    const [i1, i2, i3, i4] = cardsWith('infantry');
    const [c1] = cardsWith('cavalry');
    const view = makeView({ phase: 'reinforce', hand: [i1, i2, c1, i3, i4] });
    const { actions, element, cards, trade, fixture } = await render(view);

    // Ungültiger Satz: Hinweis, Tauschen gesperrt
    cards()[0].click();
    cards()[1].click();
    cards()[2].click();
    await fixture.whenStable();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Drei gleiche');
    expect(trade().disabled).toBe(true);

    // Kavallerie abwählen, dritte Infanterie wählen
    cards()[2].click();
    cards()[3].click();
    await fixture.whenStable();
    trade().click();
    await fixture.whenStable();

    expect(actions).toEqual([{ type: 'tradeCards', card1: i1, card2: i2, card3: i3 }]);
  });

  it('shows the hand but offers no trade while another seat acts', async () => {
    const [i1] = cardsWith('infantry');
    const { cards, trade } = await render(makeView({ phase: 'reinforce', hand: [i1] }), false);
    expect(cards()[0].disabled).toBe(true);
    expect(trade()).toBeUndefined();
  });
});
