import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../../../core/api/api.service';
import { PagedResult } from '../../../core/models/common.models';
import { LoginHistory, Profile, ProfileInput, Session } from '../models/profile.models';

@Injectable({ providedIn: 'root' })
export class ProfileService {
  private readonly api = inject(ApiService);

  get(): Observable<Profile> {
    return this.api.get<Profile>('account/profile');
  }

  update(input: ProfileInput): Observable<Profile> {
    return this.api.put<Profile>('account/profile', input);
  }

  uploadAvatar(file: File): Observable<Profile> {
    return this.api.upload<Profile>('account/avatar', file);
  }

  sessions(): Observable<Session[]> {
    return this.api.get<Session[]>('account/sessions');
  }

  revokeSession(id: string): Observable<void> {
    return this.api.delete(`account/sessions/${id}`);
  }

  revokeOthers(): Observable<number> {
    return this.api.post<number>('account/sessions/revoke-others');
  }

  loginHistory(page: number, pageSize = 20): Observable<PagedResult<LoginHistory>> {
    return this.api.get<PagedResult<LoginHistory>>('account/login-history', { page, pageSize });
  }
}
