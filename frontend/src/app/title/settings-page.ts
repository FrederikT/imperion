import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AudioService } from '../core/audio';
import { MotionSetting, SettingsService, ThemeSetting } from '../core/settings';
import { MAP_NAMES, MapId } from '../core/protocol';

/** Einstellungen (F-36): Musik, Klänge, Lautstärke, Animationen; gespeichert auf diesem Gerät. */
@Component({
  selector: 'app-settings-page',
  imports: [RouterLink],
  template: `
    <main class="doc-page">
      <header class="doc-head">
        <h1>Einstellungen</h1>
        <a routerLink="/">Zurück zum Titel</a>
      </header>

      <form class="panel settings" (submit)="$event.preventDefault()">
        <fieldset>
          <legend>Ton</legend>
          <label class="check">
            <input
              type="checkbox"
              [checked]="s().music"
              (change)="settings.update({ music: $any($event.target).checked })"
            />
            Musik
          </label>
          <label class="check">
            <input
              type="checkbox"
              [checked]="s().sounds"
              (change)="settings.update({ sounds: $any($event.target).checked })"
            />
            Klänge bei Knöpfen
          </label>
          <label class="volume">
            Lautstärke
            <input
              type="range"
              min="0"
              max="100"
              step="5"
              [value]="volumePercent()"
              [attr.aria-valuetext]="volumePercent() + ' Prozent'"
              (input)="settings.update({ volume: +$any($event.target).value / 100 })"
              (change)="audio.click()"
            />
            <output>{{ volumePercent() }} %</output>
          </label>
          <p class="hint">Ton startet erst nach der ersten Bedienung der Seite.</p>
        </fieldset>

        <fieldset aria-describedby="map-hint">
          <legend>Karte</legend>
          @for (o of mapOptions; track o[0]) {
            <label class="check">
              <input
                type="radio"
                name="map"
                [value]="o[0]"
                [checked]="s().map === o[0]"
                (change)="settings.update({ map: o[0] })"
              />
              {{ o[1] }}
            </label>
          }
          <p id="map-hint" class="hint">
            Bestimmt den Stil der Menüs und die Vorauswahl für neue Partien. Eine laufende Partie
            zeigt immer den Stil ihrer Karte.
          </p>
        </fieldset>

        <fieldset>
          <legend>Darstellung</legend>
          @for (o of themeOptions; track o.value) {
            <label class="check">
              <input
                type="radio"
                name="theme"
                [value]="o.value"
                [checked]="s().theme === o.value"
                (change)="settings.update({ theme: o.value })"
              />
              {{ o.label }}
            </label>
          }
        </fieldset>

        <fieldset>
          <legend>Animationen</legend>
          @for (o of motionOptions; track o.value) {
            <label class="check">
              <input
                type="radio"
                name="motion"
                [value]="o.value"
                [checked]="s().motion === o.value"
                (change)="settings.update({ motion: o.value })"
              />
              {{ o.label }}
            </label>
          }
        </fieldset>

        <p class="hint">Sprache: Deutsch.</p>
      </form>
    </main>
  `,
  styles: `
    .settings {
      display: grid;
      gap: 1rem;
    }

    fieldset {
      display: grid;
      gap: 0.5rem;
      margin: 0;
      border: 1px solid var(--rule);
    }

    legend {
      padding: 0 0.4rem;
      font: 600 1.1rem var(--serif);
    }

    .check {
      display: flex;
      align-items: center;
      gap: 0.5rem;
    }

    .volume {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.6rem;

      output {
        min-width: 3.5rem;
        font-variant-numeric: tabular-nums;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage {
  readonly settings = inject(SettingsService);
  readonly audio = inject(AudioService);
  readonly s = this.settings.settings;
  readonly volumePercent = computed(() => Math.round(this.s().volume * 100));

  readonly mapOptions = Object.entries(MAP_NAMES) as [MapId, string][];

  readonly themeOptions: { value: ThemeSetting; label: string }[] = [
    { value: 'system', label: 'Wie im System eingestellt' },
    { value: 'light', label: 'Hell' },
    { value: 'dark', label: 'Dunkel' },
  ];

  readonly motionOptions: { value: MotionSetting; label: string }[] = [
    { value: 'system', label: 'Wie im System eingestellt' },
    { value: 'reduce', label: 'Reduziert (keine Bewegung)' },
  ];
}
