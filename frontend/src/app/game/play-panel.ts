import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  input,
  output,
  signal,
} from '@angular/core';
import { MapData } from '../core/map-data';
import { GameAction, PlayerView } from '../core/protocol';
import { Selection, maxMove } from './interaction';

/**
 * Aktionen der aktuellen Phase (UI_DESIGN §2/§3): Zahlen per Stepper statt freier Eingabe, Buttons nur wenn sinnvoll.
 * Der Server prüft jede Aktion; die Grenzen hier dienen nur der Bedienung.
 */
@Component({
  selector: 'app-play-panel',
  templateUrl: './play-panel.html',
  styleUrl: './play-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlayPanel {
  readonly view = input.required<PlayerView>();
  readonly data = input.required<MapData>();
  readonly selection = input.required<Selection>();
  readonly canAct = input.required<boolean>();
  readonly busy = input(false);
  /** Ein KI-Sitz ist am Zug (E-17: der Server spielt ihn). */
  readonly aiToMove = input(false);

  readonly act = output<GameAction>();
  readonly cancelSelection = output<void>();
  /** Quelle und Ziel stehen: Kampfansicht öffnen (Schritt 10.4). */
  readonly openBattle = output<void>();

  readonly count = signal(1);

  constructor() {
    // Vorbelegung bei jedem Auswahl- oder Phasenwechsel: Setzen = alles, Angriff = maximale Würfel, Bewegen = alles.
    effect(() => {
      const v = this.view();
      const s = this.selection();
      if (v.phase === 'occupy' && v.occupation) {
        this.count.set(v.occupation.maxArmies);
      } else if (v.phase === 'fortify' && s.source) {
        this.count.set(Math.max(1, maxMove(v, s.source)));
      } else {
        this.count.set(Math.max(1, v.placementQuota));
      }
    });
  }

  readonly name = (id: string | null) => (id ? this.data().territoryName(id) : '');

  readonly maxCount = computed(() => {
    const v = this.view();
    const s = this.selection();
    if (v.phase === 'occupy' && v.occupation) {
      return v.occupation.maxArmies;
    }
    if (v.phase === 'fortify' && s.source) {
      return Math.max(1, maxMove(v, s.source));
    }
    return Math.max(1, v.placementQuota);
  });

  readonly tradeRequired = computed(() => this.view().hand.length >= 5);
  /** Bewegungsregel „beliebig oft“ (E-3): Bewegen beendet den Zug nicht. */
  readonly unlimitedMoves = computed(() => this.view().rules.fortify === 'unlimited');

  step(signalRef: typeof this.count, delta: number, min: number, max: number): void {
    signalRef.update((v) => Math.min(max, Math.max(min, v + delta)));
  }

  /** Die Hand steht in der linken Leiste (Review #44): Fokus dorthin, auch wenn sie außerhalb des Bildes liegt. */
  goToCards(): void {
    const title = document.getElementById('hand-title');
    title?.scrollIntoView?.({ block: 'nearest' });
    title?.focus();
  }

  place(): void {
    const s = this.selection().source;
    if (s) {
      this.act.emit({ type: 'placeArmies', territoryId: s, count: this.count() });
    }
  }

  fortify(): void {
    const s = this.selection();
    if (s.source && s.target) {
      this.act.emit({ type: 'fortify', from: s.source, to: s.target, armies: this.count() });
    }
  }
}
