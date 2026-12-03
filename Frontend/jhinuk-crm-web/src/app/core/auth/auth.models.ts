export type UserType = 'Employee' | 'Customer';

export interface CurrentUser {
  id: string;
  email: string | null;
  phoneNumber: string | null;
  fullName: string;
  avatarUrl: string | null;
  userType: UserType;
  preferredLanguage: string;
  emailConfirmed: boolean;
  phoneNumberConfirmed: boolean;
  hasPassword: boolean;
  profileCompletion: number;
  roles: string[];
  permissions: string[];
  modules: string[];
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  /** Only returned to the native app. */
  refreshToken: string | null;
  refreshTokenExpiresAt: string;
  sessionId: string;
  user: CurrentUser;
}

export interface OtpChallenge {
  destination: string;
  expiresAt: string;
  length: number;
  /** Development only, when no SMS gateway is configured. */
  developmentCode: string | null;
}

export interface LoginOptions {
  googleEnabled: boolean;
  googleClientId: string | null;
  facebookEnabled: boolean;
  facebookAppId: string | null;
  otpLoginEnabled: boolean;
  selfRegistration: boolean;
}
