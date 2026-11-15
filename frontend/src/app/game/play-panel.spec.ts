import { TestBed } from '@angular/core/testing';
import { GameAction, PlayerView } from '../core/protocol';
import { cardsWith, data, makeView } from '../../testing/map-fixture';
import { Selection } from './interaction';
import { PlayPanel } from './play-panel';

describe('PlayPanel', () => {
  async function render(view: PlayerView, selection: Selection, canAct = true) {
    await TestBed.configureTestingModule({ imports: [PlayPanel] }).compileComponents();
    const fixture = TestBed.createComponent(PlayPanel);
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('selection', selection);
    fixture.componentRef.setInput('canAct', canAct);
    const actions: GameAction[] = [];
    fixture.componentInstance.act.subscribe((a) => actions.push(a));
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const button = (label: string) =>
      [...element.querySelectorAll('button')].find(
        (b) => b.textContent?.trim() === label || b.getAttribute('aria-label') === label,
      )!;
    const click = async (label: string) => {
      button(label).click();
      await fixture.whenStable();
    };
    return { fixture, element, actions, button, click };
  }

  it('tells the human that the AI is on the move and offers no actions', async () => {
    await TestBed.configureTestingModule({ imports: [PlayPanel] }).compileComponents();
    const fixture = TestBed.createComponent(PlayPanel);
    fixture.componentRef.setInput('view', makeView({ currentPlayer: 1 }));
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('selection', { source: null, target: null });
    fixture.componentRef.setInput('canAct', false);
    fixture.componentRef.setInput('aiToMove', true);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.textContent).toContain('Die KI ist am Zug');
    expect(element.querySelectorAll('button').length).toBe(0);
  });

  it('waits while another player is on the move', async () => {
    const { element } = await render(makeView(), { source: null, target: null }, false);
    expect(element.textContent).toContain('Warte auf den Zug eines anderen Spielers.');
    expect(element.querySelectorAll('button').length).toBe(0);
  });

  it('places the chosen count, bounded by the quota', async () => {
    const view = makeView({ phase: 'reinforce', placementQuota: 3 });
    const { actions, click, element } = await render(view, { source: 'brazil', target: null });

    expect(element.querySelector('output')?.textContent).toBe('3');
    await click('Eine mehr'); // bleibt bei 3
    await click('Eine weniger');
    await click('Setzen');

    expect(actions).toEqual([{ type: 'placeArmies', territoryId: 'brazil', count: 2 }]);
  });

  it('attacks with at most the dice the source allows and can end the attack', async () => {
    const view = makeView({ phase: 'attack' }, { brazil: 3 });
    const { actions, click, element } = await render(view, {
      source: 'brazil',
      target: 'north-africa',
    });

    expect(element.querySelector('output')?.textContent).toBe('2 Würfel');
    await click('Ein Würfel mehr'); // höchstens 2 bei 3 Einheiten
    await click('Angreifen');
    await click('Angriff beenden');

    expect(actions).toEqual([
      { type: 'attack', from: 'brazil', to: 'north-africa', dice: 2 },
      { type: 'endAttack' },
    ]);
  });

  it('occupies within the allowed range', async () => {
    const view = makeView({
      phase: 'occupy',
      occupation: { from: 'brazil', to: 'north-africa', minArmies: 2, maxArmies: 4 },
    });
    const { actions, click } = await render(view, { source: null, target: null });

    for (let i = 0; i < 5; i++) {
      await click('Eine weniger');
    }
    await click('Nachrücken');

    expect(actions).toEqual([{ type: 'occupy', armies: 2 }]);
  });

  it('fortifies or ends the turn', async () => {
    const view = makeView({ phase: 'fortify' }, { argentina: 6 });
    const { actions, click } = await render(view, { source: 'argentina', target: 'venezuela' });

    await click('Bewegen und Zug beenden');
    await click('Zug beenden');

    expect(actions).toEqual([
      { type: 'fortify', from: 'argentina', to: 'venezuela', armies: 5 },
      { type: 'endTurn' },
    ]);
  });

  it('explains fixed trade values and accepts sets with a joker', async () => {
    const [i1] = cardsWith('infantry');
    const [c1] = cardsWith('cavalry');
    const view = makeView({ phase: 'reinforce', hand: ['joker-1', i1, c1], nextTradeValue: null });
    const { actions, element, click, fixture } = await render(view, { source: null, target: null });

    expect(element.querySelector('legend')?.textContent).toContain('je nach Kombination');
    expect(element.textContent).toContain('Joker');
    for (const box of element.querySelectorAll<HTMLInputElement>('input[type="checkbox"]')) {
      box.click();
    }
    await fixture.whenStable();
    await click('Tauschen');

    expect(actions).toEqual([{ type: 'tradeCards', card1: 'joker-1', card2: i1, card3: c1 }]);
  });

  it('trades a valid set and blocks placing while 5 or more cards are held', async () => {
    const [i1, i2, i3, i4] = cardsWith('infantry');
    const [c1] = cardsWith('cavalry');
    const view = makeView({ phase: 'reinforce', hand: [i1, i2, c1, i3, i4] });
    const { actions, element, button, click, fixture } = await render(view, {
      source: 'brazil',
      target: null,
    });
    const boxes = [...element.querySelectorAll<HTMLInputElement>('input[type="checkbox"]')];

    expect(element.textContent).toContain('musst zuerst tauschen');
    expect(button('Setzen')).toBeUndefined();

    // Ungültiger Satz: Hinweis, Tauschen gesperrt
    boxes[0].click();
    boxes[1].click();
    boxes[2].click();
    await fixture.whenStable();
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Drei gleiche');
    expect(button('Tauschen').disabled).toBe(true);

    // Kavallerie abwählen, dritte Infanterie wählen
    boxes[2].click();
    boxes[3].click();
    await fixture.whenStable();
    await click('Tauschen');

    expect(actions).toEqual([{ type: 'tradeCards', card1: i1, card2: i2, card3: i3 }]);
  });
});
