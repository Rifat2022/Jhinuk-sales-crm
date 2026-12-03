import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../../../core/api/api.service';
import { PagedResult } from '../../../core/models/common.models';
import { Activity, Agenda, CompleteFollowUpInput, FollowUp, FollowUpInput } from '../models/crm.models';

@Injectable({ providedIn: 'root' })
export class FollowUpsService {
  private readonly api = inject(ApiService);

  range(from: Date, to: Date, opts: { all?: boolean; assignedToId?: string | null; includeClosed?: boolean } = {}): Observable<FollowUp[]> {
    return this.api.get<FollowUp[]>('crm/follow-ups', {
      from: from.toISOString(), to: to.toISOString(), all: opts.all ?? false, assignedToId: opts.assignedToId, includeClosed: opts.includeClosed ?? true,
    });
  }

  agenda(all = false, upcomingDays = 7): Observable<Agenda> {
    return this.api.get<Agenda>('crm/follow-ups/agenda', { all, upcomingDays });
  }

  update(id: string, input: FollowUpInput): Observable<FollowUp> {
    return this.api.put<FollowUp>(`crm/follow-ups/${id}`, input);
  }

  complete(id: string, input: CompleteFollowUpInput): Observable<FollowUp> {
    return this.api.post<FollowUp>(`crm/follow-ups/${id}/complete`, input);
  }

  cancel(id: string, reason: string | null): Observable<FollowUp> {
    return this.api.post<FollowUp>(`crm/follow-ups/${id}/cancel`, { reason });
  }

  recentActivities(query: { mine?: boolean; page?: number; pageSize?: number }): Observable<PagedResult<Activity>> {
    return this.api.get<PagedResult<Activity>>('crm/activities', query);
  }
}
