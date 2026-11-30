import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { AudioService } from './core/audio';
import { AudioControl } from './shared/audio-control';

@Component({
  imports: [RouterOutlet, AudioControl],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  constructor() {
    inject(AudioService).start(inject(Router));
  }
}
