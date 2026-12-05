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

  it('splits a larger initial placement step across lands (GR-G-05)', async () => {
    const view = makeView({ turn: 0, phase: 'initialPlacement', placementQuota: 3 });
    const { actions, click, element } = await render(view, { source: 'brazil', target: null });

    expect(element.querySelector('output')?.textContent).toBe('3');
    await click('Eine weniger');
    await click('Hier setzen');
    expect(actions).toEqual([{ type: 'placeArmies', territoryId: 'brazil', count: 2 }]);
  });

  it('shows no stepper for a single unit in the initial placement', async () => {
    const view = makeView({ turn: 0, phase: 'initialPlacement', placementQuota: 1 });
    const { element } = await render(view, { source: 'brazil', target: null });
    expect(element.querySelector('.stepper')).toBeNull();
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

  it('opens the battle view once source and target are chosen, and can end the attack', async () => {
    const view = makeView({ phase: 'attack' }, { brazil: 3 });
    const { actions, click, element, fixture } = await render(view, {
      source: 'brazil',
      target: 'north-africa',
    });
    let opened = 0;
    fixture.componentInstance.openBattle.subscribe(() => opened++);

    expect(element.textContent).toContain('greift');
    await click('Kampf beginnen');
    await click('Angriff beenden');

    expect(opened).toBe(1);
    expect(actions).toEqual([{ type: 'endAttack' }]);
  });

  it('points to the battle view while occupying', async () => {
    const view = makeView({
      phase: 'occupy',
      occupation: { from: 'brazil', to: 'north-africa', minArmies: 2, maxArmies: 4 },
    });
    const { element } = await render(view, { source: null, target: null });
    expect(element.textContent).toContain('Nachrücken in der Kampfansicht');
    expect(element.querySelectorAll('button').length).toBe(0);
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

  it('announces the card draw after a conquest', async () => {
    const view = makeView({ phase: 'fortify', conqueredThisTurn: true }, { argentina: 6 });
    const { actions, click } = await render(view, { source: 'argentina', target: 'venezuela' });

    await click('Bewegen, Zug beenden und Karte ziehen');
    await click('Zug beenden und Karte ziehen');

    expect(actions.map((a) => a.type)).toEqual(['fortify', 'endTurn']);
  });

  it('blocks placing while 5 or more cards are held', async () => {
    const [i1, i2, i3, i4] = cardsWith('infantry');
    const [c1] = cardsWith('cavalry');
    const view = makeView({ phase: 'reinforce', hand: [i1, i2, c1, i3, i4] });
    const { element, button } = await render(view, { source: 'brazil', target: null });

    expect(element.textContent).toContain('musst zuerst tauschen');
    expect(button('Setzen')).toBeUndefined();

    // Die Hand steht in der linken Leiste: Knopf führt den Fokus dorthin (Review #44)
    const title = document.createElement('h2');
    title.id = 'hand-title';
    title.tabIndex = -1;
    document.body.append(title);
    button('Zu den Karten').click();
    expect(document.activeElement).toBe(title);
    title.remove();
  });
});
