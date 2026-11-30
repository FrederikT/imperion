import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  inject,
  signal,
} from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MapData, MapDataService } from '../core/map-data';
import { LobbyClient, LobbySummary, lobbyErrorText } from '../core/lobby-client';
import { MAX_NAME_LENGTH } from '../setup/setup-page';

/** Abstand der Aktualisierung der Lobby-Liste (F-04). */
export const LIST_REFRESH_MS = 5000;

/**
 * Online spielen (M4, F-03 … F-05): Lobby anlegen, per Einladungscode beitreten oder eine offene Lobby aus der Liste
 * wählen. Danach geht es in die Lobby-Ansicht.
 */
@Component({
  selector: 'app-online-page',
  imports: [RouterLink],
  templateUrl: './online-page.html',
  styleUrl: './online-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OnlinePage implements OnInit {
  private readonly lobbies = inject(LobbyClient);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly maps = inject(MapDataService);

  readonly maxName = MAX_NAME_LENGTH;
  readonly colorIds = [1, 2, 3, 4, 5, 6];
  readonly mapData = signal<MapData | null>(null);
  readonly name = signal('');
  readonly colorId = signal(1);
  readonly listed = signal(true);
  readonly code = signal('');
  readonly open = signal<LobbySummary[]>([]);
  readonly error = signal<string | null>(null);
  readonly busy = signal(false);

  constructor() {
    const timer = setInterval(() => void this.refresh(), LIST_REFRESH_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  ngOnInit(): void {
    this.maps
      .load()
      .then((data) => this.mapData.set(data))
      .catch(() => undefined);
    void this.refresh();
  }

  colorName(colorId: number): string {
    return this.mapData()?.colorName(colorId) ?? `Farbe ${colorId}`;
  }

  async refresh(): Promise<void> {
    try {
      this.open.set(await this.lobbies.list());
    } catch {
      // Liste ist eine Annehmlichkeit; Beitritt per Code geht weiter
    }
  }

  async create(): Promise<void> {
    await this.run(() => this.lobbies.create(this.name().trim(), this.colorId(), this.listed()));
  }

  async join(code = this.code()): Promise<void> {
    await this.run(() => this.lobbies.join(code.trim(), this.name().trim()));
  }

  private async run(
    call: () => Promise<{ ok: boolean; errorCode: string | null; lobby: { id: string } | null }>,
  ) {
    if (!this.name().trim()) {
      this.error.set(lobbyErrorText('lobby.invalidName'));
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      const r = await call();
      if (r.ok && r.lobby) {
        // Seed für E2E-Tests weiterreichen (nur wirksam, wenn der Server feste Seeds erlaubt)
        const seed = this.route.snapshot.queryParamMap.get('seed');
        await this.router.navigate(['/lobby', r.lobby.id], {
          queryParams: seed ? { seed } : {},
        });
      } else {
        this.error.set(lobbyErrorText(r.errorCode));
      }
    } catch {
      this.error.set('Keine Verbindung zum Server.');
    } finally {
      this.busy.set(false);
    }
  }
}
