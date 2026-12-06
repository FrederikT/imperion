import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChildren,
} from '@angular/core';
import { MapData } from '../core/map-data';
import { PlayerSummary, TerritoryView } from '../core/protocol';
import { PatternDefs } from './pattern-defs';
import { playerColor } from '../core/theme';
import { MapEffect, arrowPath } from './map-effects';

/** Symbole je Sitz, damit Spieler nicht nur über die Farbe unterscheidbar sind (UI_DESIGN §4). */
export const PLAYER_SYMBOLS = ['●', '▲', '■', '◆', '★', '✚'];
/** Muster-IDs je Sitz (SVG-Pattern im Template). */
export const PLAYER_PATTERNS = ['p-none', 'p-stripes', 'p-dots', 'p-cross', 'p-grid', 'p-wave'];

/** Darstellung für Länder ohne Besitzer. */
export const NO_OWNER_SYMBOL = '?';

/** Ob der Sitz die neutrale Armee ist (GR-G-07): grau, Symbol „?“, kein Muster. */
export const isNeutral = (player: PlayerSummary | undefined) => player?.kind === 'neutral';

/** Symbol eines Spielers bzw. der Neutralen. */
export const symbolOf = (player: PlayerSummary | undefined) =>
  player && !isNeutral(player) ? playerSymbol(player.id) : NO_OWNER_SYMBOL;

/** Muster-ID eines Spielers bzw. der Neutralen. */
export const patternOf = (player: PlayerSummary | undefined) =>
  player && !isNeutral(player) ? playerPattern(player.id, player.pattern) : 'p-none';

/** Symbol eines Sitzes (auch für Legenden außerhalb der Karte). */
export const playerSymbol = (seat: number) => PLAYER_SYMBOLS[seat % PLAYER_SYMBOLS.length];
/** Muster-ID eines Sitzes: das gewählte Muster (E-44), sonst der Standard des Sitzes. */
export const playerPattern = (seat: number, chosen?: string | null) =>
  chosen && PLAYER_PATTERNS.includes(`p-${chosen}`)
    ? `p-${chosen}`
    : PLAYER_PATTERNS[seat % PLAYER_PATTERNS.length];

/** Wählbare Kartenmuster (E-44); die Farbe bleibt das unterscheidende Merkmal. */
export const MAP_PATTERNS = [
  ['none', 'ohne Muster'],
  ['stripes', 'Streifen'],
  ['dots', 'Punkte'],
  ['cross', 'Kreuze'],
  ['grid', 'Gitter'],
  ['wave', 'Wellen'],
] as const;

/** Name des Standardmusters eines Sitzes. */
export const defaultPatternName = (seat: number) =>
  MAP_PATTERNS.find((p) => `p-${p[0]}` === playerPattern(seat))?.[1] ?? '';

export interface TerritoryModel {
  id: string;
  name: string;
  path: string;
  label: [number, number];
  owner: PlayerSummary | undefined;
  armies: number;
  fill: string;
  pattern: string;
  symbol: string;
  ariaLabel: string;
}

/** Effekte einer Nachricht; `seq` steigt je Nachricht, damit gleiche Effekte erneut laufen. */
export interface MapEffects {
  seq: number;
  list: readonly MapEffect[];
}

/** Aufsteigende Zahl über einer Marke („+3“/„−2“). */
export interface FloatText {
  key: string;
  territoryId: string;
  x: number;
  y: number;
  text: string;
  plus: boolean;
}

/** Ausschnitt und Dekoration der Seekarte (Entwurf A, `docs/design/mockups/a-seekarte.html`). */
export const SEEKARTE_VIEWBOX = '335 118 1250 838';

/** Breite der Karte (viewBox): Wer weiter als die halbe Breite hätte, nimmt den Weg über den Rand. */
const MAP_WIDTH = 1250;

/**
 * Pfeilteile von `a` nach `b`: eine Kurve, oder bei Nachbarn über den Kartenrand zwei (hinaus zum nächsten Rand,
 * vom anderen Rand wieder herein). Die Teile außerhalb schneidet `#map-view` ab; die Spitze gehört zum letzten Teil.
 */
export function wrappedArrowPaths(
  a: readonly [number, number],
  b: readonly [number, number],
): string[] {
  if (Math.abs(a[0] - b[0]) <= MAP_WIDTH / 2) {
    return [arrowPath(a, b)];
  }
  const shift = b[0] > a[0] ? -MAP_WIDTH : MAP_WIDTH;
  return [arrowPath(a, [b[0] + shift, b[1]]), arrowPath([a[0] - shift, a[1]], b)];
}
const GRATICULE_X = Array.from({ length: 13 }, (_, i) => 240 + i * 121.5);
const GRATICULE_Y = Array.from({ length: 9 }, (_, i) => 60 + i * 121.5);
/**
 * Kontinentnamen im freien Wasser (Canvas-Koordinaten). Beide Karten haben dieselben Küsten (Natural Earth), daher gilt
 * eine Tabelle; geprüft mit einem Abstand von etwa 15 px zum Land.
 */
const CONTINENT_LABELS: Record<string, [number, number]> = {
  'north-america': [440, 534],
  'south-america': [560, 930],
  europe: [940, 260],
  africa: [1005, 944],
  australia: [1415, 938],
  asia: [1330, 150],
};
/** Meeresnamen im freien Wasser (Dekoration); die antike Karte trägt lateinische Namen. */
export const SEA_NAMES: readonly { lines: readonly string[]; x: number; y: number }[] = [
  { lines: ['Pazifik'], x: 470, y: 650 },
  { lines: ['Atlantik'], x: 790, y: 592 },
  { lines: ['Indischer Ozean'], x: 1262, y: 856 },
];
export const SEA_NAMES_LATIN: readonly { lines: readonly string[]; x: number; y: number }[] = [
  { lines: ['Mare', 'Pacificum'], x: 470, y: 630 },
  { lines: ['Oceanus', 'Atlanticus'], x: 790, y: 575 },
  { lines: ['Oceanus Indicus'], x: 1262, y: 856 },
];
type EffectKind = 'bump' | 'hit' | 'conquered';
/** Dauer der Animationen je Effekt (a-seekarte.css), danach wird die Klasse entfernt. */
const EFFECT_MS: Record<EffectKind, number> = { bump: 420, hit: 500, conquered: 1400 };
/** Dauer der aufsteigenden Zahl (1,1 s) mit etwas Reserve. */
const FLOAT_MS = 1200;

const without = (set: ReadonlySet<string>, id: string) => {
  const next = new Set(set);
  next.delete(id);
  return next;
};

/** Nächster Frame; ohne `requestAnimationFrame` (Tests ohne Rendering) ein kurzer Timer. */
const nextFrame = (fn: () => void) =>
  typeof requestAnimationFrame === 'function' ? requestAnimationFrame(fn) : setTimeout(fn, 16);

export type ArrowKey = 'ArrowUp' | 'ArrowDown' | 'ArrowLeft' | 'ArrowRight';

/**
 * Wählt den Nachbarn, der am besten in Pfeilrichtung liegt (Winkel zwischen Label-Positionen, ±67,5°).
 * Kein Treffer → <c>null</c>. Reine Funktion, damit testbar.
 */
export function neighborInDirection(
  from: string,
  key: ArrowKey,
  neighbors: readonly string[],
  labels: Record<string, [number, number]>,
): string | null {
  const [fx, fy] = labels[from];
  const target = { ArrowRight: 0, ArrowDown: 90, ArrowLeft: 180, ArrowUp: 270 }[key];
  let best: { id: string; score: number } | null = null;
  for (const n of neighbors) {
    const [nx, ny] = labels[n];
    // Wrap-around Alaska ↔ Kamtschatka: kürzeste horizontale Richtung über den Kartenrand
    let dx = nx - fx;
    if (Math.abs(dx) > 960) {
      dx = dx > 0 ? dx - 1920 : dx + 1920;
    }
    const dy = ny - fy;
    const angle = ((Math.atan2(dy, dx) * 180) / Math.PI + 360) % 360;
    const diff = Math.min(Math.abs(angle - target), 360 - Math.abs(angle - target));
    if (diff > 67.5) {
      continue;
    }
    const score = diff + Math.hypot(dx, dy) / 20;
    if (!best || score < best.score || (score === best.score && n < best.id)) {
      best = { id: n, score };
    }
  }
  return best?.id ?? null;
}

/**
 * SVG-Weltkarte (UI_DESIGN §2): Länder in Spielerfarbe mit Muster, Einheiten-Abzeichen mit Spielersymbol, Seewege.
 * Tastatur: ein Tab-Stopp (Roving Tabindex), Pfeiltasten zum Nachbarn in Richtung, Enter/Leertaste wählt aus.
 * Die Karte kennt keine Regeln; erlaubte Ziele gibt die Seite über <see cref="targets"/> vor.
 */
@Component({
  selector: 'app-world-map',
  imports: [PatternDefs],
  templateUrl: './world-map.html',
  styleUrl: './world-map.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorldMap {
  readonly data = input.required<MapData>();
  readonly territories = input.required<TerritoryView[]>();
  readonly players = input.required<PlayerSummary[]>();
  /** Ausgewähltes Land (z. B. Angriffsquelle). */
  readonly selected = input<string | null>(null);
  /** Hervorgehobene, gültige Ziele. */
  readonly targets = input<readonly string[]>([]);
  /** Gewähltes Ziel (Angriff oder Bewegung): Kurslinie von der Auswahl dorthin. */
  readonly chosenTarget = input<string | null>(null);
  /** Phase für die Art der Kurslinie (Bewegung in Tusche, sonst Angriff in Magenta). */
  readonly phase = input<string>('');
  /** Effekte der letzten Nachricht (UI_ALTERNATIVEN §5). */
  readonly effects = input<MapEffects>({ seq: 0, list: [] });

  readonly activated = output<string>();
  /** Tastaturfokus-Wechsel (für eine Infozeile außerhalb der Karte). */
  readonly focusedChange = output<string>();
  /** Maus über einem Land (nur Info, verschiebt weder Fokus noch Tab-Stopp). */
  readonly hovered = output<string>();
  /** Land mit Tab-Stopp (zuletzt per Tastatur erreicht). */
  readonly focused = signal<string | null>(null);
  /** Land mit aktuellem DOM-Fokus (für die Fokusmarkierung). */
  readonly keyboardFocus = signal<string | null>(null);

  private readonly elements = viewChildren<ElementRef<SVGGElement>>('territory');

  /** Länder bzw. Marken mit laufendem Effekt. */
  readonly bumping = signal<ReadonlySet<string>>(new Set());
  readonly hit = signal<ReadonlySet<string>>(new Set());
  readonly conquered = signal<ReadonlySet<string>>(new Set());
  readonly floats = signal<readonly FloatText[]>([]);

  readonly viewBox = SEEKARTE_VIEWBOX;
  readonly viewRect = SEEKARTE_VIEWBOX.split(' ').map(Number);
  readonly graticuleX = GRATICULE_X;
  /** Antike Karte (E-34): Pergament, Windrose, Kartusche und lateinische Meeresnamen. */
  readonly antique = computed(() => this.data().map.id === 'antike');
  readonly seaNames = computed(() => (this.antique() ? SEA_NAMES_LATIN : SEA_NAMES));
  /** Windrose der antiken Karte: 8 Spitzen, Haupt- und Nebenrichtungen. */
  readonly windrose = Array.from({ length: 8 }, (_, i) => {
    const r = i % 2 === 0 ? 64 : 40;
    const w = i % 2 === 0 ? 10 : 8;
    return {
      rotate: `rotate(${i * 45})`,
      dark: `M0 ${-r}L${w} 0L0 0Z`,
      light: `M0 ${-r}L${-w} 0L0 0Z`,
    };
  });
  readonly graticuleY = GRATICULE_Y;
  /** Kompassrose: 16 Strahlen, lang/mittel/kurz. */
  readonly rose = Array.from({ length: 16 }, (_, i) => {
    const long = i % 4 === 0;
    const r = long ? 62 : i % 2 === 0 ? 44 : 28;
    const w = long ? 7 : 4;
    return {
      rotate: `rotate(${i * 22.5})`,
      long,
      dark: `M0 ${-r}L${w} 0L0 0Z`,
      light: `M0 ${-r}L${-w} 0L0 0Z`,
    };
  });

  readonly continentLabels = computed(() => {
    const data = this.data();
    return data.map.logic.continents.map((c) => {
      const [x, y] = CONTINENT_LABELS[c.id];
      return { id: c.id, x, y, text: `${data.continentName(c.id)} +${c.bonus}` };
    });
  });

  /** Es gibt wählbare Länder: die übrigen treten zurück. */
  readonly hasHints = computed(() => this.targets().length > 0);

  /**
   * Kurslinie von der Auswahl zum gewählten Ziel. Über den Kartenrand (Alaska–Kamtschatka, Beringia–Hyperborea) läuft
   * sie in zwei Teilen zum nächsten Rand hinaus und vom anderen wieder herein (Feedback 06.12.2026, E-56).
   */
  readonly arrow = computed(() => {
    const from = this.selected();
    const to = this.chosenTarget();
    if (!from || !to || !this.labels()[from] || !this.labels()[to]) {
      return null;
    }
    return {
      paths: wrappedArrowPaths(this.badgePosition(from), this.badgePosition(to)),
      move: this.phase() === 'fortify',
    };
  });

  /** Timer je Land und Effekt (`kind:land`) bzw. je aufsteigender Zahl; abgelaufene werden entfernt. */
  private readonly timers = new Map<string, ReturnType<typeof setTimeout>>();
  private floatKey = 0;
  private destroyed = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      this.timers.forEach(clearTimeout);
      this.timers.clear();
    });
    effect(() => {
      const { list } = this.effects();
      untracked(() => list.forEach((e) => this.playEffect(e)));
    });
  }

  /**
   * Startet die Effekte eines Landes. Jedes Land und jede Art hat einen eigenen Ablauf: Eine neue Nachricht bricht nur
   * den gleichen Effekt auf demselben Land ab und startet ihn neu (Review #43: KI-Züge kommen alle 400 ms).
   */
  private playEffect(effect: MapEffect): void {
    this.restart('bump', effect.territoryId);
    if (effect.hit) {
      this.restart('hit', effect.territoryId);
    }
    if (effect.conquered) {
      this.restart('conquered', effect.territoryId);
    }
    if (effect.delta !== 0) {
      const [x, y] = this.badgePosition(effect.territoryId);
      // Mehrere Zahlen auf demselben Land (z. B. Verlust und Eroberung) übereinander statt deckungsgleich
      const stacked = this.floats().filter((f) => f.territoryId === effect.territoryId).length;
      const float: FloatText = {
        key: `f${++this.floatKey}`,
        territoryId: effect.territoryId,
        x,
        y: y - 30 - stacked * 24,
        text: effect.delta > 0 ? `+${effect.delta}` : `−${-effect.delta}`,
        plus: effect.delta > 0,
      };
      this.floats.update((f) => [...f, float]);
      this.schedule(float.key, FLOAT_MS, () =>
        this.floats.update((f) => f.filter((x) => x.key !== float.key)),
      );
    }
  }

  private restart(kind: EffectKind, id: string): void {
    const set = this.effectSet(kind);
    const key = `${kind}:${id}`;
    clearTimeout(this.timers.get(key));
    this.timers.delete(key);
    set.update((s) => without(s, id));
    // Zwei Frames Abstand: Die entfernte Klasse muss gerendert sein, sonst beginnt die CSS-Animation nicht neu
    nextFrame(() =>
      nextFrame(() => {
        if (this.destroyed) {
          return;
        }
        set.update((s) => new Set(s).add(id));
        this.schedule(key, EFFECT_MS[kind], () => set.update((s) => without(s, id)));
      }),
    );
  }

  private schedule(key: string, ms: number, done: () => void): void {
    this.timers.set(
      key,
      setTimeout(() => {
        this.timers.delete(key);
        done();
      }, ms),
    );
  }

  private effectSet(kind: EffectKind) {
    return kind === 'bump' ? this.bumping : kind === 'hit' ? this.hit : this.conquered;
  }

  /** Mittelpunkt der Einheiten-Marke eines Landes. */
  badgePosition(id: string): [number, number] {
    const [x, y] = this.labels()[id] ?? [0, 0];
    return [x + this.labelOffset(), y + this.labelOffset()];
  }

  readonly transform = computed(() => {
    const t = this.data().map.geometry.derivedMapGroupTransform;
    return `translate(${t.translate[0]} ${t.translate[1]}) scale(${t.scale})`;
  });

  readonly labelOffset = computed(
    () => this.data().map.geometry.legacyRenderTransform.unitLabelSize[0] / 2,
  );

  readonly seaRoutes = computed(() => {
    const geometry = this.data().map.geometry;
    const o = geometry.legacyRenderTransform.seaRouteOffset;
    return geometry.seaRoutes.map((r) => ({
      x1: r.points[0][0] + o,
      y1: r.points[0][1] + o,
      x2: r.points[1][0] + o,
      y2: r.points[1][1] + o,
    }));
  });

  readonly labels = computed(() => {
    const result: Record<string, [number, number]> = {};
    for (const [id, g] of Object.entries(this.data().map.geometry.territories)) {
      result[id] = g.labelPosition;
    }
    return result;
  });

  /** Hinweislinien von verschobenen Marken zu ihrem Land (dichte Gebiete, z. B. Antike-Mittelmeer). */
  readonly leaders = computed(() =>
    Object.entries(this.data().map.geometry.territories)
      .filter(([, g]) => g.labelAnchor)
      .map(([id, g]) => {
        const [x2, y2] = this.badgePosition(id);
        const [x1, y1] = g.labelAnchor!;
        return { id, x1, y1, x2, y2 };
      }),
  );

  readonly models = computed<TerritoryModel[]>(() => {
    const data = this.data();
    const players = this.players();
    return this.territories().map((t) => {
      const owner = players.find((p) => p.id === t.owner);
      const geometry = data.map.geometry.territories[t.id];
      const name = data.territoryName(t.id);
      const ownerText = !owner
        ? 'niemand'
        : isNeutral(owner)
          ? 'Neutral'
          : `${owner.name} (${data.colorName(owner.colorId)})`;
      const fill = owner && !isNeutral(owner) ? playerColor(owner.colorId) : playerColor(undefined);
      return {
        id: t.id,
        name,
        path: geometry.svgPath,
        label: geometry.labelPosition,
        owner,
        armies: t.armies,
        fill,
        pattern: patternOf(owner),
        symbol: symbolOf(owner),
        ariaLabel: `${name}, ${ownerText}, ${t.armies} ${t.armies === 1 ? 'Einheit' : 'Einheiten'}`,
      };
    });
  });

  readonly targetModels = computed(() =>
    this.models().filter((m) => this.targets().includes(m.id)),
  );
  readonly selectedModel = computed(
    () => this.models().find((m) => m.id === this.selected()) ?? null,
  );
  readonly chosenModel = computed(
    () => this.models().find((m) => m.id === this.chosenTarget()) ?? null,
  );
  readonly focusedModel = computed(
    () => this.models().find((m) => m.id === this.keyboardFocus()) ?? null,
  );

  /** Land mit Tab-Stopp: fokussiertes, sonst ausgewähltes, sonst erstes. */
  readonly tabStop = computed(
    () => this.focused() ?? this.selected() ?? this.models()[0]?.id ?? null,
  );

  isTarget(id: string): boolean {
    return this.targets().includes(id);
  }

  /** Ob ein Land wählbar ist oder als Quelle gilt (bleibt beim Zurücktreten der übrigen Länder kräftig). */
  isActive(id: string): boolean {
    return this.isTarget(id) || id === this.selected();
  }

  onKeydown(event: KeyboardEvent, id: string): void {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.activated.emit(id);
      return;
    }
    if (['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(event.key)) {
      event.preventDefault();
      const next = neighborInDirection(
        id,
        event.key as ArrowKey,
        this.data().neighbors.get(id) ?? [],
        this.labels(),
      );
      if (next) {
        this.focus(next);
      }
    }
  }

  setFocused(id: string): void {
    this.focused.set(id);
    this.keyboardFocus.set(id);
    this.focusedChange.emit(id);
  }

  focus(id: string): void {
    this.setFocused(id);
    const index = this.models().findIndex((m) => m.id === id);
    this.elements()[index]?.nativeElement.focus();
  }
}
