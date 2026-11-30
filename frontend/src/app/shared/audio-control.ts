import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { AudioService } from '../core/audio';
import { SettingsService } from '../core/settings';

/**
 * Mediaplayer (F-34): Musik an/aus; Lautstärke in den Einstellungen. Außerhalb der Partie fest unten links, in der
 * Partie in der Kopfzeile (`inline`), damit er nichts verdeckt und mit ihr `inert` wird (Review #54).
 */
@Component({
  selector: 'app-audio-control',
  template: `
    <button
      type="button"
      [class]="inline() ? 'audio-inline' : 'audio-control'"
      [attr.aria-pressed]="musicOn()"
      (click)="audio.toggleMusic()"
    >
      <span aria-hidden="true">♪</span> Musik
      {{ musicOn() ? 'an' : 'aus' }}
    </button>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AudioControl {
  readonly audio = inject(AudioService);
  private readonly settings = inject(SettingsService);
  readonly inline = input(false);
  /** Musik eingeschaltet und Ton freigegeben (vor der ersten Bedienung läuft nichts). */
  readonly musicOn = computed(() => this.settings.settings().music && this.audio.unlocked());
}
