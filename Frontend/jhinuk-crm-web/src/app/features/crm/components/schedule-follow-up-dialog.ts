import { Component, effect, inject, input, model, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { TextareaModule } from 'primeng/textarea';
import { NotifyService } from '../../../core/notify/notify.service';
import { FollowUp } from '../models/crm.models';
import { FollowUpsService } from '../services/follow-ups.service';
import { LeadsService } from '../services/leads.service';
import { CrmDialog } from './crm-dialog';
import { FollowUpDraft, FollowUpFields, draftToInput, newFollowUpDraft } from './follow-up-fields';

/** New follow-up for a lead, or reschedule/edit an existing one. */
@Component({
  selector: 'app-schedule-follow-up-dialog',
  imports: [FormsModule, ButtonModule, TextareaModule, CrmDialog, FollowUpFields],
  template: `
    <app-crm-dialog [(visible)]="visible" [header]="existing() ? 'Reschedule' : 'Schedule follow-up'">
      <app-follow-up-fields [(draft)]="draft" />
      <div class="field mt-3"><label>Notes</label><textarea pTextarea rows="2" [(ngModel)]="draft.notes" [autoResize]="true"></textarea></div>
      <div footer class="flex w-full gap-2">
        <p-button label="Cancel" severity="secondary" [text]="true" (onClick)="visible.set(false)" />
        <p-button class="flex-1" styleClass="w-full" label="Save" icon="pi pi-calendar-plus" (onClick)="save()" [loading]="saving()" />
      </div>
    </app-crm-dialog>
  `,
})
export class ScheduleFollowUpDialog {
  private readonly leads = inject(LeadsService);
  private readonly followUps = inject(FollowUpsService);
  private readonly notify = inject(NotifyService);

  readonly visible = model(false);
  readonly leadId = input<string | null>(null);
  readonly existing = input<FollowUp | null>(null);
  readonly start = input<Date | null>(null);
  readonly saved = output<FollowUp>();

  protected draft: FollowUpDraft = newFollowUpDraft();
  protected readonly saving = signal(false);

  constructor() {
    effect(() => {
      if (!this.visible()) return;
      const f = this.existing();
      if (f) {
        const start = new Date(f.startAt);
        this.draft = {
          type: f.type, title: f.title, startAt: start, durationMinutes: f.endAt ? Math.max(15, (new Date(f.endAt).getTime() - start.getTime()) / 60000) : 30,
          location: f.location ?? '', meetingLink: f.meetingLink ?? '', notes: f.notes ?? '', assignedToId: f.assignedTo.id,
          reminderMinutesBefore: f.reminderMinutesBefore,
        };
      } else this.draft = newFollowUpDraft(this.start() ?? undefined);
    });
  }

  protected save(): void {
    const f = this.existing();
    const leadId = this.leadId() ?? f?.leadId;
    if (!leadId) return;
    this.saving.set(true);
    const input = draftToInput(this.draft);
    (f ? this.followUps.update(f.id, input) : this.leads.scheduleFollowUp(leadId, input)).subscribe({
      next: (r) => {
        this.saving.set(false);
        this.visible.set(false);
        this.notify.success('Follow-up saved');
        this.saved.emit(r);
      },
      error: (e) => {
        this.saving.set(false);
        this.notify.error(e);
      },
    });
  }
}
