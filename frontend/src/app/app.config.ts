import { ApplicationConfig, inject, provideBrowserGlobalErrorListeners } from '@angular/core';
import {
  provideRouter,
  withComponentInputBinding,
  withInMemoryScrolling,
  withViewTransitions,
} from '@angular/router';
import { SettingsService } from './core/settings';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(
      routes,
      withComponentInputBinding(),
      // Sprunglinks der Regelseite (F-02)
      withInMemoryScrolling({ anchorScrolling: 'enabled' }),
      // Bildschirmübergänge (F-32): Überblenden per View Transitions API, wo der Browser sie kann; ohne bei reduzierter
      // Bewegung (System oder Einstellung) und ohne beim ersten Laden
      withViewTransitions({
        skipInitialTransition: true,
        // Auch Sprunglinks innerhalb einer Seite (z. B. /rules#karten) ohne Übergang (Review #55). Das vorzeitige
        // skipTransition() lehnt `ready` ab; Angular fängt das ab und meldet es nur im Entwicklungsmodus.
        onViewTransitionCreated: ({ transition, from, to }) => {
          const samePage = from.firstChild?.routeConfig === to.firstChild?.routeConfig;
          if (samePage || inject(SettingsService).reducedMotion()) {
            transition.skipTransition();
          }
        },
      }),
    ),
  ],
};
