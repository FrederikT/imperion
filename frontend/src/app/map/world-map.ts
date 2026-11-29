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
import { onColor, playerColor } from '../core/theme';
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
  player && !isNeutral(player) ? playerPattern(player.id) : 'p-none';

/** Symbol eines Sitzes (auch für Legenden außerhalb der Karte). */
export const playerSymbol = (seat: number) => PLAYER_SYMBOLS[seat % PLAYER_SYMBOLS.length];
/** Muster-ID eines Sitzes. */
export const playerPattern = (seat: number) => PLAYER_PATTERNS[seat % PLAYER_PATTERNS.length];

export interface TerritoryModel {
  id: string;
  name: string;
  path: string;
  label: [number, number];
  owner: PlayerSummary | undefined;
  armies: number;
  fill: string;
  /** Schriftfarbe auf der Spielerfarbe (`--on-c`). */
  onFill: string;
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
  x: number;
  y: number;
  text: string;
  plus: boolean;
}

/** Ausschnitt und Dekoration der Seekarte (Entwurf A, `docs/design/mockups/a-seekarte.html`). */
export const SEEKARTE_VIEWBOX = '335 118 1250 838';
const GRATICULE_X = Array.from({ length: 13 }, (_, i) => 240 + i * 121.5);
const GRATICULE_Y = Array.from({ length: 9 }, (_, i) => 60 + i * 121.5);
const CONTINENT_LABELS: Record<string, [number, number]> = {
  'south-america': [610, 938],
  africa: [1005, 944],
  australia: [1415, 938],
  asia: [1330, 142],
};
/** Dauer, nach der Effektklassen wieder entfernt werden (längste Animation: Eroberung 1,4 s). */
const EFFECT_MS = 1400;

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
  readonly graticuleX = GRATICULE_X;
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
    const badge = (id: string) => this.badgePosition(id);
    return data.map.logic.continents.map((c) => {
      const ids = data.map.logic.territories.filter((t) => t.continent === c.id).map((t) => t.id);
      const manual = CONTINENT_LABELS[c.id];
      const x = manual ? manual[0] : ids.reduce((sum, id) => sum + badge(id)[0], 0) / ids.length;
      const y = manual ? manual[1] : Math.min(...ids.map((id) => badge(id)[1])) - 46;
      return { id: c.id, x, y, text: `${data.continentName(c.id)} +${c.bonus}` };
    });
  });

  /** Es gibt wählbare Länder: die übrigen treten zurück. */
  readonly hasHints = computed(() => this.targets().length > 0);

  /** Kurslinie von der Auswahl zum gewählten Ziel; über den Kartenrand (Alaska–Kamtschatka) keine Linie. */
  readonly arrow = computed(() => {
    const from = this.selected();
    const to = this.chosenTarget();
    if (!from || !to || !this.labels()[from] || !this.labels()[to]) {
      return null;
    }
    const a = this.badgePosition(from);
    const b = this.badgePosition(to);
    if (Math.abs(a[0] - b[0]) > 960) {
      return null;
    }
    return { d: arrowPath(a, b), move: this.phase() === 'fortify' };
  });

  constructor() {
    const timers: ReturnType<typeof setTimeout>[] = [];
    inject(DestroyRef).onDestroy(() => timers.forEach(clearTimeout));
    effect(() => {
      const { seq, list } = this.effects();
      if (list.length === 0) {
        return;
      }
      untracked(() => {
        // Erst entfernen, dann neu setzen, damit eine laufende Animation von vorn beginnt
        this.bumping.set(new Set());
        this.hit.set(new Set());
        this.conquered.set(new Set());
        const floats = list
          .filter((e) => e.delta !== 0)
          .map((e, i) => {
            const [x, y] = this.badgePosition(e.territoryId);
            return {
              key: `${seq}-${i}`,
              x,
              y: y - 30,
              text: e.delta > 0 ? `+${e.delta}` : `−${-e.delta}`,
              plus: e.delta > 0,
            };
          });
        timers.push(
          setTimeout(() => {
            this.bumping.set(new Set(list.map((e) => e.territoryId)));
            this.hit.set(new Set(list.filter((e) => e.hit).map((e) => e.territoryId)));
            this.conquered.set(new Set(list.filter((e) => e.conquered).map((e) => e.territoryId)));
            this.floats.update((f) => [...f, ...floats]);
          }),
          setTimeout(() => {
            this.bumping.set(new Set());
            this.hit.set(new Set());
            this.conquered.set(new Set());
            const keys = new Set(floats.map((f) => f.key));
            this.floats.update((f) => f.filter((x) => !keys.has(x.key)));
          }, EFFECT_MS),
        );
      });
    });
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
        onFill: onColor(fill),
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
