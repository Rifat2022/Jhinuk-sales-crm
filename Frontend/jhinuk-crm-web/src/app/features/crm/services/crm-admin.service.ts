import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../../../core/api/api.service';
import { PagedResult } from '../../../core/models/common.models';
import {
  ApifyImportInput, ApifyPreset, CrmDashboard, ImportJob, LeadSource, LeadSourceInput, LeadStatus, LeadStatusInput,
} from '../models/crm.models';

/** Dashboard numbers, lead imports and pipeline setup. */
@Injectable({ providedIn: 'root' })
export class CrmAdminService {
  private readonly api = inject(ApiService);

  dashboard(team: boolean, days: number): Observable<CrmDashboard> {
    return this.api.get<CrmDashboard>('crm/dashboard', { team, days });
  }

  imports(page = 1): Observable<PagedResult<ImportJob>> {
    return this.api.get<PagedResult<ImportJob>>('crm/imports', { page, pageSize: 20 });
  }

  importJob(id: string): Observable<ImportJob> {
    return this.api.get<ImportJob>(`crm/imports/${id}`);
  }

  apifyPresets(): Observable<ApifyPreset[]> {
    return this.api.get<ApifyPreset[]>('crm/imports/apify/presets');
  }

  startApify(input: ApifyImportInput): Observable<ImportJob> {
    return this.api.post<ImportJob>('crm/imports/apify', input);
  }

  sync(id: string): Observable<ImportJob> {
    return this.api.post<ImportJob>(`crm/imports/${id}/sync`);
  }

  importFile(file: File, sourceId: string, assignToId: string | null, tags: string[]): Observable<ImportJob> {
    return this.api.upload<ImportJob>('crm/imports/file', file, { sourceId, assignToId, tags: tags.join(',') });
  }

  statuses(): Observable<LeadStatus[]> {
    return this.api.get<LeadStatus[]>('crm/setup/statuses');
  }

  saveStatus(id: string | null, input: LeadStatusInput): Observable<LeadStatus> {
    return id ? this.api.put<LeadStatus>(`crm/setup/statuses/${id}`, input) : this.api.post<LeadStatus>('crm/setup/statuses', input);
  }

  deleteStatus(id: string): Observable<void> {
    return this.api.delete(`crm/setup/statuses/${id}`);
  }

  sources(): Observable<LeadSource[]> {
    return this.api.get<LeadSource[]>('crm/setup/sources');
  }

  saveSource(id: string | null, input: LeadSourceInput): Observable<LeadSource> {
    return id ? this.api.put<LeadSource>(`crm/setup/sources/${id}`, input) : this.api.post<LeadSource>('crm/setup/sources', input);
  }

  deleteSource(id: string): Observable<void> {
    return this.api.delete(`crm/setup/sources/${id}`);
  }
}
