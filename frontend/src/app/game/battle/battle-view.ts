import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { DEFENSE_SECONDS } from '../defense-dialog';
import { MapData } from '../../core/map-data';
import { PlayerSummary, PlayerView } from '../../core/protocol';
import { onColor, playerColor } from '../../core/theme';
import { SettingsService } from '../../core/settings';
import { isNeutral, symbolOf } from '../../map/world-map';
import { maxAttackDice } from '../interaction';

/** Letzter Wurf dieses Kampfes (aus `diceRolled`, absteigend sortiert wie in der Engine). */
export interface BattleRoll {
  attacker: number[];
  defender: number[];
  attackerLosses: number;
  defenderLosses: number;
}

export type DieState = 'idle' | 'rolling' | 'win' | 'lose';

/** Dauer der Rollphase (Entwurf A: 900 ms); läuft mindestens so lange, auch wenn der Server schneller antwortet. */
export const ROLL_MS = 900;

/**
 * Ausgang je Würfelpaar: Der Angreifer gewinnt ein Paar nur mit der höheren Zahl, bei Gleichstand der Verteidiger
 * (GR-A-04). Ungepaarte Würfel bleiben ohne Wertung.
 */
export function pairOutcomes(roll: BattleRoll): { attacker: DieState[]; defender: DieState[] } {
  const pairs = Math.min(roll.attacker.length, roll.defender.length);
  const attackerWins = (i: number) => roll.attacker[i] > roll.defender[i];
  return {
    attacker: roll.attacker.map((_, i) =>
      i < pairs ? (attackerWins(i) ? 'win' : 'lose') : 'idle',
    ),
    defender: roll.defender.map((_, i) =>
      i < pairs ? (attackerWins(i) ? 'lose' : 'win') : 'idle',
    ),
  };
}

interface Side {
  role: 'attacker' | 'defender';
  label: string;
  land: string;
  owner: string;
  symbol: string;
  color: string;
  onColor: string;
  armies: number;
}

/**
 * Kampfansicht (Seekarte, Schritt 10.4, UI_ALTERNATIVEN §6): beide Länder mit Besitzer und Einheiten, Würfel mit
 * Rollphase und Wertung, Würfelzahl per Stepper, Nachrücken per Regler. „Würfeln“ sendet `attack`, das Ergebnis kommt
 * aus `diceRolled`; die Verteidigerwürfel wählt der Server (ADR-0005). „Rückzug“ hebt nur die Auswahl auf.
 */
@Component({
  selector: 'app-battle-view',
  templateUrl: './battle-view.html',
  styleUrl: './battle-view.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(keydown)': 'onKeydown($event)' },
})
export class BattleView {
  readonly view = input.required<PlayerView>();
  readonly data = input.required<MapData>();
  readonly from = input.required<string>();
  readonly to = input.required<string>();
  /** Letzter Wurf dieses Kampfes; `null` vor dem ersten Wurf. */
  readonly roll = input<BattleRoll | null>(null);
  readonly busy = input(false);
  /** GR-A-08: Der Verteidiger wählt gerade seine Würfel; statt der Bedienelemente erscheint ein Hinweis. */
  readonly waiting = input(false);
  readonly defenseSeconds = DEFENSE_SECONDS;
  /** Meldung zu einer abgelehnten Aktion; das Aktionsfeld liegt während des Kampfes unter dem Schleier. */
  readonly error = input<string | null>(null);
  /** Verteidiger nach der Eroberung (das Land gehört dann schon dem Angreifer); `null` = unbekannt. */
  readonly defenderId = input<number | null>(null);

  readonly attack = output<number>();
  readonly retreat = output<void>();
  readonly occupy = output<number>();

  readonly dice = signal(3);
  readonly count = signal(1);
  /** Rollphase sichtbar (der Knopf „Überspringen“ beendet sie). */
  readonly rolling = signal(false);

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly settings = inject(SettingsService);
  private rollStarted = 0;
  private destroyed = false;
  private rollTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      clearTimeout(this.rollTimer);
    });
    afterNextRender(() => this.focusFirst());
    // Der Knopfsatz wechselt (Würfeln → Überspringen → Noch einmal würfeln, Nachrücken): Fokus im Dialog halten
    effect(() => {
      this.rolling();
      this.conquered();
      this.exhausted();
      this.busy(); // „Würfeln“ ist währenddessen gesperrt und verliert den Fokus
      this.waiting(); // Hinweis statt Knöpfen: Fokus auf den Hinweis
      untracked(() =>
        setTimeout(() => {
          if (this.destroyed) {
            return;
          }
          const active = document.activeElement;
          if (!active || active === document.body || !active.isConnected) {
            this.focusFirst();
          }
        }),
      );
    });
    // Vorbelegung: maximale Würfel bzw. alle möglichen Einheiten zum Nachrücken
    // Beim Öffnen mit dem Maximum vorbelegen, danach nur begrenzen (Review #45)
    let preset = false;
    effect(() => {
      const max = Math.max(1, this.maxDice());
      untracked(() => {
        this.dice.update((d) => (preset ? Math.min(d, max) : max));
        preset = true;
      });
    });
    effect(() => {
      const o = this.view().occupation;
      if (o) {
        this.count.set(o.maxArmies);
      }
    });
    // Neuer Wurf oder Antwort ohne Wurf: Rollphase nach der Mindestdauer beenden
    effect(() => {
      this.roll();
      const busy = this.busy();
      untracked(() => {
        if (!this.rolling() || busy) {
          return;
        }
        clearTimeout(this.rollTimer);
        const rest = Math.max(0, ROLL_MS - (Date.now() - this.rollStarted));
        this.rollTimer = setTimeout(() => this.rolling.set(false), rest);
      });
    });
    // Verteidiger merken, solange das Ziel noch nicht erobert ist (danach gehört es dem Angreifer)
    effect(() => {
      if (!this.conquered()) {
        const owner = this.owner(this.to());
        untracked(() => this.lastDefender.set(owner));
      }
    });
  }

  private readonly lastDefender = signal<PlayerSummary | undefined>(undefined);
  private territory(id: string) {
    return this.view().territories.find((t) => t.id === id);
  }
  private owner(id: string) {
    return this.view().players.find((p) => p.id === this.territory(id)?.owner);
  }

  readonly conquered = computed(() => this.view().phase === 'occupy' && !!this.view().occupation);
  readonly maxDice = computed(() => maxAttackDice(this.view(), this.from()));
  /** Die Quelle hat nur noch eine Einheit: kein weiterer Angriff möglich. */
  readonly exhausted = computed(() => !this.conquered() && this.maxDice() < 1);

  readonly sides = computed<readonly [Side, Side]>(() => {
    const side = (role: Side['role'], id: string, p: PlayerSummary | undefined): Side => {
      const color = p && !isNeutral(p) ? playerColor(p.colorId) : playerColor(undefined);
      return {
        role,
        label: role === 'attacker' ? 'Angriff' : 'Verteidigung',
        land: this.data().territoryName(id),
        owner: p ? (isNeutral(p) ? 'Neutral' : p.name) : '–',
        symbol: symbolOf(p),
        color,
        onColor: onColor(color),
        armies: this.territory(id)?.armies ?? 0,
      };
    };
    // Nach der Eroberung gehört das Ziel schon dem Angreifer: Verteidiger aus dem Protokoll bzw. vom Kampfbeginn,
    // nach dem Neuladen ohne beides unbekannt („–“)
    const defender = this.conquered()
      ? (this.view().players.find((p) => p.id === this.defenderId()) ?? this.lastDefender())
      : this.owner(this.to());
    return [
      side('attacker', this.from(), this.owner(this.from())),
      side('defender', this.to(), defender),
    ];
  });

  readonly attackerDice = computed(() => this.diceOf('attacker'));
  readonly defenderDice = computed(() => this.diceOf('defender'));

  private diceOf(role: Side['role']): { value: number; state: DieState }[] {
    const roll = this.roll();
    if (this.rolling()) {
      // Während der Rollphase drehen neutrale Würfel; das Ergebnis erscheint erst danach (auch beim ersten Wurf)
      const n =
        role === 'attacker'
          ? (roll?.attacker.length ?? this.dice())
          : (roll?.defender.length ?? Math.min(2, this.territory(this.to())?.armies ?? 1));
      return Array.from({ length: n }, () => ({ value: 6, state: 'rolling' as const }));
    }
    if (!roll) {
      const n =
        role === 'attacker' ? this.dice() : Math.min(2, this.territory(this.to())?.armies ?? 1);
      return Array.from({ length: n }, () => ({ value: 6, state: 'idle' as const }));
    }
    const values = role === 'attacker' ? roll.attacker : roll.defender;
    const states = pairOutcomes(roll)[role];
    return values.map((value, i) => ({ value, state: states[i] }));
  }

  step(delta: number): void {
    this.dice.update((v) => Math.min(this.maxDice(), Math.max(1, v + delta)));
  }

  rollDice(): void {
    if (this.busy() || this.exhausted() || this.conquered()) {
      return;
    }
    this.rollStarted = Date.now();
    this.rolling.set(!this.settings.reducedMotion());
    this.attack.emit(this.dice());
  }

  skipRoll(): void {
    clearTimeout(this.rollTimer);
    this.rolling.set(false);
  }

  onCount(event: Event): void {
    this.count.set(Number((event.target as HTMLInputElement).value));
  }

  /** Escape = Rückzug (nicht beim Nachrücken, das ist Pflicht); Tab bleibt im Dialog. */
  onKeydown(event: KeyboardEvent): void {
    // Kein Rückzug, solange der Verteidiger wählt (GR-A-08): der Angriff ist schon gesendet
    if (event.key === 'Escape' && !this.conquered() && !this.waiting()) {
      event.preventDefault();
      this.retreat.emit();
    } else if (event.key === 'Tab') {
      const items = [
        ...this.host.nativeElement.querySelectorAll<HTMLElement>('button:not(:disabled), input'),
      ];
      if (items.length === 0) {
        return;
      }
      const first = items[0];
      const last = items[items.length - 1];
      if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last.focus();
      } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first.focus();
      }
    }
  }

  private focusFirst(): void {
    const root = this.host.nativeElement;
    (
      root.querySelector<HTMLElement>('.primary') ??
      root.querySelector<HTMLElement>('button') ??
      root.querySelector<HTMLElement>('.waiting')
    )?.focus();
  }
}
