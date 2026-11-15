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
import { cardLabel } from './event-text';
import { Selection, isValidSet, maxAttackDice, maxMove, tradeAction } from './interaction';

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

  readonly count = signal(1);
  readonly dice = signal(3);
  readonly chosenCards = signal<string[]>([]);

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
      if (s.source && v.phase === 'attack') {
        this.dice.set(Math.max(1, maxAttackDice(v, s.source)));
      }
    });
    effect(() => {
      // Karten, die nicht mehr in der Hand sind, abwählen
      const hand = this.view().hand;
      this.chosenCards.update((c) => c.filter((x) => hand.includes(x)));
    });
  }

  readonly name = (id: string | null) => (id ? this.data().territoryName(id) : '');
  readonly cardName = (id: string) => cardLabel(this.data(), id);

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

  readonly minCount = computed(() => {
    const v = this.view();
    return v.phase === 'occupy' && v.occupation ? v.occupation.minArmies : 1;
  });

  readonly maxDice = computed(() => {
    const s = this.selection().source;
    return s ? Math.max(1, maxAttackDice(this.view(), s)) : 1;
  });

  readonly tradeRequired = computed(() => this.view().hand.length >= 5);
  readonly validSet = computed(() => isValidSet(this.data(), this.chosenCards()));
  readonly canTrade = computed(
    () => ['reinforce', 'forcedTrade'].includes(this.view().phase) && this.validSet(),
  );

  toggleCard(card: string): void {
    this.chosenCards.update((c) =>
      c.includes(card) ? c.filter((x) => x !== card) : c.length < 3 ? [...c, card] : c,
    );
  }

  step(signalRef: typeof this.count, delta: number, min: number, max: number): void {
    signalRef.update((v) => Math.min(max, Math.max(min, v + delta)));
  }

  place(): void {
    const s = this.selection().source;
    if (s) {
      this.act.emit({ type: 'placeArmies', territoryId: s, count: this.count() });
    }
  }

  attack(): void {
    const s = this.selection();
    if (s.source && s.target) {
      this.act.emit({ type: 'attack', from: s.source, to: s.target, dice: this.dice() });
    }
  }

  fortify(): void {
    const s = this.selection();
    if (s.source && s.target) {
      this.act.emit({ type: 'fortify', from: s.source, to: s.target, armies: this.count() });
    }
  }

  trade(): void {
    if (this.canTrade()) {
      this.act.emit(tradeAction(this.chosenCards()));
      this.chosenCards.set([]);
    }
  }
}
