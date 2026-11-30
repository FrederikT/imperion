import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AudioService } from '../core/audio';
import { SettingsService } from '../core/settings';

/** Mediaplayer (F-34): Musik an/aus, immer erreichbar; Lautstärke in den Einstellungen. */
@Component({
  selector: 'app-audio-control',
  template: `
    <button
      type="button"
      class="audio-control"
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
  readonly musicOn = computed(() => this.settings.settings().music);
}
