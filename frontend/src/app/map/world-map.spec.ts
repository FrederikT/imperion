import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { TestBed } from '@angular/core/testing';
import { ColorsJson, MapData, MapJson } from '../core/map-data';
import { PlayerSummary, TerritoryView } from '../core/protocol';
import {
  WorldMap,
  defaultPatternName,
  neighborInDirection,
  playerPattern,
  SEEKARTE_VIEWBOX,
  wrappedArrowPaths,
} from './world-map';
import { NEUTRAL_HEX } from '../core/theme';

/** Sucht `data/` vom Arbeitsverzeichnis aufwärts (Tests laufen aus `frontend/` oder dem Repo-Wurzelverzeichnis). */
function findDataDir(): string {
  let dir = process.cwd();
  for (let i = 0; i < 5; i++) {
    if (existsSync(join(dir, 'data', 'maps', 'classic', 'map.json'))) {
      return join(dir, 'data');
    }
    dir = dirname(dir);
  }
  throw new Error('data/ nicht gefunden');
}

const root = findDataDir();
const mapJson = JSON.parse(
  readFileSync(join(root, 'maps', 'classic', 'map.json'), 'utf-8'),
) as MapJson;
const colorsJson = JSON.parse(
  readFileSync(join(root, 'themes', 'classic', 'colors.json'), 'utf-8'),
) as ColorsJson;
const data = new MapData(mapJson, colorsJson);

const players: PlayerSummary[] = [
  {
    id: 0,
    name: 'Anna',
    kind: 'human',
    colorId: 1,
    eliminated: false,
    resigned: false,
    territories: 21,
    armies: 30,
    cards: 0,
    armiesToPlace: 0,
  },
  {
    id: 1,
    name: 'Ben',
    kind: 'human',
    colorId: 2,
    eliminated: false,
    resigned: false,
    territories: 21,
    armies: 30,
    cards: 0,
    armiesToPlace: 0,
  },
];
const territories: TerritoryView[] = mapJson.logic.territories.map((t, i) => ({
  id: t.id,
  owner: i % 2,
  armies: 1 + (i % 3),
}));
const labels = Object.fromEntries(
  Object.entries(mapJson.geometry.territories).map(([id, g]) => [id, g.labelPosition]),
) as Record<string, [number, number]>;

describe('playerPattern (E-44)', () => {
  it('uses the chosen pattern and otherwise the seat default', () => {
    expect(playerPattern(0, 'wave')).toBe('p-wave');
    expect(playerPattern(1, 'none')).toBe('p-none');
    expect(playerPattern(1, null)).toBe('p-stripes');
    expect(playerPattern(2, 'zebra')).toBe('p-dots');
    expect(defaultPatternName(1)).toBe('Streifen');
  });
});

describe('neighborInDirection', () => {
  it('finds plausible neighbors by direction', () => {
    expect(neighborInDirection('alaska', 'ArrowRight', data.neighbors.get('alaska')!, labels)).toBe(
      'northwest-territory',
    );
    expect(neighborInDirection('brazil', 'ArrowRight', data.neighbors.get('brazil')!, labels)).toBe(
      'north-africa',
    );
    // Venezuela liegt von Mittelamerika aus rechts (leicht unterhalb), die westlichen USA oben.
    const ca = data.neighbors.get('central-america')!;
    expect(neighborInDirection('central-america', 'ArrowRight', ca, labels)).toBe('venezuela');
    expect(neighborInDirection('central-america', 'ArrowUp', ca, labels)).toBe(
      'western-united-states',
    );
  });

  it('wraps across the map edge between Alaska and Kamchatka', () => {
    expect(neighborInDirection('alaska', 'ArrowLeft', data.neighbors.get('alaska')!, labels)).toBe(
      'kamchatka',
    );
    expect(
      neighborInDirection('kamchatka', 'ArrowRight', data.neighbors.get('kamchatka')!, labels),
    ).toBe('alaska');
  });

  it('returns null when no neighbor lies in that direction', () => {
    expect(
      neighborInDirection('argentina', 'ArrowDown', data.neighbors.get('argentina')!, labels),
    ).toBeNull();
  });

  it('only ever returns real neighbors', () => {
    for (const [id, neighbors] of data.neighbors) {
      for (const key of ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'] as const) {
        const next = neighborInDirection(id, key, neighbors, labels);
        if (next) {
          expect(data.areAdjacent(id, next)).toBe(true);
        }
      }
    }
  });
});

describe('WorldMap', () => {
  async function render(selected: string | null = null, targets: string[] = []) {
    await TestBed.configureTestingModule({ imports: [WorldMap] }).compileComponents();
    const fixture = TestBed.createComponent(WorldMap);
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('territories', territories);
    fixture.componentRef.setInput('players', players);
    fixture.componentRef.setInput('selected', selected);
    fixture.componentRef.setInput('targets', targets);
    await fixture.whenStable();
    return fixture;
  }

  it('renders 42 accessible territories with owner and armies', async () => {
    const fixture = await render();
    const element = fixture.nativeElement as HTMLElement;
    const nodes = element.querySelectorAll('[data-territory]');

    expect(nodes.length).toBe(42);
    expect(element.querySelector('[data-territory="alaska"]')?.getAttribute('aria-label')).toBe(
      'Alaska, Anna (gelb), 1 Einheit',
    );
    expect(element.querySelectorAll('.sea-route').length).toBe(24);
  });

  it('distinguishes players not only by color but by symbol and pattern', async () => {
    const fixture = await render();
    const element = fixture.nativeElement as HTMLElement;
    const symbols = new Set(
      [...element.querySelectorAll('.badge .symbol')].map((n) => n.textContent),
    );

    expect(symbols).toEqual(new Set(['●', '▲']));
    expect(element.querySelectorAll('.pattern').length).toBe(21); // Spieler 2 hat Streifen, Spieler 1 kein Muster
  });

  it('has exactly one tab stop and draws target and selection marks on top', async () => {
    const fixture = await render('brazil', ['peru', 'venezuela']);
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelectorAll('[tabindex="0"]').length).toBe(1);
    expect(element.querySelector('[tabindex="0"]')?.getAttribute('data-territory')).toBe('brazil');
    expect(element.querySelector('[data-territory="brazil"]')?.getAttribute('aria-pressed')).toBe(
      'true',
    );
    expect(element.querySelectorAll('.overlay .mark.target').length).toBe(2);
    expect(element.querySelectorAll('.overlay .mark.selected').length).toBe(1);
    expect(element.querySelectorAll('.target-ring').length).toBe(2);
    // Markierungsebene liegt direkt über der Ländergruppe (wird danach gezeichnet)
    expect(element.querySelector('.overlay')?.previousElementSibling?.classList).toContain('lands');
  });

  it('shows focus, selection and target simultaneously', async () => {
    const fixture = await render('brazil', ['peru']);
    const element = fixture.nativeElement as HTMLElement;
    document.body.appendChild(element);
    const peru = element.querySelector('[data-territory="peru"]') as SVGGElement;

    peru.focus();
    peru.dispatchEvent(new FocusEvent('focus'));
    await fixture.whenStable();

    expect(element.querySelectorAll('.overlay .mark.focus').length).toBe(1);
    expect(element.querySelectorAll('.overlay .mark.selected').length).toBe(1);
    expect(element.querySelectorAll('.overlay .mark.target').length).toBe(1);
    element.remove();
  });

  it('keeps the selection visible when focus is on the same territory', async () => {
    const fixture = await render('brazil', ['brazil']);
    const element = fixture.nativeElement as HTMLElement;
    document.body.appendChild(element);
    const brazil = element.querySelector('[data-territory="brazil"]') as SVGGElement;

    brazil.focus();
    brazil.dispatchEvent(new FocusEvent('focus'));
    await fixture.whenStable();

    // Reihenfolge: Fokus zuerst, danach Ziel und Auswahl; so verdeckt der Fokus nichts.
    const order = [...element.querySelectorAll('.overlay path')].map((p) =>
      p.getAttribute('class'),
    );
    expect(order).toEqual([
      'mark-outer focus',
      'mark-halo focus',
      'mark focus',
      'mark-halo target',
      'mark target',
      'mark-halo selected',
      'mark selected',
    ]);
    // Fokus breiter als jede andere Markierung, damit er als äußerer Rand sichtbar bleibt
    const width = (selector: string) =>
      parseFloat(getComputedStyle(element.querySelector(selector)!).strokeWidth);
    expect(width('.mark-halo.focus')).toBeGreaterThan(width('.mark-halo.selected'));
    expect(width('.mark-outer.focus')).toBeGreaterThan(width('.mark-halo.focus'));
    // Zusätzlich am Abzeichen: Fokus-, Ziel- und Auswahlring
    const badge =
      element.querySelectorAll('.badge')[
        mapJson.logic.territories.findIndex((t) => t.id === 'brazil')
      ];
    expect(badge.querySelector('.focus-ring')).not.toBeNull();
    expect(badge.querySelector('.target-ring')).not.toBeNull();
    expect(badge.querySelector('.selected-ring')).not.toBeNull();
    element.remove();
  });

  it('renders its pattern defs with the given prefix', async () => {
    const fixture = await render(null);
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('pattern#p-stripes')).not.toBeNull();
    expect(element.querySelectorAll('app-pattern-defs pattern').length).toBe(5);
  });

  it('activates on Enter, Space and click and moves real focus with arrow keys', async () => {
    const fixture = await render('alaska');
    const element = fixture.nativeElement as HTMLElement;
    document.body.appendChild(element);
    const map = fixture.componentInstance;
    const activated: string[] = [];
    map.activated.subscribe((id) => activated.push(id));
    const alaska = element.querySelector('[data-territory="alaska"]') as SVGGElement;

    alaska.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    alaska.dispatchEvent(new KeyboardEvent('keydown', { key: ' ' }));
    alaska.dispatchEvent(new MouseEvent('click'));
    alaska.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight' }));
    await fixture.whenStable();

    expect(activated).toEqual(['alaska', 'alaska', 'alaska']);
    expect(map.focused()).toBe('northwest-territory');
    expect(document.activeElement?.getAttribute('data-territory')).toBe('northwest-territory');
    expect(element.querySelector('[tabindex="0"]')?.getAttribute('data-territory')).toBe(
      'northwest-territory',
    );
    element.remove();
  });

  it('keeps focus when no neighbor lies in the direction', async () => {
    const fixture = await render('argentina');
    const map = fixture.componentInstance;
    const argentina = (fixture.nativeElement as HTMLElement).querySelector(
      '[data-territory="argentina"]',
    ) as SVGGElement;

    argentina.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    await fixture.whenStable();

    expect(map.focused()).toBeNull();
  });

  it('hover only reports the territory and does not move the tab stop', async () => {
    const fixture = await render('alaska');
    const map = fixture.componentInstance;
    const hovered: string[] = [];
    map.hovered.subscribe((id) => hovered.push(id));
    const china = (fixture.nativeElement as HTMLElement).querySelector(
      '[data-territory="china"]',
    ) as SVGGElement;

    china.dispatchEvent(new MouseEvent('mouseenter'));
    await fixture.whenStable();

    expect(hovered).toEqual(['china']);
    expect(
      (fixture.nativeElement as HTMLElement)
        .querySelector('[tabindex="0"]')
        ?.getAttribute('data-territory'),
    ).toBe('alaska');
  });

  it('marks territories without owner with their own symbol and no pattern', async () => {
    await TestBed.configureTestingModule({ imports: [WorldMap] }).compileComponents();
    const fixture = TestBed.createComponent(WorldMap);
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('territories', [{ id: 'alaska', owner: 9, armies: 2 }]);
    fixture.componentRef.setInput('players', players);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('.badge .symbol')?.textContent).toBe('?');
    expect(element.querySelectorAll('.pattern').length).toBe(0);
    expect(element.querySelector('[data-territory="alaska"]')?.getAttribute('aria-label')).toBe(
      'Alaska, niemand, 2 Einheiten',
    );
  });

  it('shows the neutral army grey with "?" and no pattern (GR-G-07)', async () => {
    await TestBed.configureTestingModule({ imports: [WorldMap] }).compileComponents();
    const fixture = TestBed.createComponent(WorldMap);
    const neutral: PlayerSummary = {
      ...players[0],
      id: 2,
      name: 'Neutral',
      kind: 'neutral',
      colorId: 0,
    };
    fixture.componentRef.setInput('data', data);
    fixture.componentRef.setInput('territories', [{ id: 'alaska', owner: 2, armies: 3 }]);
    fixture.componentRef.setInput('players', [...players, neutral]);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('.badge .symbol')?.textContent).toBe('?');
    expect(element.querySelectorAll('.pattern').length).toBe(0);
    expect(element.querySelector('.land')?.getAttribute('fill')).toBe(NEUTRAL_HEX);
    expect(element.querySelector('[data-territory="alaska"]')?.getAttribute('aria-label')).toBe(
      'Alaska, Neutral, 3 Einheiten',
    );
  });

  it('dims everything but the selectable territories and the source (Seekarte)', async () => {
    const fixture = await render('brazil', ['peru', 'venezuela']);
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('svg.map')?.classList).toContain('has-hints');
    expect(element.querySelectorAll('.territory.can-act').length).toBe(2);
    expect(element.querySelector('[data-territory="brazil"]')?.classList).toContain('is-source');
    // Marken: 42 minus Quelle und zwei Ziele treten zurück
    expect(element.querySelectorAll('.badge.dim').length).toBe(39);
    expect(element.querySelectorAll('.badge.is-target').length).toBe(2);
  });

  it('has no hints and no dimming without selectable territories', async () => {
    const fixture = await render();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('svg.map')?.classList).not.toContain('has-hints');
    expect(element.querySelectorAll('.badge.dim').length).toBe(0);
  });

  it('plots the course from source to chosen target, in ink when fortifying', async () => {
    const fixture = await render('brazil', ['peru', 'venezuela']);
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('.attack-arrow')).toBeNull();

    fixture.componentRef.setInput('chosenTarget', 'peru');
    fixture.componentRef.setInput('phase', 'attack');
    await fixture.whenStable();
    expect(element.querySelector('.attack-arrow')?.getAttribute('d')).toMatch(/^M[\d.-]+ [\d.-]+Q/);
    expect(element.querySelectorAll('.mark.chosen-target').length).toBe(1);
    expect(element.querySelectorAll('.mark.target').length).toBe(1); // das gewählte Ziel nur einmal markiert

    fixture.componentRef.setInput('phase', 'fortify');
    await fixture.whenStable();
    expect(element.querySelector('.attack-arrow')).toBeNull();
    expect(element.querySelector('.move-arrow')).not.toBeNull();
  });

  it('runs the course out over the near edge and back in from the other (E-56)', async () => {
    const fixture = await render('alaska', ['kamchatka']);
    fixture.componentRef.setInput('chosenTarget', 'kamchatka');
    fixture.componentRef.setInput('phase', 'attack');
    await fixture.whenStable();
    const parts = [...(fixture.nativeElement as HTMLElement).querySelectorAll('.attack-arrow')];
    expect(parts.length).toBe(2);
    // Alaska liegt links: der erste Teil führt nach links hinaus, nur der zweite trägt die Spitze
    const endX = (d: string) => Number(/Q[\d.-]+ [\d.-]+ ([\d.-]+)/.exec(d)![1]);
    expect(endX(parts[0].getAttribute('d')!)).toBeLessThan(335);
    expect(parts[0].getAttribute('marker-end')).toBeNull();
    expect(parts[1].getAttribute('marker-end')).toBe('url(#map-arrowhead)');
    // In breiten Fenstern endet der Pfeil am Kartenrand (Review #108)
    expect(parts.every((p) => p.getAttribute('clip-path') === 'url(#map-view)')).toBe(true);
    const clip = (fixture.nativeElement as HTMLElement).querySelector('#map-view rect')!;
    expect(['x', 'y', 'width', 'height'].map((a) => clip.getAttribute(a)).join(' ')).toBe(
      SEEKARTE_VIEWBOX,
    );
  });

  it('keeps a single course up to half the map width', () => {
    expect(wrappedArrowPaths([500, 300], [900, 400])).toHaveLength(1);
    expect(wrappedArrowPaths([400, 300], [1025, 300])).toHaveLength(1);
  });

  it('leaves over the right edge when the source lies right (E-56)', () => {
    const [out, back] = wrappedArrowPaths([1500, 300], [400, 300]);
    const endX = (d: string) => Number(/Q[\d.-]+ [\d.-]+ ([\d.-]+)/.exec(d)![1]);
    expect(endX(out)).toBeGreaterThan(1585);
    expect(endX(back)).toBeCloseTo(366); // Ziel 400, um die Pfeilspitze (34) gekürzt
  });

  it('shows the antique decoration with Latin sea names only on the antike map (E-34)', async () => {
    const modern = await render();
    const element = modern.nativeElement as HTMLElement;
    expect(element.querySelector('.windrose')).toBeNull();
    expect(element.querySelector('.sea-name')?.textContent).toContain('Pazifik');

    modern.componentRef.setInput('data', new MapData({ ...mapJson, id: 'antike' }, data.colors));
    await modern.whenStable();
    expect(element.querySelector('.windrose')).not.toBeNull();
    expect(element.querySelector('.cartouche')?.textContent).toContain('Orbis Terrarum');
    const lines = [...element.querySelectorAll('.sea-name')[0].querySelectorAll('tspan')];
    expect(lines.map((t) => t.textContent?.trim()).join(' ')).toBe('Mare Pacificum');
  });

  it('links a badge placed beside its land with a leader line', async () => {
    const fixture = await render();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelectorAll('.leaders line').length).toBe(0);

    const territories = { ...mapJson.geometry.territories };
    territories['alaska'] = { ...territories['alaska'], labelAnchor: [10, 20] };
    const moved = { ...mapJson, geometry: { ...mapJson.geometry, territories } };
    fixture.componentRef.setInput('data', new MapData(moved, data.colors));
    await fixture.whenStable();
    const line = element.querySelector('.leaders line')!;
    const [x, y] = fixture.componentInstance.badgePosition('alaska');
    expect([line.getAttribute('x1'), line.getAttribute('y1')]).toEqual(['10', '20']);
    expect([line.getAttribute('x2'), line.getAttribute('y2')]).toEqual([String(x), String(y)]);
  });

  it('labels the continents with name and bonus', async () => {
    const fixture = await render();
    const labels = [
      ...(fixture.nativeElement as HTMLElement).querySelectorAll('.continent-label'),
    ].map((n) => n.textContent?.trim());
    expect(labels.length).toBe(mapJson.logic.continents.length);
    expect(labels).toContain('Australien +2');
  });

  describe('effects', () => {
    afterEach(() => vi.useRealTimers());

    async function advance(fixture: Awaited<ReturnType<typeof render>>, ms: number) {
      await vi.advanceTimersByTimeAsync(ms);
      await fixture.whenStable();
    }

    it('plays effects from events and removes them afterwards', async () => {
      const fixture = await render();
      vi.useFakeTimers(); // erst nach dem Rendern, sonst wartet whenStable auf die angehaltenen Timer
      const element = fixture.nativeElement as HTMLElement;
      fixture.componentRef.setInput('effects', {
        seq: 1,
        list: [
          { territoryId: 'peru', delta: -2, hit: true, conquered: false },
          { territoryId: 'brazil', delta: 3, hit: false, conquered: true },
        ],
      });
      await advance(fixture, 50);
      expect(element.querySelector('[data-territory="peru"]')?.classList).toContain('hit');
      expect(element.querySelector('[data-territory="brazil"]')?.classList).toContain('conquered');
      expect(element.querySelectorAll('.badge.bump').length).toBe(2);
      expect([...element.querySelectorAll('.float')].map((n) => n.textContent?.trim())).toEqual([
        '−2',
        '+3',
      ]);
      expect(element.querySelector('.float.minus')).not.toBeNull();

      await advance(fixture, 1500);
      expect(element.querySelectorAll('.hit, .conquered, .bump, .float').length).toBe(0);
    });

    it('keeps a running conquest when the next message follows quickly (Review #43)', async () => {
      const fixture = await render();
      vi.useFakeTimers(); // erst nach dem Rendern, sonst wartet whenStable auf die angehaltenen Timer
      const element = fixture.nativeElement as HTMLElement;
      const brazil = () => element.querySelector('[data-territory="brazil"]')!.classList;
      fixture.componentRef.setInput('effects', {
        seq: 1,
        list: [{ territoryId: 'brazil', delta: 3, hit: false, conquered: true }],
      });
      await advance(fixture, 50);
      expect(brazil()).toContain('conquered');

      // 400 ms später (KI-Takt) eine Nachricht für ein anderes Land
      await advance(fixture, 350);
      fixture.componentRef.setInput('effects', {
        seq: 2,
        list: [{ territoryId: 'peru', delta: 1, hit: false, conquered: false }],
      });
      await advance(fixture, 600);
      expect(brazil()).toContain('conquered'); // 1000 ms nach Beginn läuft die Eroberung noch

      await advance(fixture, 500);
      expect(brazil()).not.toContain('conquered');
    });

    it('stacks two numbers on the same territory instead of overlapping them', async () => {
      const fixture = await render();
      vi.useFakeTimers(); // erst nach dem Rendern, sonst wartet whenStable auf die angehaltenen Timer
      const element = fixture.nativeElement as HTMLElement;
      fixture.componentRef.setInput('effects', {
        seq: 1,
        list: [
          { territoryId: 'brazil', delta: -1, hit: true, conquered: false },
          { territoryId: 'brazil', delta: 3, hit: false, conquered: true },
        ],
      });
      await advance(fixture, 50);
      const ys = [...element.querySelectorAll('.float')].map((n) => Number(n.getAttribute('y')));
      expect(ys.length).toBe(2);
      expect(ys[0] - ys[1]).toBe(24);
    });
  });
});
