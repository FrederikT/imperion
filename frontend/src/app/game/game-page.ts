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
  imports: [RouterLink],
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

  async ngOnInit(): Promise<void> {
    try {
      this.mapData.set(await this.maps.load());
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
    void this.client.disconnect();
  }

  colorHex(colorId: number): string {
    return this.mapData()?.color(colorId)?.hex ?? '#888888';
  }
}
