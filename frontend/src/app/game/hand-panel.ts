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
import { CardIcon } from './card-icon';
import { CARD_NAMES } from './event-text';
import { isValidSet, tradeAction } from './interaction';

/**
 * Eigene Karten als Karteikarten (Seekarte, Schritt 10.3): Auswahl per Knopf mit `aria-pressed`, Tausch eines gültigen
 * Satzes in Verstärken und Pflichttausch. Der Server prüft jeden Tausch; die Prüfung hier spart nur ungültige Klicks.
 */
@Component({
  selector: 'app-hand-panel',
  imports: [CardIcon],
  templateUrl: './hand-panel.html',
  styleUrl: './hand-panel.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HandPanel {
  readonly view = input.required<PlayerView>();
  readonly data = input.required<MapData>();
  readonly canAct = input.required<boolean>();
  readonly busy = input(false);

  readonly act = output<GameAction>();

  readonly chosenCards = signal<string[]>([]);

  constructor() {
    effect(() => {
      // Karten, die nicht mehr in der Hand sind, abwählen
      const hand = this.view().hand;
      this.chosenCards.update((c) => c.filter((x) => hand.includes(x)));
    });
  }

  readonly cards = computed(() =>
    this.view().hand.map((id) => {
      const symbol = this.data().card(id);
      return {
        id,
        symbol,
        land: symbol === 'joker' ? 'Joker' : this.data().territoryName(id),
        type: symbol === 'joker' ? 'zählt als jedes Symbol' : symbol ? CARD_NAMES[symbol] : '?',
      };
    }),
  );

  readonly tradePhase = computed(() => ['reinforce', 'forcedTrade'].includes(this.view().phase));
  readonly validSet = computed(() => isValidSet(this.data(), this.chosenCards()));
  readonly canTrade = computed(() => this.tradePhase() && this.validSet());

  toggleCard(card: string): void {
    this.chosenCards.update((c) =>
      c.includes(card) ? c.filter((x) => x !== card) : c.length < 3 ? [...c, card] : c,
    );
  }

  trade(): void {
    if (this.canTrade()) {
      this.act.emit(tradeAction(this.chosenCards()));
      this.chosenCards.set([]);
    }
  }
}
