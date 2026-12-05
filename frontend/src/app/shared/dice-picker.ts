import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { DICE_COLORS, DICE_PATTERNS, DicePattern, diceLook, diceStyle } from '../core/dice-style';

/**
 * Auswahl von Würfelfarbe und -muster (F-67) für Setup und Lobby. „Standard“ in beiden Listen ergibt `null`
 * (Spielerfarbe mit Kartenmuster); sonst wird der jeweils andere Teil aus dem aktuellen Aussehen übernommen.
 */
@Component({
  selector: 'app-dice-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span
      class="die-preview"
      aria-hidden="true"
      [attr.data-pattern]="look().pattern"
      [style.--face]="look().face"
      [style.--pip]="look().pip"
      ><i></i
    ></span>
    <select
      [attr.aria-label]="'Würfelfarbe von ' + label()"
      (change)="setColor($any($event.target).value)"
    >
      <option value="" [selected]="!custom()">Würfelfarbe: wie Spieler</option>
      @for (c of colors; track c[0]) {
        <option [value]="c[0]" [selected]="custom() && look().face === c[0]">
          Würfelfarbe: {{ c[1] }}
        </option>
      }
    </select>
    <select
      [attr.aria-label]="'Würfelmuster von ' + label()"
      (change)="setPattern($any($event.target).value)"
    >
      <option value="" [selected]="!custom()">Würfelmuster: wie Karte</option>
      @for (p of patterns; track p[0]) {
        <option [value]="p[0]" [selected]="custom() && look().pattern === p[0]">
          Würfelmuster: {{ p[1] }}
        </option>
      }
    </select>
  `,
  styles: `
    :host {
      display: inline-flex;
      align-items: center;
      gap: 0.4rem;
      flex-wrap: wrap;
    }
    .die-preview {
      display: inline-grid;
      place-items: center;
      width: 1.6rem;
      aspect-ratio: 1;
      border-radius: 4px;
      border: 1.5px solid var(--ink);
      background: var(--face);
    }
    .die-preview[data-pattern='stripes'] {
      background: repeating-linear-gradient(
        45deg,
        var(--face) 0 3px,
        color-mix(in srgb, var(--pip) 25%, var(--face)) 3px 5px
      );
    }
    .die-preview[data-pattern='dots'] {
      background: radial-gradient(
          color-mix(in srgb, var(--pip) 30%, var(--face)) 1px,
          var(--face) 1.5px
        )
        0 0 / 5px 5px;
    }
    .die-preview[data-pattern='metal'] {
      background: linear-gradient(
        135deg,
        color-mix(in srgb, #fff 35%, var(--face)),
        var(--face),
        color-mix(in srgb, #000 25%, var(--face))
      );
    }
    i {
      width: 0.4rem;
      aspect-ratio: 1;
      border-radius: 50%;
      background: var(--pip);
    }
  `,
})
export class DicePicker {
  /** Gespeicherter Stil, `null` = Standard. */
  readonly value = input<string | null | undefined>(null);
  readonly seat = input.required<number>();
  readonly colorId = input.required<number>();
  /** Kartenmuster des Sitzes (E-44) für „wie Karte“ */
  readonly mapPattern = input<string | null | undefined>(null);
  /** Name für die Beschriftung der Auswahllisten. */
  readonly label = input.required<string>();
  readonly changed = output<string | null>();

  readonly colors = DICE_COLORS;
  readonly patterns = DICE_PATTERNS;
  readonly look = computed(() =>
    diceLook(this.value(), this.seat(), this.colorId(), this.mapPattern()),
  );
  readonly custom = computed(() => !!this.value());

  setColor(face: string): void {
    this.changed.emit(face ? diceStyle(this.look().pattern, face) : null);
  }

  setPattern(pattern: string): void {
    this.changed.emit(pattern ? diceStyle(pattern as DicePattern, this.look().face) : null);
  }
}
