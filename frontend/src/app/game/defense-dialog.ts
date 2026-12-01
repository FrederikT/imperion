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

/** GR-A-08: Zeitlimit der Verteidigerwahl (Server: Conquer:DefenseTimeoutSeconds). */
export const DEFENSE_SECONDS = 30;

/**
 * Verteidigerwahl (GR-A-08, E-28): Der Verteidiger sieht Angreifer, Länder und Würfelzahl des Angriffs und wählt 1 oder 2
 * Würfel. Nach dem Zeitlimit entscheidet der Server automatisch (Maximum). Per Tastatur bedienbar, Restzeit als Text.
 */
@Component({
  selector: 'app-defense-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="scrim">
      <section
        class="defense"
        role="alertdialog"
        aria-modal="true"
        aria-labelledby="defense-title"
        aria-describedby="defense-text"
      >
        <h2 id="defense-title">Du wirst angegriffen</h2>
        <p id="defense-text">
          <bdi>{{ attackerName() }}</bdi> greift <strong>{{ land(attack().to) }}</strong> von
          {{ land(attack().from) }} aus mit {{ attack().attackerDice }}
          {{ attack().attackerDice === 1 ? 'Würfel' : 'Würfeln' }} an. Mit wie vielen Würfeln
          verteidigst du?
        </p>
        <!-- shortcut: Restzeit zählt ab dem Öffnen auf diesem Gerät, nicht ab dem Angriff auf dem Server; reicht, weil der Server entscheidet -->
        <p class="time">Noch {{ secondsLeft() }} s, danach automatisch mit {{ maxDice() }}.</p>
        <div class="row">
          @for (n of options(); track n) {
            <button
              type="button"
              [class.primary]="n === maxDice()"
              [disabled]="busy()"
              (click)="choose.emit(n)"
              #choice
            >
              Mit {{ n }} {{ n === 1 ? 'Würfel' : 'Würfeln' }}
            </button>
          }
        </div>
      </section>
    </div>
  `,
  styles: `
    .scrim {
      position: fixed;
      inset: 0;
      display: grid;
      place-items: center;
      background: color-mix(in srgb, var(--ink) 45%, transparent);
      z-index: 50;
    }
    .defense {
      display: grid;
      gap: 0.75rem;
      max-width: 28rem;
      margin: 1rem;
      padding: 1.25rem 1.5rem;
      background: var(--paper);
      color: var(--ink);
      border: 1px solid var(--rule);
      border-radius: 6px;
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
  readonly choose = output<number>();

  private readonly choice = viewChild<ElementRef<HTMLButtonElement>>('choice');
  readonly secondsLeft = signal(DEFENSE_SECONDS);

  readonly maxDice = computed(() =>
    Math.min(2, this.view().territories.find((t) => t.id === this.attack().to)?.armies ?? 1),
  );
  readonly options = computed(() => Array.from({ length: this.maxDice() }, (_, i) => i + 1));
  readonly attackerName = computed(
    () => this.view().players.find((p) => p.id === this.view().currentPlayer)?.name ?? '',
  );

  constructor() {
    const timer = setInterval(() => this.secondsLeft.update((s) => Math.max(0, s - 1)), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
    afterNextRender(() => this.choice()?.nativeElement.focus());
  }

  land(id: string): string {
    return this.data().territoryName(id);
  }
}
