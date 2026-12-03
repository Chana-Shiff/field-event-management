import { Routes } from '@angular/router';
import { roleGuard } from './core/role.guard';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/login/login-page').then((m) => m.LoginPage) },
  {
    path: 'dispatcher',
    canActivate: [roleGuard('Dispatcher')],
    loadComponent: () => import('./features/dispatcher/dispatcher-page').then((m) => m.DispatcherPage),
  },
  {
    path: 'technician',
    canActivate: [roleGuard('Technician')],
    loadComponent: () => import('./features/technician/technician-page').then((m) => m.TechnicianPage),
  },
  { path: '**', redirectTo: 'login' },
];
