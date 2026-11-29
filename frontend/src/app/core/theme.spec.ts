import { NEUTRAL_HEX, SEEKARTE_COLORS, contrast, onColor, playerColor } from './theme';

describe('theme', () => {
  it('ordnet jeder der sechs Farb-IDs einen eigenen Wert zu', () => {
    const values = [1, 2, 3, 4, 5, 6].map((id) => playerColor(id));
    expect(new Set(values).size).toBe(6);
    expect(values).not.toContain(NEUTRAL_HEX);
  });

  it('zeigt unbekannte IDs und die Neutralen grau', () => {
    expect(playerColor(0)).toBe(NEUTRAL_HEX);
    expect(playerColor(99)).toBe(NEUTRAL_HEX);
    expect(playerColor(undefined)).toBe(NEUTRAL_HEX);
  });

  it('wählt dunkle Schrift auf hellen und helle Schrift auf dunklen Farben', () => {
    expect(onColor(SEEKARTE_COLORS[1])).toBe('#172B3A'); // gelb
    expect(onColor(SEEKARTE_COLORS[5])).toBe('#FFFFFF'); // schwarz
    expect(onColor(SEEKARTE_COLORS[4])).toBe('#FFFFFF'); // blau
    expect(onColor('#FFFFFF')).toBe('#172B3A');
  });

  it('erreicht auf jeder Spielerfarbe und auf Neutral-Grau mindestens 4,5:1 (Review #41)', () => {
    for (const hex of [...Object.values(SEEKARTE_COLORS), NEUTRAL_HEX]) {
      expect(contrast(onColor(hex), hex)).toBeGreaterThanOrEqual(4.5);
    }
  });

  it('rechnet den Kontrast nach WCAG', () => {
    expect(contrast('#FFFFFF', '#000000')).toBeCloseTo(21, 5);
    expect(contrast('#777777', '#777777')).toBe(1);
  });
});
