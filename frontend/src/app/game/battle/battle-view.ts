import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  InjectionToken,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import type { DieSpec } from './dice-3d';
import { DiceLook, diceLook } from '../../core/dice-style';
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

/** Bühne der 3D-Würfel (F-66); `play` endet, wenn alle Würfel liegen oder `stop` gerufen wurde. */
export interface Dice3d {
  play(dice: readonly DieSpec[]): Promise<void>;
  stop(): void;
  dispose(): void;
}

/**
 * Erzeugt die 3D-Würfel erst beim ersten Wurf; three.js und cannon-es liegen in einem eigenen Chunk. Ohne WebGL2 oder
 * bei einem Fehler `null`: Dann bleibt die 2D-Rollphase.
 */
export const DICE_3D = new InjectionToken<(canvas: HTMLCanvasElement) => Promise<Dice3d | null>>(
  'DICE_3D',
  {
    factory: () => async (canvas) => {
      if (typeof WebGL2RenderingContext === 'undefined') {
        return null;
      }
      try {
        const { DiceScene } = await import('./dice-3d');
        return new DiceScene(canvas);
      } catch {
        return null;
      }
    },
  },
);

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
  dice: DiceLook;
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
  /**
   * Zuschaumodus (E-53): fremder Kampf oder eigene Verteidigung. Jeder neue Wurf rollt als 3D-Würfel; statt der
   * Bedienelemente nur „Schließen“. Kein Fokuswechsel und kein Abdunkeln, damit Chat und Karte bedienbar bleiben.
   */
  readonly watch = input(false);

  readonly attack = output<number>();
  readonly retreat = output<void>();
  readonly occupy = output<number>();

  readonly dice = signal(3);
  readonly count = signal(1);
  /** Rollphase sichtbar (der Knopf „Überspringen“ beendet sie). */
  readonly rolling = signal(false);
  /** Die 3D-Würfel rollen über den Dialog; die 2D-Würfel sind so lange ausgeblendet. */
  readonly rolling3d = signal(false);

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly settings = inject(SettingsService);
  private readonly createDice3d = inject(DICE_3D);
  private readonly canvas3d = viewChild<ElementRef<HTMLCanvasElement>>('dice3d');
  private dice3d: Promise<Dice3d | null> | undefined;
  /** Wurf vor dem Klick auf „Würfeln“: Ein anderer Wurf ist die Antwort des Servers. */
  private rollAtClick: BattleRoll | null = null;
  /** Bereits abgespielter Wurf; der Effekt läuft auch bei späteren Änderungen von `busy` erneut. */
  private rollShown: BattleRoll | null = null;
  /** Zählt Würfe; ein älterer 3D-Wurf (z. B. nach „Überspringen“ während des Ladens) endet ohne Wirkung. */
  private rollId = 0;
  private rollStarted = 0;
  private destroyed = false;
  private rollTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      clearTimeout(this.rollTimer);
      void this.dice3d?.then((d) => d?.dispose());
    });
    afterNextRender(() => {
      if (!this.watch()) {
        this.focusFirst();
      }
    });
    // Der Knopfsatz wechselt (Würfeln → Überspringen → Noch einmal würfeln, Nachrücken): Fokus im Dialog halten
    effect(() => {
      this.rolling();
      this.conquered();
      this.exhausted();
      this.busy(); // „Würfeln“ ist währenddessen gesperrt und verliert den Fokus
      this.waiting(); // Hinweis statt Knöpfen: Fokus auf den Hinweis
      untracked(() =>
        setTimeout(() => {
          if (this.destroyed || this.watch()) {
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
    // Neuer Wurf: 3D-Würfel abspielen; ohne 3D oder bei einer Antwort ohne Wurf Rollphase nach der Mindestdauer beenden
    effect(() => {
      const roll = this.roll();
      const busy = this.busy();
      untracked(() => {
        // Zuschaumodus: Jeder neue Wurf startet die Rollphase selbst (kein Klick auf „Würfeln“)
        if (this.watch() && roll && roll !== this.rollShown && !this.rolling()) {
          this.rollStarted = Date.now();
          this.rolling.set(!this.settings.reducedMotion());
        }
        if (!this.rolling() || busy) {
          return;
        }
        if (roll && roll !== this.rollAtClick) {
          if (roll !== this.rollShown) {
            this.rollShown = roll;
            void this.play3d(roll);
          }
        } else {
          this.endRollingSoon();
        }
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
  /** Zuschaumodus: Das Ziel gehört schon dem Angreifer (Review #105). */
  readonly watchedConquest = computed(
    () => this.watch() && this.territory(this.to())?.owner === this.territory(this.from())?.owner,
  );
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
        dice:
          p && !isNeutral(p)
            ? diceLook(p.dice, p.id, p.colorId, p.pattern)
            : { pattern: 'solid', face: color, pip: onColor(color) },
      };
    };
    // Nach der Eroberung gehört das Ziel schon dem Angreifer: Verteidiger aus dem Protokoll bzw. vom Kampfbeginn,
    // nach dem Neuladen ohne beides unbekannt („–“)
    const defender =
      this.conquered() || this.watch()
        ? (this.view().players.find((p) => p.id === this.defenderId()) ?? this.lastDefender())
        : this.owner(this.to());
    return [
      side('attacker', this.from(), this.owner(this.from())),
      side('defender', this.to(), defender),
    ];
  });

  /** Ansage für Screenreader; im Zuschaumodus auch das Ergebnis, weil der Dialog den Fokus nicht nimmt. */
  readonly status = computed(() => {
    const r = this.roll();
    if (this.waiting()) {
      return 'Der Verteidiger wählt seine Würfel.';
    }
    if (!this.watch() || this.rolling() || !r) {
      return '';
    }
    const [a, d] = this.sides();
    const taken = this.watchedConquest() ? ` ${d.land} ist erobert.` : '';
    return `${a.land} gegen ${d.land}: Verluste Angriff ${r.attackerLosses}, Verteidigung ${r.defenderLosses}.${taken}`;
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
    this.rollAtClick = this.roll();
    this.rolling.set(!this.settings.reducedMotion());
    this.attack.emit(this.dice());
  }

  skipRoll(): void {
    clearTimeout(this.rollTimer);
    this.rollId++;
    void this.dice3d?.then((d) => d?.stop());
    this.rolling3d.set(false);
    this.rolling.set(false);
  }

  private endRollingSoon(): void {
    clearTimeout(this.rollTimer);
    const rest = Math.max(0, ROLL_MS - (Date.now() - this.rollStarted));
    this.rollTimer = setTimeout(() => this.rolling.set(false), rest);
  }

  private async play3d(roll: BattleRoll): Promise<void> {
    clearTimeout(this.rollTimer);
    const id = ++this.rollId;
    const canvas = this.canvas3d()?.nativeElement;
    this.dice3d ??= canvas ? this.createDice3d(canvas) : Promise.resolve(null);
    const dice3d = await this.dice3d;
    if (this.destroyed || id !== this.rollId) {
      return;
    }
    if (!dice3d) {
      this.endRollingSoon();
      return;
    }
    // Würfelstil des jeweiligen Besitzers (F-67); Standard ist Spielerfarbe mit Kartenmuster
    const [attacker, defender] = this.sides().map((s) => s.dice);
    this.rolling3d.set(true);
    try {
      await dice3d.play([
        ...roll.attacker.map((value) => ({ value, from: 'left' as const, ...attacker })),
        ...roll.defender.map((value) => ({ value, from: 'right' as const, ...defender })),
      ]);
    } catch {
      // Darstellung fehlgeschlagen: Ergebnis wie ohne 3D zeigen
    } finally {
      if (id === this.rollId && !this.destroyed) {
        this.rolling3d.set(false);
        this.rolling.set(false);
      }
    }
  }

  onCount(event: Event): void {
    this.count.set(Number((event.target as HTMLInputElement).value));
  }

  /** Escape = Rückzug (nicht beim Nachrücken, das ist Pflicht); Tab bleibt im Dialog. */
  onKeydown(event: KeyboardEvent): void {
    // Kein Rückzug, solange der Verteidiger wählt (GR-A-08): der Angriff ist schon gesendet
    if (event.key === 'Escape' && (this.watch() || (!this.conquered() && !this.waiting()))) {
      event.preventDefault();
      this.retreat.emit();
    } else if (event.key === 'Tab' && !this.watch()) {
      // Zuschaumodus ist nicht modal: Tab verlässt den Dialog (Review #105)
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
