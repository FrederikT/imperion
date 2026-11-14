import { cardsWith, data } from '../../testing/map-fixture';
import { cardLabel, describeEvent } from './event-text';
import { isValidSet } from './interaction';
import { missionText } from './missions';

describe('missionText', () => {
  it('describes continent missions with and without a free choice', () => {
    expect(missionText(data, { missionId: 1, fallback: false })).toBe(
      'Erobere Europa und Australien sowie einen weiteren Kontinent deiner Wahl.',
    );
    expect(missionText(data, { missionId: 4, fallback: false })).toBe('Erobere Asien und Afrika.');
  });

  it('describes territory missions', () => {
    expect(missionText(data, { missionId: 8, fallback: false })).toBe('Besitze 24 Länder.');
    expect(missionText(data, { missionId: 9, fallback: false })).toBe(
      'Besitze 18 Länder mit jeweils mindestens 2 Einheiten.',
    );
  });

  it('describes colour missions and their fallback', () => {
    expect(missionText(data, { missionId: 10, fallback: false })).toBe(
      'Besiege alle Armeen der Farbe Rot.',
    );
    expect(missionText(data, { missionId: 10, fallback: true })).toContain('Besitze 24 Länder.');
    expect(missionText(data, { missionId: 10, fallback: true })).toBe(
      'Ersatzauftrag: Besitze 24 Länder. (ursprünglich: Besiege alle Armeen der Farbe Rot.)',
    );
  });

  it('falls back to the id for unknown missions', () => {
    expect(missionText(data, { missionId: 99, fallback: false })).toBe('Mission 99');
  });
});

describe('jokers in the client', () => {
  const [i1, i2] = cardsWith('infantry');
  const [c1] = cardsWith('cavalry');

  it('names jokers and accepts every set containing one', () => {
    expect(cardLabel(data, 'joker-1')).toBe('Joker');
    expect(data.card('joker-2')).toBe('joker');
    expect(isValidSet(data, ['joker-1', i1, c1])).toBe(true);
    expect(isValidSet(data, ['joker-1', 'joker-2', i1])).toBe(true);
    expect(isValidSet(data, [i1, i2, c1])).toBe(false);
  });

  it('describes mission events', () => {
    expect(describeEvent({ type: 'missionsRevealed', missions: [] }, [], data)).toBe(
      'Alle Missionen sind aufgedeckt.',
    );
    expect(
      describeEvent(
        { type: 'missionChanged', playerId: 0, missionId: 10, fallback: true },
        [],
        data,
      ),
    ).toContain('Ersatzauftrag');
  });
});
