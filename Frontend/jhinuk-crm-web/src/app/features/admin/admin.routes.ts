import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/auth/auth.guards';
import { P } from '../../core/auth/permissions';

export default [
  { path: '', pathMatch: 'full', redirectTo: 'users' },
  {
    path: 'users',
    canActivate: [permissionGuard],
    data: { permission: P.usersView, title: 'Users' },
    loadComponent: () => import('./pages/users-list.page').then((m) => m.UsersListPage),
  },
  {
    path: 'users/new',
    canActivate: [permissionGuard],
    data: { permission: P.usersCreate, title: 'New user', back: true },
    loadComponent: () => import('./pages/user-create.page').then((m) => m.UserCreatePage),
  },
  {
    path: 'users/:id',
    canActivate: [permissionGuard],
    data: { permission: P.usersView, title: 'User', back: true },
    loadComponent: () => import('./pages/user-detail.page').then((m) => m.UserDetailPage),
  },
  {
    path: 'roles',
    canActivate: [permissionGuard],
    data: { permission: P.rolesView, title: 'Roles & permissions' },
    loadComponent: () => import('./pages/roles.page').then((m) => m.RolesPage),
  },
  {
    path: 'login-activity',
    canActivate: [permissionGuard],
    data: { permission: P.usersSessions, title: 'Login activity' },
    loadComponent: () => import('./pages/login-activity.page').then((m) => m.LoginActivityPage),
  },
  {
    path: 'modules',
    canActivate: [permissionGuard],
    data: { permission: P.modules, title: 'Modules' },
    loadComponent: () => import('./pages/modules.page').then((m) => m.ModulesPage),
  },
  {
    path: 'settings',
    canActivate: [permissionGuard],
    data: { permission: P.settings, title: 'Settings' },
    loadComponent: () => import('./pages/settings.page').then((m) => m.SettingsPage),
  },
  {
    path: 'audit',
    canActivate: [permissionGuard],
    data: { permission: P.audit, title: 'Audit log' },
    loadComponent: () => import('./pages/audit.page').then((m) => m.AuditPage),
  },
] satisfies Routes;
