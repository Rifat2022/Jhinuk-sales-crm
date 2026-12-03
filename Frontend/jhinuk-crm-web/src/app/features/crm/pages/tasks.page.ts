import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SelectButtonModule } from 'primeng/selectbutton';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { NotifyService } from '../../../core/notify/notify.service';
import { EmptyState } from '../../../shared/empty-state';
import { FollowUpAction, FollowUpItem } from '../components/follow-up-item';
import { LogActivityDialog } from '../components/log-activity-dialog';
import { ScheduleFollowUpDialog } from '../components/schedule-follow-up-dialog';
import { Agenda, FollowUp } from '../models/crm.models';
import { FollowUpsService } from '../services/follow-ups.service';

/** Today's work: overdue, today and upcoming follow-ups, with one-tap call and "done". */
@Component({
  selector: 'app-tasks',
  imports: [FormsModule, SelectButtonModule, EmptyState, FollowUpItem, LogActivityDialog, ScheduleFollowUpDialog],
  template: `
    <div class="page max-w-4xl">
      @if (viewAll) {
        <p-selectbutton class="mb-4" [options]="scopes" [(ngModel)]="all" optionLabel="label" optionValue="value" [allowEmpty]="false" (onChange)="load()" />
      }
      <div class="mb-4 grid grid-cols-3 gap-2">
        <button class="kpi text-left" (click)="scrollTo('overdue')"><div class="kpi-value text-red-600">{{ agenda()?.overdue?.length ?? 0 }}</div><div class="kpi-label">Overdue</div></button>
        <button class="kpi text-left" (click)="scrollTo('today')"><div class="kpi-value text-teal-700">{{ agenda()?.today?.length ?? 0 }}</div><div class="kpi-label">Today</div></button>
        <button class="kpi text-left" (click)="scrollTo('upcoming')"><div class="kpi-value">{{ agenda()?.upcoming?.length ?? 0 }}</div><div class="kpi-label">Next 7 days</div></button>
      </div>

      @for (section of sections; track section.key) {
        <h3 [id]="section.key" class="mb-2 mt-5 flex items-center gap-2 px-1 text-sm font-semibold uppercase tracking-wide" [style.color]="section.color">
          <i [class]="section.icon"></i>{{ section.label }}</h3>
        <div class="card !p-0">
          @for (f of list(section.key); track f.id) {
            <app-follow-up-item [followUp]="f" [canManage]="canManage" (action)="onAction(f, $event)" />
          } @empty { <app-empty [icon]="section.icon" [title]="section.empty" /> }
        </div>
      }
    </div>

    @if (current(); as f) {
      <app-log-activity-dialog [(visible)]="logOpen" [leadId]="f.leadId" [leadName]="f.leadName" [status]="f.leadStatus" [followUp]="f" (saved)="load()" />
      <app-schedule-follow-up-dialog [(visible)]="rescheduleOpen" [existing]="f" (saved)="load()" />
    }
  `,
})
export class TasksPage implements OnInit {
  private readonly service = inject(FollowUpsService);
  private readonly notify = inject(NotifyService);
  private readonly auth = inject(AuthService);
  protected readonly viewAll = this.auth.hasPermission(P.leadsViewAll);
  protected readonly canManage = this.auth.hasPermission(P.followUps);
  protected readonly agenda = signal<Agenda | null>(null);
  protected readonly current = signal<FollowUp | null>(null);
  protected all = false;
  protected logOpen = false;
  protected rescheduleOpen = false;
  protected readonly scopes = [{ label: 'My tasks', value: false }, { label: 'Team', value: true }];
  protected readonly sections = [
    { key: 'overdue' as const, label: 'Overdue', icon: 'pi pi-exclamation-circle', color: '#dc2626', empty: 'Nothing overdue 🎉' },
    { key: 'today' as const, label: 'Today', icon: 'pi pi-sun', color: '#0f766e', empty: 'No follow-ups today' },
    { key: 'upcoming' as const, label: 'Upcoming', icon: 'pi pi-calendar', color: '#475569', empty: 'Nothing planned this week' },
  ];

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.service.agenda(this.all, 7).subscribe((a) => this.agenda.set(a));
  }

  protected list(key: 'overdue' | 'today' | 'upcoming'): FollowUp[] {
    return this.agenda()?.[key] ?? [];
  }

  protected scrollTo(id: string): void {
    document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  protected onAction(f: FollowUp, action: FollowUpAction): void {
    this.current.set(f);
    if (action === 'done') this.logOpen = true;
    else if (action === 'reschedule') this.rescheduleOpen = true;
    else
      this.notify.confirm('Cancel this follow-up?', () =>
        this.service.cancel(f.id, null).subscribe({ next: () => this.load(), error: (e) => this.notify.error(e) }),
      );
  }
}
