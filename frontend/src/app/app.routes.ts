import { Routes } from '@angular/router';
import { APP_NAME } from './core/app-name';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./setup/setup-page').then((m) => m.SetupPage),
    title: `${APP_NAME} – Neue Partie`,
  },
  {
    path: 'game/:id',
    loadComponent: () => import('./game/game-page').then((m) => m.GamePage),
    title: `${APP_NAME} – Partie`,
  },
  { path: '**', redirectTo: '' },
];
