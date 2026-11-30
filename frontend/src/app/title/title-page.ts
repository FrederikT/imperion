import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SavedGame, TokenStore } from '../core/token-store';
import { TitleHead } from '../shared/title-head';

/** Titelbildschirm (F-01, UI_DESIGN §1): Menü und die eigenen Partien dieses Geräts (F-37). */
@Component({
  selector: 'app-title-page',
  imports: [RouterLink, TitleHead],
  templateUrl: './title-page.html',
  styleUrl: './title-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TitlePage {
  private readonly tokens = inject(TokenStore);

  /** Eigene Partien auf diesem Gerät, neueste zuerst (F-37). */
  readonly savedGames = signal<SavedGame[]>(this.tokens.games());

  /** Partie auf diesem Gerät vergessen (die Partie selbst bleibt auf dem Server, bis sie aufgeräumt wird). */
  forget(gameId: string): void {
    this.tokens.forget(gameId);
    this.savedGames.set(this.tokens.games());
  }

  savedAt(game: SavedGame): string {
    if (!game.savedAt) {
      return 'früher gespeichert';
    }
    return new Date(game.savedAt).toLocaleString('de-DE', {
      dateStyle: 'short',
      timeStyle: 'short',
    });
  }
}
