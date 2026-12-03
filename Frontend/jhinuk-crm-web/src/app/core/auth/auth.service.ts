import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, from, map, of, shareReplay, switchMap, tap } from 'rxjs';
import { AuthResponse, CurrentUser, LoginOptions, OtpChallenge } from './auth.models';
import { P } from './permissions';
import { TokenStorage } from './token-storage';

/**
 * Holds the signed-in user and the short-lived access token in memory. Refresh tokens rotate on every refresh and are
 * bound to this device's session, which admins can see and revoke.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly storage = inject(TokenStorage);
  private readonly url = '/api/v1/auth';

  private readonly token = signal<string | null>(null);
  private readonly profile = signal<CurrentUser | null>(null);
  private refreshInFlight: Observable<string | null> | null = null;

  readonly user = this.profile.asReadonly();
  readonly sessionId = signal<string | null>(null);
  readonly isAuthenticated = computed(() => this.profile() !== null);
  readonly permissions = computed(() => new Set(this.profile()?.permissions ?? []));
  readonly modules = computed(() => new Set(this.profile()?.modules ?? []));
  /** Employees with CRM access land on the dashboard; everyone else on their profile. */
  readonly homeUrl = computed(() =>
    this.modules().has('Crm') && this.permissions().has(P.dashboard) ? '/crm/dashboard'
      : this.modules().has('Crm') && this.permissions().has(P.leadsView) ? '/crm/leads'
      : '/profile',
  );

  accessToken(): string | null {
    return this.token();
  }

  hasPermission(permission: string | readonly string[]): boolean {
    const set = this.permissions();
    return Array.isArray(permission) ? permission.some((p) => set.has(p)) : set.has(permission as string);
  }

  options(): Observable<LoginOptions> {
    return this.http.get<LoginOptions>(`${this.url}/options`);
  }

  login(login: string, password: string): Observable<CurrentUser> {
    return this.issue(this.http.post<AuthResponse>(`${this.url}/login`, { login, password }, { withCredentials: true }));
  }

  register(body: { fullName: string; email: string | null; phone: string | null; password: string }): Observable<CurrentUser> {
    return this.issue(this.http.post<AuthResponse>(`${this.url}/register`, body, { withCredentials: true }));
  }

  requestOtp(phone: string): Observable<OtpChallenge> {
    return this.http.post<OtpChallenge>(`${this.url}/otp/request`, { phone });
  }

  verifyOtp(phone: string, code: string, fullName: string | null): Observable<CurrentUser> {
    return this.issue(this.http.post<AuthResponse>(`${this.url}/otp/verify`, { phone, code, fullName }, { withCredentials: true }));
  }

  external(provider: 'Google' | 'Facebook', token: string): Observable<CurrentUser> {
    return this.issue(this.http.post<AuthResponse>(`${this.url}/external`, { provider, token }, { withCredentials: true }));
  }

  forgotPassword(login: string): Observable<OtpChallenge | null> {
    return this.http.post<OtpChallenge | null>(`${this.url}/forgot-password`, { login });
  }

  resetPassword(login: string, token: string, newPassword: string): Observable<void> {
    return this.http.post<void>(`${this.url}/reset-password`, { login, token, newPassword });
  }

  changePassword(currentPassword: string | null, newPassword: string): Observable<void> {
    return this.http.post<void>(`${this.url}/change-password`, { currentPassword, newPassword });
  }

  /** Restores the session on app start. Never throws. */
  restoreSession(): Observable<boolean> {
    return from(this.storage.hasSession()).pipe(
      switchMap((has) => (has ? this.refresh().pipe(map((t) => t !== null)) : of(false))),
    );
  }

  /** Rotates the refresh token. Concurrent callers share one request. */
  refresh(): Observable<string | null> {
    this.refreshInFlight ??= from(this.storage.refreshToken()).pipe(
      switchMap((refreshToken) =>
        this.http.post<AuthResponse>(`${this.url}/refresh`, { refreshToken }, { withCredentials: true }),
      ),
      switchMap((r) => from(this.apply(r)).pipe(map(() => r.accessToken))),
      catchError((e: unknown) => {
        // Only a rejected session signs out; network errors keep the session for the next attempt.
        if (e instanceof HttpErrorResponse && e.status === 401) void this.clear();
        else this.token.set(null);
        return of(null);
      }),
      finalize(() => (this.refreshInFlight = null)),
      shareReplay(1),
    );
    return this.refreshInFlight;
  }

  reloadUser(): Observable<CurrentUser> {
    return this.http.get<CurrentUser>(`${this.url}/me`).pipe(tap((u) => this.profile.set(u)));
  }

  logout(): void {
    from(this.storage.refreshToken())
      .pipe(
        switchMap((refreshToken) => this.http.post(`${this.url}/logout`, { refreshToken }, { withCredentials: true })),
        catchError(() => of(null)),
      )
      .subscribe(() => void this.clear().then(() => this.router.navigateByUrl('/auth/login')));
  }

  async clear(): Promise<void> {
    await this.storage.clear();
    this.token.set(null);
    this.profile.set(null);
    this.sessionId.set(null);
  }

  private issue(request: Observable<AuthResponse>): Observable<CurrentUser> {
    return request.pipe(switchMap((r) => from(this.apply(r)).pipe(map(() => r.user))));
  }

  private async apply(response: AuthResponse): Promise<void> {
    await this.storage.save(response.refreshToken);
    this.token.set(response.accessToken);
    this.profile.set(response.user);
    this.sessionId.set(response.sessionId);
  }
}
