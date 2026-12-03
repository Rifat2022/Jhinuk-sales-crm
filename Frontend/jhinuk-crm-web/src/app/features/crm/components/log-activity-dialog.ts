import { Component, effect, inject, input, model, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { NotifyService } from '../../../core/notify/notify.service';
import { ACTIVITY_TYPES, Activity, ActivityOutcome, ActivityType, FollowUp, StatusRef } from '../models/crm.models';
import { CrmLookupsService } from '../services/crm-lookups.service';
import { LeadsService } from '../services/leads.service';
import { CrmDialog } from './crm-dialog';
import { FollowUpDraft, FollowUpFields, draftToInput, newFollowUpDraft } from './follow-up-fields';

/**
 * "I talked to them": record a call / message / meeting, optionally move the lead to a new status and plan the next
 * follow-up — the main daily action of a moderator, done in one sheet.
 */
@Component({
  selector: 'app-log-activity-dialog',
  imports: [FormsModule, ButtonModule, InputNumberModule, SelectModule, TextareaModule, ToggleSwitchModule, CrmDialog, FollowUpFields],
  template: `
    <app-crm-dialog [(visible)]="visible" [header]="'Log activity · ' + leadName()" width="38rem">
      <div class="flex flex-col gap-4">
        <div class="grid grid-cols-4 gap-2">
          @for (t of types; track t.value) {
            <button type="button" class="flex flex-col items-center gap-1 rounded-xl border py-2 text-xs"
                    [class.border-teal-600]="type === t.value" [class.bg-teal-50]="type === t.value" [class.text-teal-800]="type === t.value" [class.border-line]="type !== t.value"
                    (click)="type = t.value"><i [class]="t.icon + ' text-lg'"></i>{{ t.label }}</button>
          }
        </div>
        @if (type !== 'Note') {
          <div class="flex flex-wrap gap-2">
            @for (o of outcomes(); track o.value) {
              <button type="button" class="chip border py-1.5" [class.border-teal-600]="outcome === o.value" [class.bg-teal-600]="outcome === o.value"
                      [class.text-white]="outcome === o.value" [class.border-line]="outcome !== o.value" (click)="outcome = o.value">{{ o.label }}</button>
            }
          </div>
        }
        <div class="field"><label>Notes</label>
          <textarea pTextarea rows="3" [(ngModel)]="notes" placeholder="What did you discuss?" [autoResize]="true"></textarea></div>
        <div class="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div class="field"><label>Move to status</label>
            <p-select [options]="lookups.statuses()" optionLabel="name" optionValue="id" [(ngModel)]="newStatusId" placeholder="Keep {{ status()?.name }}" [showClear]="true" appendTo="body">
              <ng-template #item let-s><span class="flex items-center gap-2"><span class="h-2.5 w-2.5 rounded-full" [style.background]="s.color"></span>{{ s.name }}</span></ng-template>
            </p-select></div>
          @if (type === 'Call' || type === 'Meeting' || type === 'Visit') {
            <div class="field"><label>Duration (min)</label><p-inputnumber [(ngModel)]="duration" [min]="0" [showButtons]="true" /></div>
          }
        </div>
        <label class="flex items-center justify-between rounded-xl bg-slate-50 p-3">
          <span class="font-medium"><i class="pi pi-calendar-plus mr-2 text-teal-700"></i>Schedule next follow-up</span>
          <p-toggleswitch [(ngModel)]="planNext" />
        </label>
        @if (planNext) { <app-follow-up-fields [(draft)]="next" /> }
      </div>
      <div footer class="flex w-full gap-2">
        <p-button label="Cancel" severity="secondary" [text]="true" (onClick)="visible.set(false)" />
        <p-button class="flex-1" styleClass="w-full" label="Save" icon="pi pi-check" (onClick)="save()" [loading]="saving()" />
      </div>
    </app-crm-dialog>
  `,
})
export class LogActivityDialog {
  private readonly leads = inject(LeadsService);
  private readonly notify = inject(NotifyService);
  protected readonly lookups = inject(CrmLookupsService);

  readonly visible = model(false);
  readonly leadId = input.required<string>();
  readonly leadName = input('');
  readonly status = input<StatusRef | null>(null);
  /** Open follow-up this activity completes (from the agenda). */
  readonly followUp = input<FollowUp | null>(null);
  readonly initialType = input<ActivityType>('Call');
  readonly saved = output<Activity>();

  protected readonly types = ACTIVITY_TYPES;
  protected type: ActivityType = 'Call';
  protected outcome: ActivityOutcome = 'Spoke';
  protected notes = '';
  protected duration: number | null = null;
  protected newStatusId: string | null = null;
  protected planNext = false;
  protected next: FollowUpDraft = newFollowUpDraft();
  protected readonly saving = signal(false);

  constructor() {
    effect(() => {
      if (this.visible()) this.reset();
    });
  }

  protected outcomes(): { value: ActivityOutcome; label: string }[] {
    if (this.type === 'Call')
      return [
        { value: 'Spoke', label: 'Spoke' }, { value: 'Interested', label: 'Interested' }, { value: 'NotInterested', label: 'Not interested' },
        { value: 'CallBackLater', label: 'Call back later' }, { value: 'NoAnswer', label: 'No answer' }, { value: 'Busy', label: 'Busy' },
        { value: 'SwitchedOff', label: 'Switched off' }, { value: 'WrongNumber', label: 'Wrong number' },
      ];
    if (this.type === 'Meeting' || this.type === 'Visit')
      return [{ value: 'Interested', label: 'Interested' }, { value: 'NotInterested', label: 'Not interested' }, { value: 'CallBackLater', label: 'Follow up later' }, { value: 'None', label: 'Done' }];
    return [{ value: 'MessageSent', label: 'Message sent' }, { value: 'Replied', label: 'Replied' }, { value: 'Interested', label: 'Interested' }, { value: 'NotInterested', label: 'Not interested' }];
  }

  protected save(): void {
    this.saving.set(true);
    this.leads
      .logActivity(this.leadId(), {
        type: this.type, direction: 'Outgoing', outcome: this.type === 'Note' ? 'None' : this.outcome, notes: this.notes.trim() || null,
        durationMinutes: this.duration, occurredAt: null, newStatusId: this.newStatusId,
        nextFollowUp: this.planNext ? draftToInput(this.next) : null, completesFollowUpId: this.followUp()?.id ?? null,
      })
      .subscribe({
        next: (a) => {
          this.saving.set(false);
          this.visible.set(false);
          this.notify.success(this.planNext ? 'Activity saved and follow-up scheduled' : 'Activity saved');
          this.saved.emit(a);
        },
        error: (e) => {
          this.saving.set(false);
          this.notify.error(e);
        },
      });
  }

  private reset(): void {
    const t = this.followUp()?.type;
    this.type = t === 'Meeting' || t === 'OnlineMeeting' ? 'Meeting' : t === 'Visit' ? 'Visit' : t === 'Message' ? 'WhatsApp' : this.initialType();
    this.outcome = this.type === 'Call' ? 'Spoke' : this.type === 'Note' ? 'None' : this.type === 'Meeting' || this.type === 'Visit' ? 'Interested' : 'MessageSent';
    this.notes = '';
    this.duration = null;
    this.newStatusId = null;
    this.planNext = false;
    this.next = newFollowUpDraft();
    this.lookups.ensure();
  }
}
