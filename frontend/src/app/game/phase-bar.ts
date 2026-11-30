import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { GamePhase } from '../core/protocol';

const STEP: Partial<Record<GamePhase, number>> = {
  reinforce: 0,
  forcedTrade: 0,
  attack: 1,
  occupy: 1,
  fortify: 2,
};

/** Schritte der Phasenleiste; Startaufstellung und Spielende haben keine (UI_ALTERNATIVEN §6). */
export function phaseSteps(phase: GamePhase) {
  const index = STEP[phase];
  if (index === undefined) {
    return null;
  }
  return ['Verstärken', 'Angreifen', 'Bewegen'].map((label, i) => ({
    no: i + 1,
    label,
    current: i === index,
    done: i < index,
  }));
}

/**
 * Phasenleiste im Kopf (Seekarte): reine Anzeige als Kursabschnitte. Phasenwechsel bleiben Knöpfe im Aktionsfeld.
 */
@Component({
  selector: 'app-phase-bar',
  template: `
    @if (steps(); as list) {
      <ol class="phases" aria-label="Phasen des Zuges">
        @for (s of list; track s.no) {
          <li
            class="phase"
            [class.current]="s.current"
            [class.done]="s.done"
            [attr.aria-current]="s.current ? 'step' : null"
          >
            <span class="phase-no" aria-hidden="true">{{ s.no }}</span>
            <span class="phase-label">{{ s.label }}</span>
          </li>
        }
      </ol>
    }
  `,
  styleUrl: './phase-bar.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseBar {
  readonly phase = input.required<GamePhase>();
  readonly steps = computed(() => phaseSteps(this.phase()));
}
