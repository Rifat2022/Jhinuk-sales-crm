import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../../../core/api/api.service';
import { NotificationPage } from '../models/notification.models';

@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly api = inject(ApiService);

  list(page: number, unreadOnly: boolean): Observable<NotificationPage> {
    return this.api.get<NotificationPage>('notifications', { page, pageSize: 30, unreadOnly });
  }

  markRead(id: string): Observable<void> {
    return this.api.post<void>(`notifications/${id}/read`);
  }

  markAllRead(): Observable<void> {
    return this.api.post<void>('notifications/read-all');
  }
}
