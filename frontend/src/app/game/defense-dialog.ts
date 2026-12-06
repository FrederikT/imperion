import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { MapData } from '../core/map-data';
import { PendingAttack, PlayerView } from '../core/protocol';
import type { BattleRoll } from './battle/battle-view';

/** GR-A-08: Zeitlimit der Verteidigerwahl; muss zu `Conquer:DefenseTimeoutSeconds` des Servers passen (Standard 30). */
export const DEFENSE_SECONDS = 30;

/** Restzeiten, die Screenreadern einmal angesagt werden (nicht jede Sekunde). */
const ANNOUNCE_AT = [10, 5];

/**
 * Verteidigerwahl (GR-A-08, E-28): Der Verteidiger sieht Angreifer, Länder, eigene Einheiten und Würfelzahl des Angriffs
 * und wählt 1 oder 2 Würfel. Nach dem Zeitlimit entscheidet der Server automatisch (Maximum). Per Tastatur bedienbar,
 * Restzeit als Text; Screenreader hören sie nur zu Beginn, bei 10 und 5 Sekunden.
 */
@Component({
  selector: 'app-defense-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="scrim defense-scrim">
      <section
        class="defense"
        role="alertdialog"
        aria-modal="true"
        aria-labelledby="defense-title"
        aria-describedby="defense-previous defense-text"
      >
        <h2 id="defense-title">Du wirst angegriffen</h2>
        @if (previous(); as r) {
          <p class="previous" id="defense-previous">
            Letzte Runde: {{ r.attacker.join('-') }} gegen {{ r.defender.join('-') }}. Verluste:
            Angriff <strong>{{ r.attackerLosses }}</strong>, du
            <strong>{{ r.defenderLosses }}</strong>.
          </p>
        }
        <p id="defense-text">
          <bdi>{{ attackerName() }}</bdi> greift <strong>{{ land(attack().to) }}</strong> (dort hast
          du {{ armies() }} Einheiten) von {{ land(attack().from) }} aus mit
          {{ attack().attackerDice }} {{ attack().attackerDice === 1 ? 'Würfel' : 'Würfeln' }} an.
          Mit wie vielen Würfeln verteidigst du? Zeit: {{ seconds }} Sekunden.
        </p>
        <!-- shortcut: Restzeit zählt ab dem Öffnen auf diesem Gerät, nicht ab dem Angriff auf dem Server; reicht, weil der Server entscheidet -->
        <p class="time" aria-hidden="true">
          @if (secondsLeft() > 0) {
            Noch {{ secondsLeft() }} s, danach automatisch mit {{ maxDice() }}.
          } @else {
            Die Wahl wird automatisch getroffen …
          }
        </p>
        <p class="visually-hidden" role="status">{{ announcement() }}</p>
        <div class="row">
          @for (n of options(); track n) {
            @if (n === maxDice()) {
              <button
                type="button"
                class="primary"
                [attr.aria-disabled]="busy() || null"
                (click)="pick(n)"
                #primary
              >
                Mit {{ n }} {{ n === 1 ? 'Würfel' : 'Würfeln' }}
              </button>
            } @else {
              <button type="button" [attr.aria-disabled]="busy() || null" (click)="pick(n)">
                Mit {{ n }} {{ n === 1 ? 'Würfel' : 'Würfeln' }}
              </button>
            }
          }
        </div>
      </section>
    </div>
  `,
  styles: `
    .defense-scrim {
      z-index: 50;
    }
    .defense {
      display: grid;
      gap: 0.75rem;
      max-width: 28rem;
      max-height: calc(100dvh - 2rem);
      overflow-y: auto;
      padding: 1.25rem 1.5rem;
      background: var(--paper);
      color: var(--ink);
      border: 1px solid var(--rule);
      border-radius: 6px;
      box-shadow: 0 0.5rem 2rem rgb(23 43 58 / 30%);
    }
    .time {
      font-variant-numeric: tabular-nums;
    }
    .row {
      display: flex;
      gap: 0.5rem;
      flex-wrap: wrap;
    }
  `,
})
export class DefenseDialog {
  readonly view = input.required<PlayerView>();
  readonly data = input.required<MapData>();
  readonly attack = input.required<PendingAttack>();
  readonly busy = input(false);
  /** Ergebnis der vorigen Runde desselben Angriffs (E-55); `null` beim ersten Angriff. */
  readonly previous = input<BattleRoll | null>(null);
  /** Sekunden, die der Angriff schon offen war, bevor der Dialog erschien (E-55: Warten auf das letzte Ergebnis). */
  readonly elapsed = input(0);
  readonly choose = output<number>();

  readonly seconds = DEFENSE_SECONDS;
  private readonly primary = viewChild<ElementRef<HTMLButtonElement>>('primary');
  private readonly ticks = signal(0);
  readonly secondsLeft = computed(() =>
    Math.max(0, DEFENSE_SECONDS - this.elapsed() - this.ticks()),
  );

  readonly armies = computed(
    () => this.view().territories.find((t) => t.id === this.attack().to)?.armies ?? 1,
  );
  readonly maxDice = computed(() => Math.min(2, this.armies()));
  readonly options = computed(() => Array.from({ length: this.maxDice() }, (_, i) => i + 1));
  readonly attackerName = computed(
    () => this.view().players.find((p) => p.id === this.view().currentPlayer)?.name ?? '',
  );
  readonly announcement = computed(() => {
    const s = this.secondsLeft();
    const due = ANNOUNCE_AT.filter((a) => s <= a);
    return due.length ? `Noch ${due[due.length - 1]} Sekunden.` : '';
  });

  constructor() {
    const timer = setInterval(() => this.ticks.update((t) => t + 1), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
    // Fokus auf die Empfehlung (Maximum), damit ein schnelles Enter nicht das Minimum wählt
    afterNextRender(() => this.primary()?.nativeElement.focus());
  }

  /** `aria-disabled` statt `disabled`: Der Fokus bleibt beim Senden erhalten. */
  pick(dice: number): void {
    if (!this.busy()) {
      this.choose.emit(dice);
    }
  }

  land(id: string): string {
    return this.data().territoryName(id);
  }
}
