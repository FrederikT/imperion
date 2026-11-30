import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';

/** Sichtbarkeit der Ansage (Entwurf A: 1,7 s). */
export const BANNER_MS = 1700;

/**
 * Ansage bei Phasen- und Zugwechsel (Seekarte, Schritt 10.4): Kartusche fährt vom oberen Kartenrand ein. Rein
 * dekorativ (`aria-hidden`); angesagt wird über die Live-Region der Seite, sonst läse ein Screenreader doppelt.
 */
@Component({
  selector: 'app-phase-banner',
  template: `
    <div
      class="banner"
      [class.show]="visible()"
      [style.--c]="announce()?.color ?? 'var(--ink)'"
      aria-hidden="true"
    >
      <span class="p-token" [style.--on-c]="announce()?.onColor">{{ announce()?.symbol }}</span>
      <span class="banner-text">{{ announce()?.text }}</span>
    </div>
  `,
  styles: `
    .banner {
      position: absolute;
      top: 9px;
      left: 50%;
      display: flex;
      align-items: center;
      gap: 0.8rem;
      padding: 0.5rem 1.4rem 0.6rem;
      color: var(--ink);
      background: var(--paper);
      border: 1.5px solid var(--ink);
      border-top: 0;
      box-shadow: inset 0 -4px 0 var(--c);
      transform: translate(-50%, -110%);
      visibility: hidden;
      transition:
        transform var(--t-mid) var(--ease-out),
        visibility 0s var(--t-mid);
      pointer-events: none;
    }
    .banner.show {
      transform: translate(-50%, 0);
      visibility: visible;
      transition-delay: 0s;
    }
    .banner-text {
      font: 600 1.5rem/1 var(--serif);
      white-space: nowrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PhaseBanner {
  /** Ansage; jedes neue Objekt blendet sie für {@link BANNER_MS} ein (auch bei gleichem Text), `null` blendet aus. */
  readonly announce = input<{
    text: string;
    symbol: string;
    color: string;
    onColor: string;
  } | null>(null);

  readonly visible = signal(false);

  constructor() {
    let timer: ReturnType<typeof setTimeout> | undefined;
    inject(DestroyRef).onDestroy(() => clearTimeout(timer));
    effect(() => {
      const announce = this.announce();
      untracked(() => {
        clearTimeout(timer);
        this.visible.set(!!announce);
        if (announce) {
          timer = setTimeout(() => this.visible.set(false), BANNER_MS);
        }
      });
    });
  }
}
