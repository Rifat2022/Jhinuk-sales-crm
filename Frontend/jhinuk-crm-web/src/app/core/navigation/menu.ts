import { P } from '../auth/permissions';

export interface MenuItem {
  label: string;
  icon: string;
  route: string;
  /** Any of these permissions shows the item. */
  permission?: string | string[];
  /** Business module the item belongs to; hidden when the module is disabled. */
  module?: string;
  /** Tile colour on the mobile "More" screen. */
  color: string;
}

export interface MenuGroup {
  label: string;
  items: MenuItem[];
}

export const MENU: MenuGroup[] = [
  {
    label: 'Sales CRM',
    items: [
      { label: 'Dashboard', icon: 'pi pi-chart-bar', route: '/crm/dashboard', permission: P.dashboard, module: 'Crm', color: '#0d9488' },
      { label: 'Leads', icon: 'pi pi-users', route: '/crm/leads', permission: P.leadsView, module: 'Crm', color: '#2563eb' },
      { label: 'Pipeline', icon: 'pi pi-objects-column', route: '/crm/pipeline', permission: P.leadsView, module: 'Crm', color: '#7c3aed' },
      { label: 'Calendar', icon: 'pi pi-calendar', route: '/crm/calendar', permission: P.leadsView, module: 'Crm', color: '#ea580c' },
      { label: 'My Tasks', icon: 'pi pi-check-square', route: '/crm/tasks', permission: P.leadsView, module: 'Crm', color: '#16a34a' },
      { label: 'Import', icon: 'pi pi-cloud-download', route: '/crm/import', permission: P.leadsImport, module: 'Crm', color: '#0891b2' },
      { label: 'CRM Setup', icon: 'pi pi-sliders-h', route: '/crm/setup', permission: P.crmSetup, module: 'Crm', color: '#475569' },
    ],
  },
  {
    label: 'Administration',
    items: [
      { label: 'Users', icon: 'pi pi-id-card', route: '/admin/users', permission: P.usersView, color: '#4f46e5' },
      { label: 'Roles', icon: 'pi pi-shield', route: '/admin/roles', permission: P.rolesView, color: '#be123c' },
      { label: 'Login Activity', icon: 'pi pi-history', route: '/admin/login-activity', permission: P.usersSessions, color: '#b45309' },
      { label: 'Modules', icon: 'pi pi-th-large', route: '/admin/modules', permission: P.modules, color: '#0f766e' },
      { label: 'Settings', icon: 'pi pi-cog', route: '/admin/settings', permission: P.settings, color: '#334155' },
      { label: 'Audit Log', icon: 'pi pi-list', route: '/admin/audit', permission: P.audit, color: '#6b21a8' },
    ],
  },
  {
    label: 'Me',
    items: [
      { label: 'Profile', icon: 'pi pi-user', route: '/profile', color: '#0284c7' },
      { label: 'Notifications', icon: 'pi pi-bell', route: '/notifications', color: '#dc2626' },
    ],
  },
];

/** Bottom navigation of the phone layout; "More" opens the launcher grid with everything else. */
export const BOTTOM_NAV: { label: string; icon: string; route: string; permission?: string }[] = [
  { label: 'Home', icon: 'pi pi-home', route: '/crm/dashboard', permission: P.dashboard },
  { label: 'Leads', icon: 'pi pi-users', route: '/crm/leads', permission: P.leadsView },
  { label: 'Calendar', icon: 'pi pi-calendar', route: '/crm/calendar', permission: P.leadsView },
  { label: 'Tasks', icon: 'pi pi-check-square', route: '/crm/tasks', permission: P.leadsView },
];
