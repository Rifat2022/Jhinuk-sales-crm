import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { LayoutService } from '../../../core/layout/layout.service';
import { NotifyService } from '../../../core/notify/notify.service';
import { EmptyState } from '../../../shared/empty-state';
import { FollowUpAction, FollowUpItem } from '../components/follow-up-item';
import { LogActivityDialog } from '../components/log-activity-dialog';
import { ScheduleFollowUpDialog } from '../components/schedule-follow-up-dialog';
import { FOLLOW_UP_ICONS, FollowUp } from '../models/crm.models';
import { CrmLookupsService } from '../services/crm-lookups.service';
import { FollowUpsService } from '../services/follow-ups.service';

interface Day {
  date: Date;
  key: string;
  inMonth: boolean;
  isToday: boolean;
  items: FollowUp[];
}

const dayKey = (d: Date) => `${d.getFullYear()}-${d.getMonth()}-${d.getDate()}`;

/** Month calendar of follow-ups and meetings. Phone: compact grid with dots and the selected day's list below. */
@Component({
  selector: 'app-calendar',
  imports: [DatePipe, FormsModule, RouterLink, ButtonModule, SelectModule, EmptyState, FollowUpItem, LogActivityDialog, ScheduleFollowUpDialog],
  template: `
    <div class="page">
      <div class="mb-3 flex flex-wrap items-center gap-2">
        <p-button icon="pi pi-chevron-left" [rounded]="true" [text]="true" (onClick)="shift(-1)" ariaLabel="Previous month" />
        <h2 class="min-w-40 text-center text-lg font-semibold">{{ month() | date: 'MMMM yyyy' }}</h2>
        <p-button icon="pi pi-chevron-right" [rounded]="true" [text]="true" (onClick)="shift(1)" ariaLabel="Next month" />
        <p-button label="Today" size="small" [outlined]="true" (onClick)="goToday()" />
        <span class="flex-1"></span>
        @if (viewAll) {
          <p-select [options]="userOptions()" optionLabel="label" optionValue="value" [(ngModel)]="who" (onChange)="load()" class="w-44" />
        }
      </div>

      <div class="card !p-2 lg:!p-0 lg:overflow-hidden">
        <div class="grid grid-cols-7 border-line text-center text-xs font-semibold uppercase text-muted lg:border-b">
          @for (d of weekdays; track d) { <div class="py-2">{{ d }}</div> }
        </div>
        <div class="grid grid-cols-7">
          @for (day of days(); track day.key) {
            @if (layout.isMobile()) {
              <button class="flex aspect-square flex-col items-center justify-center rounded-xl text-sm"
                      [class.text-slate-300]="!day.inMonth" [class.bg-teal-600]="day.key === selectedKey()" [class.text-white]="day.key === selectedKey()"
                      [class.font-bold]="day.isToday" [class.text-teal-700]="day.isToday && day.key !== selectedKey()" (click)="select(day)">
                {{ day.date.getDate() }}
                <span class="mt-0.5 flex h-1.5 gap-0.5">
                  @for (f of day.items.slice(0, 3); track f.id) {
                    <span class="h-1.5 w-1.5 rounded-full" [style.background]="day.key === selectedKey() ? '#fff' : (f.isOverdue ? '#dc2626' : f.leadStatus.color)"></span>
                  }
                </span>
              </button>
            } @else {
              <div class="group min-h-32 border-b border-r border-line p-1.5 text-left last:border-r-0 [&:nth-child(7n)]:border-r-0"
                   [class.bg-slate-50]="!day.inMonth" (click)="select(day)" (dblclick)="newAt(day)">
                <div class="mb-1 flex items-center justify-between">
                  <span class="flex h-7 w-7 items-center justify-center rounded-full text-sm" [class.bg-teal-600]="day.isToday" [class.text-white]="day.isToday"
                        [class.text-slate-400]="!day.inMonth">{{ day.date.getDate() }}</span>
                </div>
                @for (f of day.items.slice(0, 4); track f.id) {
                  <a [routerLink]="['/crm/leads', f.leadId]" class="mb-1 block truncate rounded-md px-1.5 py-0.5 text-xs"
                     [style.background]="(f.isOverdue ? '#dc2626' : f.leadStatus.color) + '1a'" [style.color]="f.isOverdue ? '#dc2626' : f.leadStatus.color"
                     [class.line-through]="f.status !== 'Scheduled'" [title]="f.title + ' — ' + f.leadName">
                    <i [class]="icons[f.type] + ' text-[10px]'"></i> {{ f.startAt | date: 'h:mm' }} {{ f.leadName }}
                  </a>
                }
                @if (day.items.length > 4) { <span class="px-1 text-xs text-muted">+{{ day.items.length - 4 }} more</span> }
              </div>
            }
          }
        </div>
      </div>

      <div class="mt-4">
        <div class="mb-2 flex items-center justify-between px-1">
          <h3 class="font-semibold">{{ selected() | date: 'EEEE, d MMMM' }}</h3>
          <span class="muted">{{ selectedItems().length }} item(s)</span>
        </div>
        <div class="card !p-0">
          @for (f of selectedItems(); track f.id) {
            <app-follow-up-item [followUp]="f" [canManage]="canManage" (action)="onAction(f, $event)" />
          } @empty { <app-empty icon="pi pi-calendar" title="Nothing on this day" hint="Schedule follow-ups from a lead's page." /> }
        </div>
      </div>
    </div>

    @if (current(); as f) {
      <app-log-activity-dialog [(visible)]="logOpen" [leadId]="f.leadId" [leadName]="f.leadName" [status]="f.leadStatus" [followUp]="f" (saved)="load()" />
      <app-schedule-follow-up-dialog [(visible)]="rescheduleOpen" [existing]="f" (saved)="load()" />
    }
  `,
})
export class CalendarPage implements OnInit {
  private readonly service = inject(FollowUpsService);
  private readonly notify = inject(NotifyService);
  private readonly auth = inject(AuthService);
  private readonly lookups = inject(CrmLookupsService);
  protected readonly layout = inject(LayoutService);
  protected readonly viewAll = this.auth.hasPermission(P.leadsViewAll);
  protected readonly canManage = this.auth.hasPermission(P.followUps);
  protected readonly icons = FOLLOW_UP_ICONS;
  protected readonly weekdays = ['Sat', 'Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri'];

  protected readonly month = signal(new Date(new Date().getFullYear(), new Date().getMonth(), 1));
  protected readonly selected = signal(new Date());
  protected readonly items = signal<FollowUp[]>([]);
  protected readonly current = signal<FollowUp | null>(null);
  protected who: string = 'me';
  protected logOpen = false;
  protected rescheduleOpen = false;

  protected readonly userOptions = computed(() => [
    { label: 'My calendar', value: 'me' },
    { label: 'Whole team', value: 'all' },
    ...this.lookups.users().map((u) => ({ label: u.fullName, value: u.id })),
  ]);

  /** 6-week grid starting on Saturday (Bangladesh work week). */
  protected readonly days = computed<Day[]>(() => {
    const first = this.month();
    const start = new Date(first);
    start.setDate(1 - ((first.getDay() + 1) % 7));
    const byDay = new Map<string, FollowUp[]>();
    for (const f of this.items()) {
      const k = dayKey(new Date(f.startAt));
      byDay.set(k, [...(byDay.get(k) ?? []), f]);
    }
    const today = dayKey(new Date());
    return Array.from({ length: 42 }, (_, i) => {
      const d = new Date(start);
      d.setDate(start.getDate() + i);
      const key = dayKey(d);
      return { date: d, key, inMonth: d.getMonth() === first.getMonth(), isToday: key === today, items: byDay.get(key) ?? [] };
    });
  });

  protected readonly selectedKey = computed(() => dayKey(this.selected()));
  protected readonly selectedItems = computed(() => this.days().find((d) => d.key === this.selectedKey())?.items
    ?? this.items().filter((f) => dayKey(new Date(f.startAt)) === this.selectedKey()));

  ngOnInit(): void {
    if (this.viewAll) this.lookups.ensure();
    this.load();
  }

  protected load(): void {
    const days = this.days();
    const from = days[0].date;
    const to = new Date(days[days.length - 1].date);
    to.setDate(to.getDate() + 1);
    const opts = this.who === 'all' ? { all: true } : this.who === 'me' ? {} : { assignedToId: this.who };
    this.service.range(from, to, opts).subscribe((list) => this.items.set(list));
  }

  protected shift(months: number): void {
    const m = this.month();
    this.month.set(new Date(m.getFullYear(), m.getMonth() + months, 1));
    this.selected.set(new Date(m.getFullYear(), m.getMonth() + months, 1));
    this.load();
  }

  protected goToday(): void {
    const t = new Date();
    this.month.set(new Date(t.getFullYear(), t.getMonth(), 1));
    this.selected.set(t);
    this.load();
  }

  protected select(day: Day): void {
    this.selected.set(day.date);
    if (!day.inMonth) {
      this.month.set(new Date(day.date.getFullYear(), day.date.getMonth(), 1));
      this.load();
    }
  }

  protected newAt(day: Day): void {
    this.select(day);
    this.notify.info('Open a lead and use "Schedule" to add a follow-up on this day.');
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
