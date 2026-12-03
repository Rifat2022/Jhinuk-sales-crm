import { UserType } from '../../../core/auth/auth.models';
import { Profile, ProfileInput } from '../../profile/models/profile.models';

export interface UserListItem {
  id: string;
  fullName: string;
  email: string | null;
  phoneNumber: string | null;
  avatarUrl: string | null;
  userType: UserType;
  designation: string | null;
  isActive: boolean;
  roles: string[];
  createdAt: string;
  lastLoginAt: string | null;
  lastSeenAt: string | null;
  activeSessions: number;
}

export interface UserDetail {
  profile: Profile;
  isActive: boolean;
  isLockedOut: boolean;
  directPermissions: string[];
  effectivePermissions: string[];
}

export interface CreateUserInput {
  fullName: string;
  email: string | null;
  phone: string | null;
  password: string;
  userType: UserType;
  roles: string[];
  designation: string | null;
  department: string | null;
  employeeCode: string | null;
  joiningDate: string | null;
}

export interface AdminUpdateUserInput {
  profile: ProfileInput;
  email: string | null;
  phone: string | null;
  employeeCode: string | null;
  joiningDate: string | null;
  userType: UserType;
  isActive: boolean;
}

export interface UserFilter {
  page: number;
  pageSize: number;
  search?: string | null;
  userType?: UserType | null;
  role?: string | null;
  isActive?: boolean | null;
}

export interface Permission {
  code: string;
  name: string;
  module: string;
  group: string;
  description: string | null;
}

export interface Role {
  id: string;
  name: string;
  description: string | null;
  isSystem: boolean;
  userCount: number;
  permissions: string[];
}

export interface RoleInput {
  name: string;
  description: string | null;
  permissions: string[];
}

export interface AppModule {
  code: string;
  name: string;
  description: string | null;
  icon: string;
  isEnabled: boolean;
  isSystem: boolean;
  sortOrder: number;
}

export interface ActiveSession {
  id: string;
  userId: string;
  userName: string;
  deviceName: string | null;
  platform: string;
  browser: string | null;
  operatingSystem: string | null;
  ipAddress: string | null;
  location: string | null;
  loginMethod: string;
  createdAt: string;
  lastSeenAt: string;
}

export type AuditCategory = 'Data' | 'Security' | 'System';

export interface AuditLog {
  id: number;
  category: AuditCategory;
  action: string;
  entityType: string | null;
  entityId: string | null;
  summary: string | null;
  changes: string | null;
  userId: string | null;
  userEmail: string | null;
  ipAddress: string | null;
  createdAt: string;
}

/** Permissions grouped Module → Group for the permission matrix. */
export function groupPermissions(list: Permission[]): { module: string; groups: { group: string; items: Permission[] }[] }[] {
  const modules = new Map<string, Map<string, Permission[]>>();
  for (const p of list) {
    const m = modules.get(p.module) ?? new Map<string, Permission[]>();
    m.set(p.group, [...(m.get(p.group) ?? []), p]);
    modules.set(p.module, m);
  }
  return [...modules].map(([module, groups]) => ({ module, groups: [...groups].map(([group, items]) => ({ group, items })) }));
}

export const SETTING_GROUPS = [
  { key: 'General', label: 'General', icon: 'pi pi-building' },
  { key: 'Security', label: 'Security & login', icon: 'pi pi-shield' },
  { key: 'SocialLogin', label: 'Google / Facebook', icon: 'pi pi-google' },
  { key: 'Email', label: 'Email (SMTP)', icon: 'pi pi-envelope' },
  { key: 'Sms', label: 'SMS gateway', icon: 'pi pi-comment' },
  { key: 'Apify', label: 'Apify', icon: 'pi pi-cloud-download' },
  { key: 'Crm', label: 'Sales CRM', icon: 'pi pi-briefcase' },
];

export const SECRET_MASK = '********';
