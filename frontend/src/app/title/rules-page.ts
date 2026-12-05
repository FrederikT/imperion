import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/**
 * Spielregeln (F-02): eigene, kurze Fassung von `docs/requirements/GAME_RULES.md` statt einer externen Anleitung (S-6).
 * Werte in Klammern sind Optionen, die im Setup bzw. in der Lobby gewählt werden.
 */
@Component({
  selector: 'app-rules-page',
  imports: [RouterLink],
  templateUrl: './rules-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RulesPage {
  readonly startUnits = [
    { players: 2, units: 40 },
    { players: 3, units: 35 },
    { players: 4, units: 30 },
    { players: 5, units: 25 },
    { players: 6, units: 20 },
  ];

  readonly continents = [
    { name: 'Nordamerika', bonus: 5 },
    { name: 'Südamerika', bonus: 2 },
    { name: 'Europa', bonus: 5 },
    { name: 'Afrika', bonus: 3 },
    { name: 'Asien', bonus: 7 },
    { name: 'Australien', bonus: 2 },
  ];
}
