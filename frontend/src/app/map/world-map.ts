import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  input,
  output,
  signal,
  viewChildren,
} from '@angular/core';
import { MapData } from '../core/map-data';
import { PlayerSummary, TerritoryView } from '../core/protocol';
import { PatternDefs } from './pattern-defs';

/** Symbole je Sitz, damit Spieler nicht nur über die Farbe unterscheidbar sind (UI_DESIGN §4). */
export const PLAYER_SYMBOLS = ['●', '▲', '■', '◆', '★', '✚'];
/** Muster-IDs je Sitz (SVG-Pattern im Template). */
export const PLAYER_PATTERNS = ['p-none', 'p-stripes', 'p-dots', 'p-cross', 'p-grid', 'p-wave'];
/** Grau für Länder ohne Besitzer und für die neutrale Armee (GR-G-07), überall gleich. */
export const NEUTRAL_HEX = '#999999';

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
  pattern: string;
  symbol: string;
  ariaLabel: string;
}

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
      return {
        id: t.id,
        name,
        path: geometry.svgPath,
        label: geometry.labelPosition,
        owner,
        armies: t.armies,
        fill: owner ? (data.color(owner.colorId)?.hex ?? NEUTRAL_HEX) : NEUTRAL_HEX,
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
