import {
  ChangeDetectionStrategy,
  Component,
  OnDestroy,
  OnInit,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { GameClient } from '../core/game-client';
import { MapData, MapDataService } from '../core/map-data';
import { GamePhase } from '../core/protocol';
import { TokenStore } from '../core/token-store';
import { PatternDefs } from '../map/pattern-defs';
import { WorldMap, playerPattern, playerSymbol } from '../map/world-map';

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export const PHASE_LABELS: Record<GamePhase, string> = {
  initialPlacement: 'Startaufstellung',
  reinforce: 'Verstärken',
  attack: 'Angreifen',
  occupy: 'Nachrücken',
  fortify: 'Bewegen',
  forcedTrade: 'Pflichttausch',
  gameOver: 'Spielende',
};

/** Partie-Seite: bindet sich mit den gespeicherten Tokens an die Partie. Karte und Aktionen folgen in 7.8b/7.8c. */
@Component({
  selector: 'app-game-page',
  imports: [RouterLink, WorldMap, PatternDefs],
  templateUrl: './game-page.html',
  styleUrl: './game-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GamePage implements OnInit, OnDestroy {
  protected readonly client = inject(GameClient);
  private readonly tokens = inject(TokenStore);
  private readonly maps = inject(MapDataService);

  /** Routenparameter `:id` (withComponentInputBinding). */
  readonly id = input.required<string>();

  readonly mapData = signal<MapData | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly view = this.client.view;
  readonly phaseLabel = computed(() => {
    const v = this.view();
    return v ? PHASE_LABELS[v.phase] : '';
  });

  private destroyed = false;

  readonly connectionLabel = computed(
    () =>
      ({
        connected: '',
        connecting: 'Verbinde …',
        reconnecting: 'Verbindung unterbrochen, verbinde neu …',
        disconnected: 'Keine Verbindung zum Server.',
      })[this.client.state()],
  );

  async ngOnInit(): Promise<void> {
    if (!GUID.test(this.id())) {
      this.loadError.set('Partie nicht gefunden.');
      return;
    }
    try {
      this.mapData.set(await this.maps.load());
      if (this.destroyed) {
        return;
      }
      const tokens = this.tokens.load(this.id());
      if (tokens.length === 0) {
        this.loadError.set('Für diese Partie liegen auf diesem Gerät keine Zugangsdaten vor.');
        return;
      }
      const attached = await this.client.attach(this.id(), tokens);
      if (!attached.ok) {
        this.loadError.set(
          attached.errorCode === 'session.unknownGame'
            ? 'Partie nicht gefunden.'
            : 'Kein Zugriff auf diese Partie.',
        );
      }
    } catch {
      this.loadError.set('Keine Verbindung zum Server.');
    }
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    void this.client.disconnect();
  }

  /** Fokussiertes bzw. überfahrenes Land für die Infozeile (UI_DESIGN §2: unten mittig). */
  readonly focusedTerritory = signal<string | null>(null);

  readonly focusedInfo = computed(() => {
    const id = this.focusedTerritory();
    const v = this.view();
    const data = this.mapData();
    if (!id || !v || !data) {
      return null;
    }
    const t = v.territories.find((x) => x.id === id);
    const owner = v.players.find((p) => p.id === t?.owner);
    const continent = data.map.logic.territories.find((x) => x.id === id)?.continent ?? '';
    return {
      name: data.territoryName(id),
      continent: data.continentName(continent),
      owner: owner ? `${owner.name} (${data.colorName(owner.colorId)})` : '–',
      armies: t?.armies ?? 0,
    };
  });

  /** Legende: Symbol und Muster je Sitz wie auf der Karte (Unterscheidung ohne Farbe, UI_DESIGN §4). */
  readonly symbol = playerSymbol;
  readonly pattern = playerPattern;
  readonly patternName: Record<string, string> = {
    'p-none': 'ohne Muster',
    'p-stripes': 'Streifen',
    'p-dots': 'Punkte',
    'p-cross': 'Kreuze',
    'p-grid': 'Gitter',
    'p-wave': 'Wellen',
  };

  colorHex(colorId: number): string {
    return this.mapData()?.color(colorId)?.hex ?? '#888888';
  }
}
