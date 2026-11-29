import { arrowPath, effectsFromEvents } from './map-effects';

describe('effectsFromEvents', () => {
  it('zeigt Setzen und Tauschbonus als Zuwachs', () => {
    const { effects } = effectsFromEvents(
      [
        { type: 'armiesPlaced', territoryId: 'peru', count: 3 },
        { type: 'tradeBonusPlaced', territoryId: 'brazil', armies: 2 },
      ],
      null,
    );
    expect(effects).toEqual([
      { territoryId: 'peru', delta: 3, hit: false, conquered: false },
      { territoryId: 'brazil', delta: 2, hit: false, conquered: false },
    ]);
  });

  it('zeigt Verluste beider Seiten als Treffer, ohne Verlust keinen Effekt', () => {
    const { effects } = effectsFromEvents(
      [{ type: 'diceRolled', from: 'peru', to: 'brazil', attackerLosses: 0, defenderLosses: 2 }],
      null,
    );
    expect(effects).toEqual([{ territoryId: 'brazil', delta: -2, hit: true, conquered: false }]);
  });

  it('rechnet beim Nachrücken nur den Teil über der Mindestzahl (ArmiesMoved trägt die Gesamtzahl)', () => {
    const conquest = effectsFromEvents(
      [{ type: 'territoryConquered', from: 'peru', to: 'brazil', minArmies: 3, maxArmies: 7 }],
      null,
    );
    expect(conquest.effects).toEqual([
      { territoryId: 'brazil', delta: 3, hit: false, conquered: true },
      { territoryId: 'peru', delta: -3, hit: false, conquered: false },
    ]);
    // Nachrücken kommt in einer späteren Nachricht: insgesamt 5 im eroberten Land, also 2 zusätzlich
    const occupy = effectsFromEvents(
      [{ type: 'armiesMoved', from: 'peru', to: 'brazil', totalArmies: 5 }],
      conquest.pending,
    );
    expect(occupy.effects).toEqual([
      { territoryId: 'brazil', delta: 2, hit: false, conquered: false },
      { territoryId: 'peru', delta: -2, hit: false, conquered: false },
    ]);
    expect(occupy.pending).toBeNull();
  });

  it('zeigt beim Nachrücken der Mindestzahl keine weitere Zahl', () => {
    const { pending } = effectsFromEvents(
      [{ type: 'territoryConquered', from: 'peru', to: 'brazil', minArmies: 3, maxArmies: 3 }],
      null,
    );
    const { effects } = effectsFromEvents(
      [{ type: 'armiesMoved', from: 'peru', to: 'brazil', totalArmies: 3 }],
      pending,
    );
    expect(effects).toEqual([]);
  });

  it('nimmt bei der Truppenbewegung die bewegte Anzahl', () => {
    const { effects } = effectsFromEvents(
      [{ type: 'armiesMoved', from: 'peru', to: 'venezuela', totalArmies: 4 }],
      { from: 'peru', to: 'brazil', minArmies: 3 },
    );
    expect(effects.map((e) => [e.territoryId, e.delta])).toEqual([
      ['venezuela', 4],
      ['peru', -4],
    ]);
  });

  it('vergisst eine offene Eroberung beim Zugwechsel und ignoriert andere Ereignisse', () => {
    const { effects, pending } = effectsFromEvents(
      [{ type: 'turnEnded' }, { type: 'cardDrawnRedacted', playerId: 1 }],
      { from: 'peru', to: 'brazil', minArmies: 3 },
    );
    expect(effects).toEqual([]);
    expect(pending).toBeNull();
  });
});

describe('arrowPath', () => {
  it('beginnt außerhalb der Quellmarke und endet vor der Zielmarke', () => {
    expect(arrowPath([0, 0], [100, 0])).toBe('M28 0Q50 18 66 0');
  });
});
