import { PagedResult } from '../../../core/models/common.models';

export type NotificationType = 'Info' | 'LeadAssigned' | 'FollowUpReminder' | 'FollowUpOverdue' | 'ImportCompleted';

export interface AppNotification {
  id: string;
  type: NotificationType;
  title: string;
  body: string | null;
  link: string | null;
  createdAt: string;
  readAt: string | null;
}

export interface NotificationPage {
  page: PagedResult<AppNotification>;
  unreadCount: number;
}

export const NOTIFICATION_ICONS: Record<NotificationType, { icon: string; color: string }> = {
  Info: { icon: 'pi pi-info-circle', color: '#0284c7' },
  LeadAssigned: { icon: 'pi pi-user-plus', color: '#2563eb' },
  FollowUpReminder: { icon: 'pi pi-clock', color: '#ea580c' },
  FollowUpOverdue: { icon: 'pi pi-exclamation-triangle', color: '#dc2626' },
  ImportCompleted: { icon: 'pi pi-cloud-download', color: '#16a34a' },
};
