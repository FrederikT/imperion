import { ChangeDetectionStrategy, Component } from '@angular/core';
import { APP_NAME } from '../core/app-name';

/**
 * Titelfeld mit Kartennetz (Seekarte, UI_DESIGN §2): Spielname „Imperion“ (E-37), optional mit Untertitel. Wird auf dem
 * Titelbildschirm und im Setup links neben dem Inhalt gezeigt.
 */
@Component({
  selector: 'app-title-head',
  template: `
    <h1 class="title">
      <span class="title-main">{{ main }}</span>
      @if (sub) {
        <span class="visually-hidden"> - </span><span class="title-sub">{{ sub }}</span>
      }
    </h1>
    <ng-content />
  `,
  styles: `
    :host {
      display: grid;
      align-content: end;
      gap: 1.5rem;
      padding: 3rem;
      background:
        repeating-linear-gradient(0deg, transparent 0 79px, var(--sea-line) 79px 80px),
        repeating-linear-gradient(90deg, transparent 0 79px, var(--sea-line) 79px 80px), var(--sea);
      border-right: 3px double var(--ink);
    }

    .title {
      margin: 0;
    }

    .title-main {
      display: block;
      font: 600 clamp(3.5rem, 9vw, 7rem) / 0.9 var(--serif);
      letter-spacing: -0.02em;
    }

    .title-sub {
      display: block;
      margin-top: 0.6rem;
      font: italic 400 1.6rem var(--serif);
      color: var(--magenta);
    }

    /* Logo-Animation (F-01): Titel taucht auf, Untertitel folgt; ohne bei reduzierter Bewegung */
    @media (prefers-reduced-motion: no-preference) {
      .title-main {
        animation: rise 700ms var(--ease-out) both;
      }

      .title-sub {
        animation: rise 700ms 250ms var(--ease-out) both;
      }
    }

    @keyframes rise {
      from {
        opacity: 0;
        transform: translateY(0.6rem);
      }
    }

    @media (max-width: 62.5rem) {
      :host {
        padding: 2rem 1.5rem;
        border-right: 0;
        border-bottom: 3px double var(--ink);
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TitleHead {
  readonly main = APP_NAME.split(' - ')[0];
  readonly sub = APP_NAME.split(' - ').slice(1).join(' - ');
}
