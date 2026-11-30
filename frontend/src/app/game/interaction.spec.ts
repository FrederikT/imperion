import { cardsWith, data, makeView } from '../../testing/map-fixture';
import {
  connectedOwn,
  highlightTargets,
  isValidSet,
  maxAttackDice,
  maxMove,
  select,
  tradeAction,
} from './interaction';

const none = { source: null, target: null };
const southAmerica = ['argentina', 'brazil', 'peru', 'venezuela'];

describe('interaction', () => {
  it('highlights own territories while placing', () => {
    for (const phase of ['initialPlacement', 'reinforce', 'forcedTrade'] as const) {
      expect(highlightTargets(makeView({ phase }), data, none).sort()).toEqual(southAmerica);
    }
  });

  it('highlights attack sources with 2+ armies and a foreign neighbor, then foreign neighbors', () => {
    const view = makeView({ phase: 'attack' }, { venezuela: 1 });
    // Argentinien und Peru haben nur eigene Nachbarn, Venezuela hat nur 1 Einheit
    expect(highlightTargets(view, data, none)).toEqual(['brazil']);
    expect(highlightTargets(view, data, { source: 'brazil', target: null })).toEqual([
      'north-africa',
    ]);
  });

  it('highlights fortify sources with 2+ armies, then own connected territories', () => {
    const view = makeView({ phase: 'fortify' }, { peru: 1 });
    expect(highlightTargets(view, data, none).sort()).toEqual(['argentina', 'brazil', 'venezuela']);
    expect(highlightTargets(view, data, { source: 'argentina', target: null })).toEqual([
      'brazil',
      'peru',
      'venezuela',
    ]);
  });

  it('highlights only own neighbors with the neighbor fortify rules (E-3)', () => {
    for (const fortify of ['adjacentOnce', 'unlimited'] as const) {
      const base = makeView({ phase: 'fortify' });
      const view = { ...base, rules: { ...base.rules, fortify } };
      // Argentinien grenzt an Brasilien und Peru, nicht an Venezuela
      expect(highlightTargets(view, data, { source: 'argentina', target: null })).toEqual([
        'brazil',
        'peru',
      ]);
    }
  });

  it('follows only chains of own territories', () => {
    // Brasilien fremd: Argentinien erreicht Venezuela noch über Peru, aber nicht Brasilien
    const view = makeView({ phase: 'fortify' }, {}, { brazil: 1 });
    expect(connectedOwn(view, data, 'argentina')).toEqual(['peru', 'venezuela']);
    expect(connectedOwn(makeView(), data, 'alaska')).not.toContain('brazil');
  });

  it('highlights nothing in other phases', () => {
    expect(highlightTargets(makeView({ phase: 'occupy' }), data, none)).toEqual([]);
    expect(highlightTargets(makeView({ phase: 'gameOver' }), data, none)).toEqual([]);
  });

  it('selects source, then target, and clears on a second click on the source', () => {
    const view = makeView({ phase: 'attack' });
    let s = select(view, data, none, 'brazil');
    expect(s).toEqual({ source: 'brazil', target: null });
    s = select(view, data, s, 'north-africa');
    expect(s).toEqual({ source: 'brazil', target: 'north-africa' });
    // Klick auf ein nicht markiertes fremdes Land ändert nichts
    expect(select(view, data, s, 'japan')).toEqual(s);
    // Klick auf eine andere gültige Quelle wechselt die Quelle
    expect(select(view, data, s, 'venezuela')).toEqual({ source: 'venezuela', target: null });
    expect(select(view, data, s, 'brazil')).toEqual(none);
  });

  it('selects only own territories while placing', () => {
    const view = makeView({ phase: 'reinforce' });
    expect(select(view, data, none, 'peru')).toEqual({ source: 'peru', target: null });
    expect(select(view, data, none, 'alaska')).toEqual(none);
  });

  it('limits dice and moves by the armies on the source', () => {
    const view = makeView({}, { brazil: 5, peru: 2 });
    expect(maxAttackDice(view, 'brazil')).toBe(3);
    expect(maxAttackDice(view, 'peru')).toBe(1);
    expect(maxMove(view, 'brazil')).toBe(4);
    expect(maxMove(view, 'peru')).toBe(1);
  });

  it('accepts three equal or three different symbols only', () => {
    const [i1, i2, i3] = cardsWith('infantry');
    const [c1, c2] = cardsWith('cavalry');
    const [a1] = cardsWith('artillery');
    expect(isValidSet(data, [i1, i2, i3])).toBe(true);
    expect(isValidSet(data, [i1, c1, a1])).toBe(true);
    expect(isValidSet(data, [i1, i2, c1])).toBe(false);
    expect(isValidSet(data, [c1, c2])).toBe(false);
    expect(tradeAction([i1, c1, a1])).toEqual({
      type: 'tradeCards',
      card1: i1,
      card2: c1,
      card3: a1,
    });
  });
});
