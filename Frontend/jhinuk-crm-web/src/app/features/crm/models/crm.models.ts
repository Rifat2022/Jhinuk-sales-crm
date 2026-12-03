import { UserRef } from '../../../core/models/common.models';

export interface StatusRef { id: string; name: string; nameBn: string | null; color: string; isWon: boolean; isClosed: boolean; }
export interface SourceRef { id: string; name: string; icon: string; color: string; }

export interface LeadListItem {
  id: string; name: string; businessName: string | null; phone: string | null; whatsApp: string | null; email: string | null;
  pageUrl: string | null; city: string | null; followersCount: number | null; status: StatusRef; source: SourceRef;
  assignedTo: UserRef | null; tags: string[]; estimatedValue: number | null; lastContactedAt: string | null;
  nextFollowUpAt: string | null; createdAt: string;
}

export interface LeadDetail {
  id: string; name: string; businessName: string | null; pageUrl: string | null; website: string | null; phone: string | null;
  alternatePhone: string | null; whatsApp: string | null; email: string | null; address: string | null; city: string | null;
  category: string | null; followersCount: number | null; likesCount: number | null; postsCount: number | null; rating: number | null;
  estimatedValue: number | null; notes: string | null; tags: string[]; status: StatusRef; statusChangedAt: string; source: SourceRef;
  sourceDetail: string | null; assignedTo: UserRef | null; assignedAt: string | null; lastContactedAt: string | null;
  nextFollowUpAt: string | null; convertedAt: string | null; externalId: string | null; importJobId: string | null; createdAt: string;
  createdBy: UserRef | null; updatedAt: string | null; activityCount: number; openFollowUps: number;
}

export interface LeadInput {
  name: string; businessName: string | null; pageUrl: string | null; website: string | null; phone: string | null;
  alternatePhone: string | null; whatsApp: string | null; email: string | null; address: string | null; city: string | null;
  category: string | null; followersCount: number | null; likesCount: number | null; postsCount: number | null; rating: number | null;
  estimatedValue: number | null; notes: string | null; tags: string[]; sourceId: string; sourceDetail: string | null;
  statusId: string | null; assignedToId: string | null;
}

export interface LeadFilter {
  page: number; pageSize: number; search?: string | null; statusIds?: string[]; sourceIds?: string[]; assignedToId?: string | null;
  unassigned?: boolean; mine?: boolean; tag?: string | null; followUp?: string | null; includeClosed?: boolean;
  sortBy?: string | null; descending?: boolean; importJobId?: string | null;
}

export interface DuplicateLead {
  id: string; name: string; businessName: string | null; phone: string | null; pageUrl: string | null; matchedOn: string;
  status: StatusRef; assignedTo: UserRef | null;
}

export interface PipelineColumn { status: StatusRef; total: number; totalValue: number | null; leads: LeadListItem[]; }

export type ActivityType = 'Note' | 'Call' | 'WhatsApp' | 'Messenger' | 'Sms' | 'Email' | 'Meeting' | 'Visit' | 'StatusChange' | 'Assignment' | 'FollowUp' | 'System';
export type ActivityDirection = 'Outgoing' | 'Incoming';
export type ActivityOutcome = 'None' | 'Spoke' | 'NoAnswer' | 'Busy' | 'SwitchedOff' | 'WrongNumber' | 'Interested' | 'NotInterested'
  | 'CallBackLater' | 'MessageSent' | 'Replied';

export interface Activity {
  id: string; leadId: string; leadName: string | null; type: ActivityType; direction: ActivityDirection; outcome: ActivityOutcome;
  notes: string | null; durationMinutes: number | null; fromStatus: StatusRef | null; toStatus: StatusRef | null; user: UserRef | null;
  occurredAt: string;
}

export type FollowUpType = 'Call' | 'Meeting' | 'OnlineMeeting' | 'Visit' | 'Demo' | 'Message' | 'Task';
export type FollowUpStatus = 'Scheduled' | 'Completed' | 'Cancelled' | 'Missed';

export interface FollowUpInput {
  title: string | null; type: FollowUpType; startAt: string; endAt: string | null; location: string | null; meetingLink: string | null;
  notes: string | null; assignedToId: string | null; reminderMinutesBefore: number | null;
}

export interface LogActivityInput {
  type: ActivityType; direction: ActivityDirection; outcome: ActivityOutcome; notes: string | null; durationMinutes: number | null;
  occurredAt: string | null; newStatusId: string | null; nextFollowUp: FollowUpInput | null; completesFollowUpId: string | null;
}

export interface CompleteFollowUpInput {
  outcome: string | null; activityOutcome: ActivityOutcome; newStatusId: string | null; nextFollowUp: FollowUpInput | null;
}

export interface FollowUp {
  id: string; leadId: string; leadName: string; leadBusinessName: string | null; leadPhone: string | null; leadStatus: StatusRef;
  title: string; type: FollowUpType; startAt: string; endAt: string | null; location: string | null; meetingLink: string | null;
  notes: string | null; assignedTo: UserRef; status: FollowUpStatus; reminderMinutesBefore: number; completedAt: string | null;
  outcome: string | null; isOverdue: boolean;
}

export interface Agenda { overdue: FollowUp[]; today: FollowUp[]; upcoming: FollowUp[]; }

export interface LeadStatus {
  id: string; code: string; name: string; nameBn: string | null; color: string; sortOrder: number; isDefault: boolean; isWon: boolean;
  isClosed: boolean; isActive: boolean; leadCount: number;
}
export type LeadStatusInput = Omit<LeadStatus, 'id' | 'code' | 'leadCount'>;

export interface LeadSource { id: string; code: string; name: string; icon: string; color: string; sortOrder: number; isActive: boolean; leadCount: number; }
export type LeadSourceInput = Omit<LeadSource, 'id' | 'code' | 'leadCount'>;

export interface AssignableUser { id: string; fullName: string; avatarUrl: string | null; designation: string | null; openLeads: number; }

export interface CrmLookups { statuses: LeadStatus[]; sources: LeadSource[]; users: AssignableUser[]; tags: string[]; }

export interface CountItem { id: string; name: string; color: string; count: number; }
export interface DailyCount { date: string; newLeads: number; contacts: number; conversions: number; }
export interface LeaderboardRow { user: UserRef; openLeads: number; contacts: number; conversions: number; followUpsDone: number; followUpsOverdue: number; }
export interface CrmDashboard {
  totalLeads: number; openLeads: number; newLeads: number; conversions: number; conversionRate: number; pipelineValue: number;
  contactsToday: number; followUpsToday: number; followUpsOverdue: number; unassignedLeads: number; leadsWithoutFollowUp: number;
  byStatus: CountItem[]; bySource: CountItem[]; trend: DailyCount[]; leaderboard: LeaderboardRow[]; isTeamView: boolean;
}

export type ImportKind = 'Apify' | 'File';
export type ImportStatus = 'Pending' | 'Running' | 'Completed' | 'Failed';
export interface ImportJob {
  id: string; kind: ImportKind; status: ImportStatus; source: SourceRef; preset: string; actorId: string | null; runId: string | null;
  datasetId: string | null; fileName: string | null; assignTo: UserRef | null; tags: string[]; total: number; created: number;
  duplicates: number; failed: number; error: string | null; startedBy: UserRef | null; createdAt: string; completedAt: string | null;
}
export interface ApifyPreset { preset: string; label: string; defaultActor: string; sampleInput: string; }
export interface ApifyImportInput {
  mode: 'run' | 'dataset' | 'run-result'; preset: string; sourceId: string; actorId: string | null; actorInput: string | null;
  datasetId: string | null; runId: string | null; assignToId: string | null; tags: string[];
}

// ---- UI helpers

export const ACTIVITY_TYPES: { value: ActivityType; label: string; icon: string }[] = [
  { value: 'Call', label: 'Call', icon: 'pi pi-phone' },
  { value: 'WhatsApp', label: 'WhatsApp', icon: 'pi pi-whatsapp' },
  { value: 'Messenger', label: 'Messenger', icon: 'pi pi-facebook' },
  { value: 'Sms', label: 'SMS', icon: 'pi pi-comment' },
  { value: 'Email', label: 'Email', icon: 'pi pi-envelope' },
  { value: 'Meeting', label: 'Meeting', icon: 'pi pi-users' },
  { value: 'Visit', label: 'Visit', icon: 'pi pi-map-marker' },
  { value: 'Note', label: 'Note', icon: 'pi pi-pencil' },
];

export const ACTIVITY_ICONS: Record<ActivityType, string> = {
  Note: 'pi pi-pencil', Call: 'pi pi-phone', WhatsApp: 'pi pi-whatsapp', Messenger: 'pi pi-facebook', Sms: 'pi pi-comment',
  Email: 'pi pi-envelope', Meeting: 'pi pi-users', Visit: 'pi pi-map-marker', StatusChange: 'pi pi-flag', Assignment: 'pi pi-user-plus',
  FollowUp: 'pi pi-calendar', System: 'pi pi-cog',
};

export const OUTCOMES: { value: ActivityOutcome; label: string }[] = [
  { value: 'Spoke', label: 'Spoke' }, { value: 'Interested', label: 'Interested' }, { value: 'NotInterested', label: 'Not interested' },
  { value: 'CallBackLater', label: 'Call back later' }, { value: 'NoAnswer', label: 'No answer' }, { value: 'Busy', label: 'Busy' },
  { value: 'SwitchedOff', label: 'Switched off' }, { value: 'WrongNumber', label: 'Wrong number' }, { value: 'MessageSent', label: 'Message sent' },
  { value: 'Replied', label: 'Replied' }, { value: 'None', label: 'No outcome' },
];

export const FOLLOW_UP_TYPES: { value: FollowUpType; label: string; icon: string }[] = [
  { value: 'Call', label: 'Call', icon: 'pi pi-phone' },
  { value: 'Meeting', label: 'Meeting', icon: 'pi pi-users' },
  { value: 'OnlineMeeting', label: 'Online meeting', icon: 'pi pi-video' },
  { value: 'Visit', label: 'Visit', icon: 'pi pi-map-marker' },
  { value: 'Demo', label: 'Demo', icon: 'pi pi-desktop' },
  { value: 'Message', label: 'Message', icon: 'pi pi-comment' },
  { value: 'Task', label: 'Task', icon: 'pi pi-check-square' },
];

export const FOLLOW_UP_ICONS = Object.fromEntries(FOLLOW_UP_TYPES.map((t) => [t.value, t.icon])) as Record<FollowUpType, string>;

/** Source icon codes from the API ("facebook", "pi pi-...") → PrimeIcons class. */
export function sourceIcon(icon: string | null | undefined): string {
  if (!icon) return 'pi pi-globe';
  return icon.startsWith('pi ') ? icon : `pi pi-${icon}`;
}

/** wa.me link for a Bangladeshi number. */
export function whatsAppLink(phone: string | null | undefined): string | null {
  if (!phone) return null;
  let d = phone.replace(/\D/g, '');
  if (d.startsWith('0')) d = `88${d}`;
  return `https://wa.me/${d}`;
}

export function externalUrl(url: string | null | undefined): string | null {
  if (!url) return null;
  return /^https?:\/\//i.test(url) ? url : `https://${url}`;
}

export function emptyLeadInput(sourceId = ''): LeadInput {
  return {
    name: '', businessName: null, pageUrl: null, website: null, phone: null, alternatePhone: null, whatsApp: null, email: null,
    address: null, city: null, category: null, followersCount: null, likesCount: null, postsCount: null, rating: null,
    estimatedValue: null, notes: null, tags: [], sourceId, sourceDetail: null, statusId: null, assignedToId: null,
  };
}
