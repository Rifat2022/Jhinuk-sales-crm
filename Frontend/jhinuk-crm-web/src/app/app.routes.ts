import { Routes } from '@angular/router';
import { authGuard, guestGuard, homeRedirectGuard } from './core/auth/auth.guards';
import { Shell } from './layout/shell';

export const routes: Routes = [
  { path: 'auth', canActivate: [guestGuard], loadChildren: () => import('./features/auth/auth.routes') },
  {
    path: '',
    component: Shell,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', canActivate: [homeRedirectGuard], children: [] },
      { path: 'crm', loadChildren: () => import('./features/crm/crm.routes') },
      { path: 'admin', loadChildren: () => import('./features/admin/admin.routes') },
      { path: 'profile', data: { title: 'My profile' }, loadComponent: () => import('./features/profile/pages/profile.page').then((m) => m.ProfilePage) },
      {
        path: 'notifications',
        data: { title: 'Notifications', back: true },
        loadComponent: () => import('./features/notifications/pages/notifications.page').then((m) => m.NotificationsPage),
      },
      { path: 'more', data: { title: 'More' }, loadComponent: () => import('./layout/more.page').then((m) => m.MorePage) },
      { path: 'forbidden', data: { title: 'No access' }, loadComponent: () => import('./layout/status.pages').then((m) => m.ForbiddenPage) },
      { path: '**', loadComponent: () => import('./layout/status.pages').then((m) => m.NotFoundPage) },
    ],
  },
];
