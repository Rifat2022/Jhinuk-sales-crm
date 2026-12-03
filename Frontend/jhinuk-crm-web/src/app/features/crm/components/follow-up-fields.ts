import { Component, inject, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { FOLLOW_UP_TYPES, FollowUpType } from '../models/crm.models';
import { CrmLookupsService } from '../services/crm-lookups.service';

export interface FollowUpDraft {
  type: FollowUpType;
  title: string;
  startAt: Date;
  durationMinutes: number;
  location: string;
  meetingLink: string;
  notes: string;
  assignedToId: string | null;
  reminderMinutesBefore: number;
}

export function newFollowUpDraft(start?: Date): FollowUpDraft {
  const d = start ? new Date(start) : new Date(Date.now() + 24 * 3600 * 1000);
  if (!start) d.setHours(11, 0, 0, 0);
  return { type: 'Call', title: '', startAt: d, durationMinutes: 30, location: '', meetingLink: '', notes: '', assignedToId: null, reminderMinutesBefore: 15 };
}

export function draftToInput(d: FollowUpDraft) {
  const end = d.type === 'Call' || d.type === 'Message' || d.type === 'Task' ? null : new Date(d.startAt.getTime() + d.durationMinutes * 60000);
  return {
    title: d.title.trim() || null, type: d.type, startAt: d.startAt.toISOString(), endAt: end?.toISOString() ?? null,
    location: d.location.trim() || null, meetingLink: d.meetingLink.trim() || null, notes: d.notes.trim() || null,
    assignedToId: d.assignedToId, reminderMinutesBefore: d.reminderMinutesBefore,
  };
}

/** Quick date chips + type + time used wherever a follow-up is planned. */
@Component({
  selector: 'app-follow-up-fields',
  imports: [FormsModule, DatePickerModule, InputTextModule, SelectModule, TextareaModule],
  template: `
    <div class="flex flex-col gap-3">
      <div class="flex flex-wrap gap-2">
        @for (t of types; track t.value) {
          <button type="button" class="chip border py-1.5" [class.border-teal-600]="draft().type === t.value" [class.bg-teal-50]="draft().type === t.value"
                  [class.text-teal-800]="draft().type === t.value" [class.border-line]="draft().type !== t.value" (click)="set('type', t.value)">
            <i [class]="t.icon"></i>{{ t.label }}</button>
        }
      </div>
      <div class="flex flex-wrap gap-2">
        @for (q of quick; track q.label) {
          <button type="button" class="chip bg-slate-100 py-1.5 text-slate-700 active:bg-slate-200" (click)="pick(q.days, q.hour)">{{ q.label }}</button>
        }
      </div>
      <div class="grid grid-cols-1 gap-3 sm:grid-cols-2">
        <div class="field"><label>When</label>
          <p-datepicker [ngModel]="draft().startAt" (ngModelChange)="set('startAt', $event)" [showTime]="true" hourFormat="12" dateFormat="dd M yy"
                        [showIcon]="true" appendTo="body" [touchUI]="false" [stepMinute]="5" /></div>
        <div class="field"><label>Remind me</label>
          <p-select [options]="reminders" optionLabel="label" optionValue="value" [ngModel]="draft().reminderMinutesBefore" (ngModelChange)="set('reminderMinutesBefore', $event)" appendTo="body" /></div>
        @if (draft().type === 'Meeting' || draft().type === 'Visit' || draft().type === 'Demo') {
          <div class="field sm:col-span-2"><label>Location</label><input pInputText [ngModel]="draft().location" (ngModelChange)="set('location', $event)" /></div>
        }
        @if (draft().type === 'OnlineMeeting') {
          <div class="field sm:col-span-2"><label>Meeting link</label><input pInputText [ngModel]="draft().meetingLink" (ngModelChange)="set('meetingLink', $event)" placeholder="https://meet.google.com/..." /></div>
        }
        <div class="field sm:col-span-2"><label>Title <span class="muted">(optional)</span></label>
          <input pInputText [ngModel]="draft().title" (ngModelChange)="set('title', $event)" placeholder="e.g. Send price list" /></div>
        @if (showAssignee() && lookups.users().length > 1) {
          <div class="field sm:col-span-2"><label>Assign to</label>
            <p-select [options]="lookups.users()" optionLabel="fullName" optionValue="id" [ngModel]="draft().assignedToId" (ngModelChange)="set('assignedToId', $event)"
                      placeholder="Lead owner" [showClear]="true" appendTo="body" /></div>
        }
      </div>
    </div>
  `,
})
export class FollowUpFields {
  protected readonly lookups = inject(CrmLookupsService);
  readonly draft = model.required<FollowUpDraft>();
  readonly showAssignee = input(true);
  protected readonly types = FOLLOW_UP_TYPES;
  protected readonly quick = [
    { label: 'In 1 hour', days: 0, hour: -1 },
    { label: 'Today 5 PM', days: 0, hour: 17 },
    { label: 'Tomorrow 11 AM', days: 1, hour: 11 },
    { label: 'In 3 days', days: 3, hour: 11 },
    { label: 'Next week', days: 7, hour: 11 },
  ];
  protected readonly reminders = [
    { label: 'No reminder', value: 0 }, { label: '5 minutes before', value: 5 }, { label: '15 minutes before', value: 15 },
    { label: '30 minutes before', value: 30 }, { label: '1 hour before', value: 60 }, { label: '1 day before', value: 1440 },
  ];

  protected set<K extends keyof FollowUpDraft>(key: K, value: FollowUpDraft[K]): void {
    this.draft.update((d) => ({ ...d, [key]: value }));
  }

  protected pick(days: number, hour: number): void {
    const d = new Date();
    if (hour < 0) d.setTime(Date.now() + 3600 * 1000);
    else {
      d.setDate(d.getDate() + days);
      d.setHours(hour, 0, 0, 0);
    }
    d.setMinutes(Math.ceil(d.getMinutes() / 5) * 5, 0, 0);
    this.set('startAt', d);
  }
}
