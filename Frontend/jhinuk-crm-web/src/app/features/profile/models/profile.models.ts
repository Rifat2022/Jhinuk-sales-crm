import { UserType } from '../../../core/auth/auth.models';

export type Gender = 'Unspecified' | 'Male' | 'Female' | 'Other';

export interface Profile {
  id: string;
  fullName: string;
  email: string | null;
  phoneNumber: string | null;
  whatsApp: string | null;
  avatarUrl: string | null;
  userType: UserType;
  designation: string | null;
  department: string | null;
  employeeCode: string | null;
  dateOfBirth: string | null;
  gender: Gender;
  address: string | null;
  city: string | null;
  nationalId: string | null;
  emergencyContactName: string | null;
  emergencyContactPhone: string | null;
  joiningDate: string | null;
  bio: string | null;
  workingHours: string | null;
  preferredLanguage: string;
  emailConfirmed: boolean;
  phoneNumberConfirmed: boolean;
  createdAt: string;
  lastLoginAt: string | null;
  roles: string[];
  linkedLogins: string[];
  profileCompletion: number;
  missingFields: string[];
}

export interface ProfileInput {
  fullName: string;
  whatsApp: string | null;
  designation: string | null;
  department: string | null;
  dateOfBirth: string | null;
  gender: Gender;
  address: string | null;
  city: string | null;
  nationalId: string | null;
  emergencyContactName: string | null;
  emergencyContactPhone: string | null;
  bio: string | null;
  workingHours: string | null;
  preferredLanguage: string | null;
}

export interface Session {
  id: string;
  deviceName: string | null;
  platform: string;
  browser: string | null;
  operatingSystem: string | null;
  ipAddress: string | null;
  location: string | null;
  loginMethod: string;
  createdAt: string;
  lastSeenAt: string;
  expiresAt: string;
  revokedAt: string | null;
  revokedReason: string | null;
  isActive: boolean;
  isCurrent: boolean;
}

export interface LoginHistory {
  id: number;
  userId: string | null;
  userName: string | null;
  login: string;
  succeeded: boolean;
  failureReason: string | null;
  method: string;
  platform: string;
  deviceName: string | null;
  browser: string | null;
  operatingSystem: string | null;
  ipAddress: string | null;
  location: string | null;
  createdAt: string;
}

export function toProfileInput(p: Profile): ProfileInput {
  return {
    fullName: p.fullName, whatsApp: p.whatsApp, designation: p.designation, department: p.department, dateOfBirth: p.dateOfBirth,
    gender: p.gender, address: p.address, city: p.city, nationalId: p.nationalId, emergencyContactName: p.emergencyContactName,
    emergencyContactPhone: p.emergencyContactPhone, bio: p.bio, workingHours: p.workingHours, preferredLanguage: p.preferredLanguage,
  };
}

/** Icon for a session/login row by platform and OS. */
export function deviceIcon(platform: string, os: string | null): string {
  const p = `${platform} ${os ?? ''}`.toLowerCase();
  if (p.includes('android') || p.includes('ios') || p.includes('iphone')) return 'pi pi-mobile';
  if (p.includes('mac') || p.includes('windows') || p.includes('linux')) return 'pi pi-desktop';
  return 'pi pi-globe';
}
