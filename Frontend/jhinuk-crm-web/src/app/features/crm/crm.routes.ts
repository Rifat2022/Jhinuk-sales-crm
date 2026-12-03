import { Routes } from '@angular/router';
import { moduleGuard, permissionGuard } from '../../core/auth/auth.guards';
import { P } from '../../core/auth/permissions';

export default [
  {
    path: '',
    canActivateChild: [moduleGuard, permissionGuard],
    data: { module: 'Crm' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        data: { module: 'Crm', permission: P.dashboard, title: 'Dashboard' },
        loadComponent: () => import('./pages/dashboard.page').then((m) => m.DashboardPage),
      },
      {
        path: 'leads',
        data: { module: 'Crm', permission: P.leadsView, title: 'Leads' },
        loadComponent: () => import('./pages/leads-list.page').then((m) => m.LeadsListPage),
      },
      {
        path: 'leads/new',
        data: { module: 'Crm', permission: P.leadsCreate, title: 'New lead', back: true },
        loadComponent: () => import('./pages/lead-form.page').then((m) => m.LeadFormPage),
      },
      {
        path: 'leads/:id',
        data: { module: 'Crm', permission: P.leadsView, title: 'Lead', back: true },
        loadComponent: () => import('./pages/lead-detail.page').then((m) => m.LeadDetailPage),
      },
      {
        path: 'leads/:id/edit',
        data: { module: 'Crm', permission: P.leadsEdit, title: 'Edit lead', back: true },
        loadComponent: () => import('./pages/lead-form.page').then((m) => m.LeadFormPage),
      },
      {
        path: 'pipeline',
        data: { module: 'Crm', permission: P.leadsView, title: 'Pipeline' },
        loadComponent: () => import('./pages/pipeline.page').then((m) => m.PipelinePage),
      },
      {
        path: 'calendar',
        data: { module: 'Crm', permission: P.leadsView, title: 'Calendar' },
        loadComponent: () => import('./pages/calendar.page').then((m) => m.CalendarPage),
      },
      {
        path: 'tasks',
        data: { module: 'Crm', permission: P.leadsView, title: 'My tasks' },
        loadComponent: () => import('./pages/tasks.page').then((m) => m.TasksPage),
      },
      {
        path: 'import',
        data: { module: 'Crm', permission: P.leadsImport, title: 'Import leads' },
        loadComponent: () => import('./pages/import.page').then((m) => m.ImportPage),
      },
      {
        path: 'setup',
        data: { module: 'Crm', permission: P.crmSetup, title: 'CRM setup' },
        loadComponent: () => import('./pages/setup.page').then((m) => m.SetupPage),
      },
    ],
  },
] satisfies Routes;
