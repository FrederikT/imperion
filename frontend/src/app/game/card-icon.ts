import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { CardSymbol } from '../core/map-data';

/**
 * Eigenes Kartensymbol als SVG im Template (UI_ALTERNATIVEN §3.9: kein Asset, keine Legacy-Grafik): Infanterie als
 * Figur, Kavallerie als Hufeisen, Artillerie als Kanone, Joker als Stern. Rein dekorativ, der Name steht daneben.
 */
@Component({
  selector: 'app-card-icon',
  template: `
    <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
      @switch (symbol()) {
        @case ('infantry') {
          <circle cx="12" cy="5" r="3" />
          <path d="M7 22v-8l-2-1 2-4h10l2 4-2 1v8h-3v-6h-4v6z" />
        }
        @case ('cavalry') {
          <path d="M6 21V11a6 6 0 0 1 12 0v10h-3.5V11a2.5 2.5 0 0 0-5 0v10z" fill-rule="evenodd" />
          <circle cx="7.7" cy="16" r="0.9" class="hole" />
          <circle cx="16.3" cy="16" r="0.9" class="hole" />
        }
        @case ('artillery') {
          <path d="M3 13.5 18 7l1.5 3.5L4.5 17z" />
          <circle cx="8" cy="18" r="3.5" />
          <circle cx="8" cy="18" r="1.2" class="hole" />
        }
        @default {
          <path d="m12 2 2.9 6.6 7.1.6-5.4 4.7 1.6 7L12 17.2 5.8 20.9l1.6-7L2 9.2l7.1-.6z" />
        }
      }
    </svg>
  `,
  styles: `
    :host {
      display: inline-block;
      width: 1.5rem;
      height: 1.5rem;
    }
    svg {
      width: 100%;
      height: 100%;
      fill: currentColor;
    }
    .hole {
      fill: var(--card);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CardIcon {
  readonly symbol = input<CardSymbol | undefined>(undefined);
}
