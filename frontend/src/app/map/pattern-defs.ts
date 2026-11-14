import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/**
 * SVG-Muster je Sitz (UI_DESIGN §4) als eigenes, immer gerendertes Defs-SVG. Jedes Muster hat eine helle und eine
 * dunkle Linie, damit es auf jeder Spielerfarbe sichtbar ist. IDs: `<prefix><name>`, z. B. `p-stripes`.
 * Nicht `display: none`, weil Browser Muster aus ausgeblendeten SVGs nicht zeichnen.
 */
@Component({
  selector: 'app-pattern-defs',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true' },
  styles: `
    :host {
      position: absolute;
      width: 0;
      height: 0;
      overflow: hidden;
    }
  `,
  template: `
    <svg width="0" height="0" focusable="false">
      <defs>
        <pattern
          [attr.id]="prefix() + 'stripes'"
          width="10"
          height="10"
          patternUnits="userSpaceOnUse"
          patternTransform="rotate(45)"
        >
          <rect width="4" height="10" fill="rgba(255,255,255,0.55)" />
          <rect x="4" width="2" height="10" fill="rgba(0,0,0,0.55)" />
        </pattern>
        <pattern [attr.id]="prefix() + 'dots'" width="10" height="10" patternUnits="userSpaceOnUse">
          <circle cx="5" cy="5" r="2.6" fill="rgba(255,255,255,0.6)" />
          <circle cx="5" cy="5" r="1.4" fill="rgba(0,0,0,0.6)" />
        </pattern>
        <pattern
          [attr.id]="prefix() + 'cross'"
          width="12"
          height="12"
          patternUnits="userSpaceOnUse"
        >
          <path d="M0 0L12 12M12 0L0 12" stroke="rgba(255,255,255,0.6)" stroke-width="3" />
          <path d="M0 0L12 12M12 0L0 12" stroke="rgba(0,0,0,0.6)" stroke-width="1.2" />
        </pattern>
        <pattern [attr.id]="prefix() + 'grid'" width="11" height="11" patternUnits="userSpaceOnUse">
          <path d="M0 0H11M0 0V11" stroke="rgba(255,255,255,0.6)" stroke-width="3" />
          <path d="M0 0H11M0 0V11" stroke="rgba(0,0,0,0.6)" stroke-width="1.2" />
        </pattern>
        <pattern [attr.id]="prefix() + 'wave'" width="14" height="8" patternUnits="userSpaceOnUse">
          <path
            d="M0 4Q3.5 0 7 4T14 4"
            fill="none"
            stroke="rgba(255,255,255,0.6)"
            stroke-width="3"
          />
          <path d="M0 4Q3.5 0 7 4T14 4" fill="none" stroke="rgba(0,0,0,0.6)" stroke-width="1.2" />
        </pattern>
      </defs>
    </svg>
  `,
})
export class PatternDefs {
  /** Präfix der Muster-IDs; je Einbindung eindeutig wählen (IDs sind dokumentweit). */
  readonly prefix = input('p-');
}
