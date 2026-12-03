import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService, QueryParams } from '../../../core/api/api.service';
import { PagedResult } from '../../../core/models/common.models';
import { Activity, DuplicateLead, FollowUp, FollowUpInput, LeadDetail, LeadFilter, LeadInput, LeadListItem, LogActivityInput, PipelineColumn } from '../models/crm.models';

@Injectable({ providedIn: 'root' })
export class LeadsService {
  private readonly api = inject(ApiService);

  list(filter: LeadFilter): Observable<PagedResult<LeadListItem>> {
    return this.api.get<PagedResult<LeadListItem>>('crm/leads', filter as unknown as QueryParams);
  }

  pipeline(query: { mine?: boolean; assignedToId?: string | null; sourceId?: string | null; search?: string | null }): Observable<PipelineColumn[]> {
    return this.api.get<PipelineColumn[]>('crm/leads/pipeline', query);
  }

  get(id: string): Observable<LeadDetail> {
    return this.api.get<LeadDetail>(`crm/leads/${id}`);
  }

  create(input: LeadInput): Observable<LeadDetail> {
    return this.api.post<LeadDetail>('crm/leads', input);
  }

  update(id: string, input: LeadInput): Observable<LeadDetail> {
    return this.api.put<LeadDetail>(`crm/leads/${id}`, input);
  }

  delete(id: string): Observable<void> {
    return this.api.delete(`crm/leads/${id}`);
  }

  changeStatus(id: string, statusId: string, note: string | null = null): Observable<LeadDetail> {
    return this.api.post<LeadDetail>(`crm/leads/${id}/status`, { statusId, note });
  }

  assign(leadIds: string[], assignedToId: string | null): Observable<number> {
    return this.api.post<number>('crm/leads/assign', { leadIds, assignedToId });
  }

  bulkStatus(leadIds: string[], statusId: string): Observable<number> {
    return this.api.post<number>('crm/leads/bulk-status', { leadIds, statusId });
  }

  bulkDelete(leadIds: string[]): Observable<number> {
    return this.api.post<number>('crm/leads/bulk-delete', { leadIds });
  }

  duplicates(query: { phone?: string | null; pageUrl?: string | null; email?: string | null; excludeId?: string | null }): Observable<DuplicateLead[]> {
    return this.api.get<DuplicateLead[]>('crm/leads/duplicates', query);
  }

  export(filter: LeadFilter, format: 'xlsx' | 'csv'): Observable<Blob> {
    return this.api.download('crm/leads/export', { ...(filter as unknown as QueryParams), format, page: 1 });
  }

  activities(id: string, page = 1): Observable<PagedResult<Activity>> {
    return this.api.get<PagedResult<Activity>>(`crm/leads/${id}/activities`, { page, pageSize: 50 });
  }

  logActivity(id: string, input: LogActivityInput): Observable<Activity> {
    return this.api.post<Activity>(`crm/leads/${id}/activities`, input);
  }

  deleteActivity(activityId: string): Observable<void> {
    return this.api.delete(`crm/activities/${activityId}`);
  }

  followUps(id: string): Observable<FollowUp[]> {
    return this.api.get<FollowUp[]>(`crm/leads/${id}/follow-ups`);
  }

  scheduleFollowUp(id: string, input: FollowUpInput): Observable<FollowUp> {
    return this.api.post<FollowUp>(`crm/leads/${id}/follow-ups`, input);
  }
}
