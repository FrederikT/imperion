import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { APP_NAME } from '../core/app-name';

interface Credit {
  work: string;
  author: string;
  authorUrl?: string;
  license: string;
  licenseUrl: string;
}

/**
 * Credits (F-56): Pflichtnennungen für CC-BY-Musik (Texte aus `assets/legacy/CREDITS.md`), Schriften und das
 * Legacy-Projekt. Muss vor dem Einbinden der Musik (F-33) bestehen.
 */
@Component({
  selector: 'app-credits-page',
  imports: [RouterLink],
  templateUrl: './credits-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CreditsPage {
  readonly appName = APP_NAME;

  readonly music: Credit[] = [
    {
      work: '„Mechanolith“ (Menü)',
      author: 'Kevin MacLeod',
      authorUrl: 'https://incompetech.com',
      license: 'Creative Commons: By Attribution 4.0',
      licenseUrl: 'https://creativecommons.org/licenses/by/4.0/',
    },
    {
      work: '„Final Battle of the Dark Wizards“ (Partie)',
      author: 'Kevin MacLeod',
      authorUrl: 'https://incompetech.com',
      license: 'Creative Commons: By Attribution 4.0',
      licenseUrl: 'https://creativecommons.org/licenses/by/4.0/',
    },
  ];

  readonly fonts: Credit[] = [
    {
      work: 'Spectral',
      author: 'Production Type',
      license: 'SIL Open Font License 1.1',
      licenseUrl: 'https://openfontlicense.org',
    },
    {
      work: 'Barlow Semi Condensed',
      author: 'Jeremy Tribby',
      license: 'SIL Open Font License 1.1',
      licenseUrl: 'https://openfontlicense.org',
    },
    {
      work: 'Uncial Antiqua',
      author: 'Brian J. Bonislawsky (Astigmatic)',
      license: 'SIL Open Font License 1.1',
      licenseUrl: 'https://openfontlicense.org',
    },
    {
      work: 'EB Garamond',
      author: 'The EB Garamond Project Authors',
      license: 'SIL Open Font License 1.1',
      licenseUrl: 'https://openfontlicense.org',
    },
  ];
}
