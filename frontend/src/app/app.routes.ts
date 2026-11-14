import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./setup/setup-page').then((m) => m.SetupPage),
    title: 'CONQUER – Neue Partie',
  },
  {
    path: 'game/:id',
    loadComponent: () => import('./game/game-page').then((m) => m.GamePage),
    title: 'CONQUER – Partie',
  },
  { path: '**', redirectTo: '' },
];
