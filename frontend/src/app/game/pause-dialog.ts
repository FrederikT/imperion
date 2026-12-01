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
import { PauseRequestedMessage, PauseState, PlayerView } from '../core/protocol';

/** GR-P-01: wählbare Dauern in Minuten. */
export const PAUSE_MINUTES = [5, 15, 30, 60] as const;

/** Uhrzeit wie „14:30“ (Ortszeit des Geräts). */
export function clockTime(iso: string): string {
  return new Date(iso).toLocaleTimeString('de-DE', { hour: '2-digit', minute: '2-digit' });
}

/** Aktive Menschen (stimmen über das vorzeitige Weiter ab, GR-P-03). */
export function voters(view: PlayerView): number[] {
  return view.players
    .filter((p) => p.kind === 'human' && !p.eliminated && !p.resigned)
    .map((p) => p.id);
}

/**
 * Pause-Anfrage eines anderen Spielers (GR-P-01): zustimmen oder ablehnen. Per Tastatur bedienbar, Fokus auf
 * „Zustimmen“; die Anfrage verfällt auf dem Server nach 30 s.
 */
@Component({
  selector: 'app-pause-request',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="scrim pause-scrim">
      <section
        class="pause-box"
        role="alertdialog"
        aria-modal="true"
        aria-labelledby="pause-request-title"
        aria-describedby="pause-request-text"
      >
        <h2 id="pause-request-title">Pause?</h2>
        <p id="pause-request-text">
          <bdi>{{ requester() }}</bdi> möchte die Partie für {{ request().minutes }} Minuten
          pausieren. Du kannst zustimmen oder ablehnen; die Anfrage gilt 30 Sekunden.
        </p>
        <div class="row">
          <button
            type="button"
            class="primary"
            [attr.aria-disabled]="busy() || null"
            (click)="!busy() && answer.emit(true)"
            #accept
          >
            Zustimmen
          </button>
          <button
            type="button"
            [attr.aria-disabled]="busy() || null"
            (click)="!busy() && answer.emit(false)"
          >
            Ablehnen
          </button>
        </div>
      </section>
    </div>
  `,
  styleUrl: './pause-dialog.scss',
})
export class PauseRequestDialog {
  readonly view = input.required<PlayerView>();
  readonly request = input.required<PauseRequestedMessage>();
  readonly busy = input(false);
  readonly answer = output<boolean>();

  private readonly acceptButton = viewChild<ElementRef<HTMLButtonElement>>('accept');
  readonly requester = computed(
    () => this.view().players.find((p) => p.id === this.request().seat)?.name ?? '',
  );

  constructor() {
    afterNextRender(() => this.acceptButton()?.nativeElement.focus());
  }
}

/**
 * Laufende Pause (GR-P-02 … GR-P-04): bis wann, wer schon vorzeitig weiter will, und nach Ablauf „Weiter“ für jeden.
 * Der Chat bleibt in der Pause erreichbar (`ng-content`).
 */
@Component({
  selector: 'app-pause-view',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="scrim pause-scrim">
      <section
        class="pause-box"
        role="dialog"
        aria-modal="true"
        aria-labelledby="pause-title"
        aria-describedby="pause-text"
      >
        <h2 id="pause-title">Pause</h2>
        <p id="pause-text">
          @if (over()) {
            Die vereinbarte Zeit ist um ({{ until() }} Uhr). Jeder kann jetzt weiterspielen.
          } @else {
            Pause bis {{ until() }} Uhr (noch {{ minutesLeft() }}
            {{ minutesLeft() === 1 ? 'Minute' : 'Minuten' }}). Vorher geht es nur weiter, wenn alle
            zustimmen.
          }
        </p>
        @if (!over()) {
          <p>{{ votesText() }}</p>
        }
        <!-- dauerhaft im DOM: sagt Stimmen und das Ende der Zeit an (nicht die Minuten) -->
        <p class="visually-hidden" role="status">{{ announcement() }}</p>
        <div class="row">
          <!-- ein Knopf, damit der Fokus beim Ablauf der Zeit erhalten bleibt (Review #73) -->
          <button
            type="button"
            class="primary"
            [attr.aria-disabled]="busy() || (!over() && voted()) || null"
            (click)="press()"
            #primary
          >
            {{
              over() ? 'Weiter' : voted() ? 'Du willst weiterspielen' : 'Vorzeitig weiterspielen'
            }}
          </button>
        </div>
        <ng-content />
      </section>
    </div>
  `,
  styleUrl: './pause-dialog.scss',
})
export class PauseView {
  readonly view = input.required<PlayerView>();
  readonly pause = input.required<PauseState>();
  readonly seat = input<number | null>(null);
  readonly busy = input(false);
  readonly vote = output<void>();
  readonly continueGame = output<void>();

  private readonly primary = viewChild<ElementRef<HTMLButtonElement>>('primary');
  /** Uhr des Geräts, einmal je Sekunde; maßgeblich bleibt der Server (`action.pauseNotOver`). */
  private readonly now = signal(Date.now());

  readonly until = computed(() => clockTime(this.pause().until));
  readonly over = computed(() => this.now() >= Date.parse(this.pause().until));
  readonly minutesLeft = computed(() =>
    Math.max(1, Math.ceil((Date.parse(this.pause().until) - this.now()) / 60_000)),
  );
  readonly voterCount = computed(() => voters(this.view()).length);
  readonly votesText = computed(
    () =>
      `${this.pause().resumeVotes.length} von ${this.voterCount()} wollen vorzeitig weiterspielen.`,
  );
  readonly announcement = computed(() =>
    this.over() ? 'Die Zeit ist um. Jeder kann jetzt weiterspielen.' : this.votesText(),
  );
  readonly voted = computed(() => {
    const s = this.seat();
    return s !== null && this.pause().resumeVotes.includes(s);
  });

  /** Vor Ablauf: eigene Stimme (einmal); danach: Weiter für jeden. */
  press(): void {
    if (this.busy()) {
      return;
    }
    if (this.over()) {
      this.continueGame.emit();
    } else if (!this.voted()) {
      this.vote.emit();
    }
  }

  constructor() {
    const timer = setInterval(() => this.now.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
    afterNextRender(() => this.primary()?.nativeElement.focus());
  }
}
