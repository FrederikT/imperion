import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { TestBed } from '@angular/core/testing';
import { ColorsJson, MapData, MapJson } from '../core/map-data';
import { PlayerSummary, TerritoryView } from '../core/protocol';
import { WorldMap, neighborInDirection } from './world-map';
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
    expect(element.querySelectorAll('.sea-route').length).toBe(17);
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
    // Markierungsebene liegt nach allen Ländern (wird zuletzt gezeichnet)
    expect(
      element.querySelector('.overlay')?.previousElementSibling?.getAttribute('data-territory'),
    ).toBe(mapJson.logic.territories.at(-1)!.id);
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
});
