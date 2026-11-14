import { parseSeed, validateSeats } from './setup-page';

describe('validateSeats', () => {
  const seat = (name: string, colorId: number) => ({ name, kind: 'human' as const, colorId });

  it('accepts two to six players with names and unique colors', () => {
    expect(validateSeats([seat('A', 1), seat('B', 2)])).toEqual([]);
    expect(validateSeats([1, 2, 3, 4, 5, 6].map((c) => seat(`P${c}`, c)))).toEqual([]);
  });

  it('rejects too few or too many players', () => {
    expect(validateSeats([seat('A', 1)])).toHaveLength(1);
    expect(
      validateSeats([1, 2, 3, 4, 5, 6, 1].map((c, i) => seat(`P${i}`, c))).length,
    ).toBeGreaterThan(0);
  });

  it('rejects empty or too long names (F-06)', () => {
    expect(validateSeats([seat('  ', 1), seat('B', 2)])[0]).toContain('Name fehlt');
    expect(validateSeats([seat('x'.repeat(16), 1), seat('B', 2)])[0]).toContain('15');
  });

  it('rejects duplicate colors (F-07)', () => {
    expect(validateSeats([seat('A', 3), seat('B', 3)])).toEqual([
      'Jede Farbe darf nur einmal vergeben werden.',
    ]);
  });
});

describe('parseSeed', () => {
  it('accepts plain non-negative integers only', () => {
    expect(parseSeed('42')).toBe(42);
    expect(parseSeed(null)).toBeUndefined();
    expect(parseSeed('')).toBeUndefined();
    expect(parseSeed('-1')).toBeUndefined();
    expect(parseSeed('1e3')).toBeUndefined();
    expect(parseSeed('1234567890123456')).toBeUndefined();
  });
});
