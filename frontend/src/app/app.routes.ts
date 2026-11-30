import { Routes } from '@angular/router';
import { APP_NAME } from './core/app-name';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./setup/setup-page').then((m) => m.SetupPage),
    title: `${APP_NAME} – Neue Partie`,
  },
  {
    path: 'online',
    loadComponent: () => import('./online/online-page').then((m) => m.OnlinePage),
    title: `${APP_NAME} – Online spielen`,
  },
  {
    path: 'lobby/:id',
    loadComponent: () => import('./online/lobby-page').then((m) => m.LobbyPage),
    title: `${APP_NAME} – Lobby`,
  },
  {
    path: 'game/:id',
    loadComponent: () => import('./game/game-page').then((m) => m.GamePage),
    title: `${APP_NAME} – Partie`,
  },
  { path: '**', redirectTo: '' },
];
