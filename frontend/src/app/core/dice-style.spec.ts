import { diceLook, diceStyle } from './dice-style';
import { onColor, playerColor } from './theme';

describe('Würfelstil (F-67)', () => {
  it('defaults to player colour and the seat pattern of the map', () => {
    expect(diceLook(null, 0, 2)).toEqual({
      pattern: 'solid',
      face: playerColor(2).toLowerCase(),
      pip: onColor(playerColor(2).toLowerCase()),
    });
    expect(diceLook(undefined, 1, 4).pattern).toBe('stripes');
    expect(diceLook(null, 5, 1).pattern).toBe('wave');
  });

  it('follows the chosen map pattern of the seat (E-44)', () => {
    expect(diceLook(null, 0, 2, 'grid').pattern).toBe('grid');
    expect(diceLook(null, 1, 2, 'none').pattern).toBe('solid');
    expect(diceLook(null, 1, 2, 'zebra').pattern).toBe('stripes');
    expect(diceLook(diceStyle('metal', '#2e6fb0'), 1, 2, 'grid').pattern).toBe('metal');
  });

  it('uses a stored style and falls back on invalid input', () => {
    expect(diceLook(diceStyle('marble', '#2e6fb0'), 0, 1)).toMatchObject({
      pattern: 'marble',
      face: '#2e6fb0',
    });
    expect(diceLook('glitter #2e6fb0', 2, 1).pattern).toBe('dots');
    expect(diceLook('solid red', 0, 3).face).toBe(playerColor(3).toLowerCase());
  });
});
