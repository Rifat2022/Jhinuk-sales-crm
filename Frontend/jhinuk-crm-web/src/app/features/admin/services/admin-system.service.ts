import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService, QueryParams } from '../../../core/api/api.service';
import { PagedResult } from '../../../core/models/common.models';
import { AppModule, AuditLog, Permission, Role, RoleInput } from '../models/admin.models';

@Injectable({ providedIn: 'root' })
export class AdminSystemService {
  private readonly api = inject(ApiService);

  roles(): Observable<Role[]> {
    return this.api.get<Role[]>('admin/roles');
  }

  permissions(): Observable<Permission[]> {
    return this.api.get<Permission[]>('admin/roles/permissions');
  }

  createRole(input: RoleInput): Observable<Role> {
    return this.api.post<Role>('admin/roles', input);
  }

  updateRole(id: string, input: RoleInput): Observable<Role> {
    return this.api.put<Role>(`admin/roles/${id}`, input);
  }

  deleteRole(id: string): Observable<void> {
    return this.api.delete(`admin/roles/${id}`);
  }

  modules(): Observable<AppModule[]> {
    return this.api.get<AppModule[]>('admin/system/modules');
  }

  setModule(code: string, enabled: boolean): Observable<AppModule> {
    return this.api.put<AppModule>(`admin/system/modules/${code}`, { enabled });
  }

  settings(group: string): Observable<Record<string, unknown>> {
    return this.api.get<Record<string, unknown>>(`admin/system/settings/${group}`);
  }

  saveSettings(group: string, values: Record<string, unknown>): Observable<Record<string, unknown>> {
    return this.api.put<Record<string, unknown>>(`admin/system/settings/${group}`, values);
  }

  audit(query: QueryParams): Observable<PagedResult<AuditLog>> {
    return this.api.get<PagedResult<AuditLog>>('admin/system/audit', query);
  }
}
