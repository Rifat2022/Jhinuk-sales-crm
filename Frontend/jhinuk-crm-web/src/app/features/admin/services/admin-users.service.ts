import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService, QueryParams } from '../../../core/api/api.service';
import { PagedResult } from '../../../core/models/common.models';
import { LoginHistory, Session } from '../../profile/models/profile.models';
import { ActiveSession, AdminUpdateUserInput, CreateUserInput, UserDetail, UserFilter, UserListItem } from '../models/admin.models';

@Injectable({ providedIn: 'root' })
export class AdminUsersService {
  private readonly api = inject(ApiService);

  list(filter: UserFilter): Observable<PagedResult<UserListItem>> {
    return this.api.get<PagedResult<UserListItem>>('admin/users', filter as unknown as QueryParams);
  }

  get(id: string): Observable<UserDetail> {
    return this.api.get<UserDetail>(`admin/users/${id}`);
  }

  create(input: CreateUserInput): Observable<UserDetail> {
    return this.api.post<UserDetail>('admin/users', input);
  }

  update(id: string, input: AdminUpdateUserInput): Observable<UserDetail> {
    return this.api.put<UserDetail>(`admin/users/${id}`, input);
  }

  setAccess(id: string, roles: string[], permissions: string[]): Observable<UserDetail> {
    return this.api.put<UserDetail>(`admin/users/${id}/access`, { roles, permissions });
  }

  resetPassword(id: string, newPassword: string): Observable<void> {
    return this.api.post<void>(`admin/users/${id}/reset-password`, { newPassword });
  }

  sessions(id: string, activeOnly = false): Observable<Session[]> {
    return this.api.get<Session[]>(`admin/users/${id}/sessions`, { activeOnly });
  }

  revokeSession(id: string, sessionId: string): Observable<void> {
    return this.api.delete(`admin/users/${id}/sessions/${sessionId}`);
  }

  revokeAll(id: string): Observable<void> {
    return this.api.delete(`admin/users/${id}/sessions`);
  }

  loginHistory(query: QueryParams): Observable<PagedResult<LoginHistory>> {
    return this.api.get<PagedResult<LoginHistory>>('admin/login-activity', query);
  }

  activeSessions(query: QueryParams): Observable<PagedResult<ActiveSession>> {
    return this.api.get<PagedResult<ActiveSession>>('admin/login-activity/active-sessions', query);
  }
}
