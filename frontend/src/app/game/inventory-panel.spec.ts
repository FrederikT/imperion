import { cardsWith, data, makeView } from '../../testing/map-fixture';
import { inventoryOf } from './inventory-panel';
import { phaseSteps } from './phase-bar';

describe('inventoryOf', () => {
  it('counts continents of the seat on the move and marks complete ones (F-62)', () => {
    // Sitz 0 besitzt ganz Südamerika (makeView), sonst nichts
    const inv = inventoryOf(makeView({ phase: 'reinforce', placementQuota: 5 }), data, true)!;
    const sa = inv.continents.find((c) => c.id === 'south-america')!;
    expect(sa).toMatchObject({ have: 4, total: 4, bonus: 2, complete: true, share: 1 });
    expect(inv.continents.filter((c) => c.complete).map((c) => c.id)).toEqual(['south-america']);
    expect(inv.title).toBe('Dein Bestand');
    expect(inv.quota).toBe(5);
  });

  it('counts card symbols only for the acting device', () => {
    const [i1, i2] = cardsWith('infantry');
    const view = makeView({ phase: 'reinforce', hand: [i1, i2, 'joker-1'] });
    const mine = inventoryOf(view, data, true)!;
    expect(mine.cardCounts.map((c) => [c.symbol, c.n])).toEqual([
      ['infantry', 2],
      ['cavalry', 0],
      ['artillery', 0],
      ['joker', 1],
    ]);
    const other = inventoryOf(view, data, false)!;
    expect(other.cardCounts).toEqual([]);
    expect(other.quota).toBeNull();
    expect(other.title).toMatch(/^Bestand von /);
  });

  it('shows no quota outside placement and nothing after the game', () => {
    expect(inventoryOf(makeView({ phase: 'attack' }), data, true)!.quota).toBeNull();
    expect(inventoryOf(makeView({ phase: 'gameOver' }), data, true)).toBeNull();
  });
});

describe('phaseSteps', () => {
  it('maps occupy to attack and forced trade to reinforce', () => {
    expect(phaseSteps('occupy')!.map((s) => [s.label, s.current, s.done])).toEqual([
      ['Verstärken', false, true],
      ['Angreifen', true, false],
      ['Bewegen', false, false],
    ]);
    expect(phaseSteps('forcedTrade')!.find((s) => s.current)?.label).toBe('Verstärken');
  });

  it('has no steps during initial placement and after the game', () => {
    expect(phaseSteps('initialPlacement')).toBeNull();
    expect(phaseSteps('gameOver')).toBeNull();
  });
});
