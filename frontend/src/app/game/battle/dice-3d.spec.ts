import { Quaternion } from 'three';
import { normalOf, relabel, simulate, topValue } from './dice-3d';

/** Fester Zufall (mulberry32), damit jeder Testlauf dieselben Würfe simuliert. */
function seeded(seed: number): () => number {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

describe('3D-Würfel (F-66)', () => {
  it('reads the value on top and opposite faces sum to 7', () => {
    expect(topValue(new Quaternion())).toBe(2);
    for (let v = 1; v <= 6; v++) {
      expect(
        normalOf(v)
          .add(normalOf(7 - v))
          .length(),
      ).toBe(0);
    }
  });

  it('relabels every landed face to every server value', () => {
    for (let landed = 1; landed <= 6; landed++) {
      for (let value = 1; value <= 6; value++) {
        expect(
          normalOf(value).applyQuaternion(relabel(value, landed)).distanceTo(normalOf(landed)),
        ).toBeLessThan(1e-9);
      }
    }
  });

  it('lands every simulated die and shows the server value on top', () => {
    const dice = [
      { from: 'left' as const },
      { from: 'left' as const },
      { from: 'left' as const },
      { from: 'right' as const },
      { from: 'right' as const },
    ];
    const values = [6, 3, 1, 5, 2];
    const frames = simulate(dice, 5, 3.5, seeded(42));

    frames.forEach((f, i) => {
      const [x, y, z, w] = f[f.length - 1].q;
      const body = new Quaternion(x, y, z, w);
      const shown = body.clone().multiply(relabel(values[i], topValue(body)));
      expect(topValue(shown)).toBe(values[i]);
      // in der Schachtel geblieben und auf dem Boden
      const [px, py, pz] = f[f.length - 1].p;
      expect(Math.abs(px)).toBeLessThan(5);
      expect(Math.abs(pz)).toBeLessThan(3.5);
      expect(py).toBeLessThan(1);
    });
  });
});
