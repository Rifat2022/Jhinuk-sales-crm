import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MenuItem } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { MenuModule } from 'primeng/menu';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { LayoutService } from '../../../core/layout/layout.service';
import { NotifyService } from '../../../core/notify/notify.service';
import { Avatar } from '../../../shared/avatar';
import { EmptyState } from '../../../shared/empty-state';
import { AgoPipe, WordsPipe } from '../../../shared/pipes';
import { FollowUpAction, FollowUpItem } from '../components/follow-up-item';
import { LogActivityDialog } from '../components/log-activity-dialog';
import { ScheduleFollowUpDialog } from '../components/schedule-follow-up-dialog';
import { StatusChip } from '../components/status-chip';
import { ACTIVITY_ICONS, Activity, ActivityType, FollowUp, LeadDetail, externalUrl, sourceIcon, whatsAppLink } from '../models/crm.models';
import { CrmLookupsService } from '../services/crm-lookups.service';
import { FollowUpsService } from '../services/follow-ups.service';
import { LeadsService } from '../services/leads.service';

@Component({
  selector: 'app-lead-detail',
  imports: [
    DatePipe, FormsModule, ButtonModule, MenuModule, SelectModule, TabsModule, Avatar, EmptyState, AgoPipe,
    WordsPipe, FollowUpItem, LogActivityDialog, ScheduleFollowUpDialog, StatusChip,
  ],
  template: `
    @if (lead(); as l) {
      <div class="page">
        <!-- Header -->
        <div class="card mb-4">
          <div class="flex items-start gap-3">
            <app-avatar [name]="l.name" [size]="56" />
            <div class="min-w-0 flex-1">
              <div class="flex flex-wrap items-center gap-2">
                <h2 class="text-xl font-bold">{{ l.name }}</h2>
                <app-status-chip [status]="l.status" />
              </div>
              @if (l.businessName) { <p class="text-slate-600">{{ l.businessName }}</p> }
              <p class="muted mt-1">
                <i [class]="icon(l.source.icon)" [style.color]="l.source.color"></i> {{ l.source.name }}@if (l.sourceDetail) { · {{ l.sourceDetail }} }
                · added {{ l.createdAt | ago }}@if (l.createdBy) { by {{ l.createdBy.fullName }} }
              </p>
            </div>
            @if (can.edit || can.delete) {
              <p-button icon="pi pi-ellipsis-v" [rounded]="true" [text]="true" severity="secondary" (onClick)="menu.toggle($event)" />
              <p-menu #menu [model]="menuItems" [popup]="true" appendTo="body" />
            }
          </div>

          <!-- Quick actions (Android-style round buttons) -->
          <div class="mt-4 grid grid-cols-5 gap-2 border-t border-line pt-4 lg:flex lg:gap-6">
            @for (a of actions(l); track a.label) {
              @if (a.href) {
                <a [href]="a.href" [attr.target]="a.external ? '_blank' : null" rel="noopener" class="flex flex-col items-center gap-1 text-xs text-slate-600">
                  <span class="flex h-12 w-12 items-center justify-center rounded-full text-lg" [style.background]="a.color + '1a'" [style.color]="a.color"><i [class]="a.icon"></i></span>{{ a.label }}</a>
              } @else {
                <button class="flex flex-col items-center gap-1 text-xs text-slate-600" (click)="a.run!()">
                  <span class="flex h-12 w-12 items-center justify-center rounded-full text-lg" [style.background]="a.color + '1a'" [style.color]="a.color"><i [class]="a.icon"></i></span>{{ a.label }}</button>
              }
            }
          </div>

          <!-- Pipeline stage strip -->
          @if (can.edit) {
            <div class="-mx-4 mt-4 flex gap-2 overflow-x-auto border-t border-line px-4 pt-4">
              @for (s of lookups.statuses(); track s.id) {
                <button class="chip shrink-0 border px-3 py-1.5 text-sm transition" [style.borderColor]="s.color"
                        [style.background]="s.id === l.status.id ? s.color : 'transparent'" [style.color]="s.id === l.status.id ? '#fff' : s.color"
                        (click)="changeStatus(s.id)" [disabled]="s.id === l.status.id">{{ s.name }}</button>
              }
            </div>
          }
        </div>

        <div class="grid gap-4 lg:grid-cols-3">
          <!-- Details -->
          <div class="flex flex-col gap-4" [class.order-2]="layout.isMobile()">
            <div class="card">
              <h3 class="card-title">Details</h3>
              <dl class="space-y-2 text-sm">
                @for (row of details(l); track row.label) {
                  @if (row.value) {
                    <div class="flex justify-between gap-3"><dt class="text-muted">{{ row.label }}</dt>
                      <dd class="min-w-0 break-words text-right font-medium">
                        @if (row.link) { <a [href]="row.link" target="_blank" rel="noopener" class="text-teal-700">{{ row.value }}</a> } @else { {{ row.value }} }
                      </dd></div>
                  }
                }
              </dl>
              @if (l.tags.length) { <div class="mt-3 flex flex-wrap gap-1">@for (t of l.tags; track t) { <span class="chip bg-slate-100 text-slate-700">#{{ t }}</span> }</div> }
              @if (l.notes) { <p class="mt-3 whitespace-pre-line rounded-xl bg-amber-50 p-3 text-sm text-amber-900">{{ l.notes }}</p> }
            </div>
            <div class="card">
              <h3 class="card-title">Owner</h3>
              @if (can.assign) {
                <p-select [options]="lookups.users()" optionLabel="fullName" optionValue="id" [ngModel]="l.assignedTo?.id" (ngModelChange)="assign($event)"
                          placeholder="Unassigned" [showClear]="true" styleClass="w-full" appendTo="body" />
              } @else if (l.assignedTo) {
                <div class="flex items-center gap-2"><app-avatar [name]="l.assignedTo.fullName" [url]="l.assignedTo.avatarUrl" [size]="32" />{{ l.assignedTo.fullName }}</div>
              } @else { <span class="muted">Unassigned</span> }
              @if (l.assignedAt) { <p class="muted mt-2 text-xs">since {{ l.assignedAt | date: 'mediumDate' }}</p> }
            </div>
          </div>

          <!-- Timeline & follow-ups -->
          <div class="lg:col-span-2" [class.order-1]="layout.isMobile()">
            <p-tabs [(value)]="tab">
              <p-tablist>
                <p-tab value="timeline">Timeline ({{ l.activityCount }})</p-tab>
                <p-tab value="followups">Follow-ups ({{ l.openFollowUps }})</p-tab>
              </p-tablist>
              <p-tabpanels class="!bg-transparent !px-0">
                <p-tabpanel value="timeline">
                  <div class="card">
                    <ol class="relative ml-4 border-l-2 border-slate-100">
                      @for (a of activities(); track a.id) {
                        <li class="mb-5 ml-6">
                          <span class="absolute -left-[17px] flex h-8 w-8 items-center justify-center rounded-full ring-4 ring-white"
                                [style.background]="(a.toStatus?.color ?? '#0d9488') + '22'" [style.color]="a.toStatus?.color ?? '#0d9488'"><i [class]="actIcon(a.type)"></i></span>
                          <div class="flex flex-wrap items-center gap-2 text-sm">
                            <b>{{ a.type | words }}</b>
                            @if (a.outcome !== 'None') { <span class="chip bg-slate-100 text-slate-700">{{ a.outcome | words }}</span> }
                            @if (a.toStatus) {
                              @if (a.fromStatus) { <span class="text-xs text-muted">{{ a.fromStatus.name }} →</span> }
                              <app-status-chip [status]="a.toStatus" />
                            }
                            @if (a.durationMinutes) { <span class="text-xs text-muted">{{ a.durationMinutes }} min</span> }
                          </div>
                          @if (a.notes) { <p class="mt-1 whitespace-pre-line text-sm text-slate-700">{{ a.notes }}</p> }
                          <p class="mt-1 text-xs text-muted">{{ a.user?.fullName ?? 'System' }} · {{ a.occurredAt | date: 'd MMM yyyy, h:mm a' }}</p>
                        </li>
                      } @empty { <app-empty icon="pi pi-comments" title="No activity yet" hint="Log your first call or message." /> }
                    </ol>
                    @if (activitiesMore()) { <div class="text-center"><p-button label="Older activity" [text]="true" (onClick)="loadActivities(true)" /></div> }
                  </div>
                </p-tabpanel>
                <p-tabpanel value="followups">
                  <div class="card !p-0">
                    @for (f of followUps(); track f.id) {
                      <app-follow-up-item [followUp]="f" [showLead]="false" [canManage]="can.followUps" (action)="onFollowUp(f, $event)" />
                    } @empty { <app-empty icon="pi pi-calendar" title="Nothing scheduled" /> }
                    @if (can.followUps) { <div class="p-3"><p-button label="Schedule follow-up" icon="pi pi-calendar-plus" [outlined]="true" styleClass="w-full" (onClick)="schedule()" /></div> }
                  </div>
                </p-tabpanel>
              </p-tabpanels>
            </p-tabs>
          </div>
        </div>
      </div>

      <app-log-activity-dialog [(visible)]="logOpen" [leadId]="l.id" [leadName]="l.name" [status]="l.status" [followUp]="completing()" [initialType]="logType" (saved)="refresh()" />
      <app-schedule-follow-up-dialog [(visible)]="scheduleOpen" [leadId]="l.id" [existing]="editing()" (saved)="refresh()" />
    } @else {
      <div class="page"><div class="card h-64 animate-pulse"></div></div>
    }
  `,
})
export class LeadDetailPage implements OnInit {
  readonly id = input.required<string>();
  private readonly service = inject(LeadsService);
  private readonly followUpsApi = inject(FollowUpsService);
  private readonly notify = inject(NotifyService);
  private readonly router = inject(Router);
  private readonly auth = inject(AuthService);
  protected readonly lookups = inject(CrmLookupsService);
  protected readonly layout = inject(LayoutService);

  protected readonly can = {
    edit: this.auth.hasPermission(P.leadsEdit), delete: this.auth.hasPermission(P.leadsDelete), assign: this.auth.hasPermission(P.leadsAssign),
    log: this.auth.hasPermission(P.activitiesLog), followUps: this.auth.hasPermission(P.followUps),
  };
  protected readonly icon = sourceIcon;
  protected readonly lead = signal<LeadDetail | null>(null);
  protected readonly activities = signal<Activity[]>([]);
  protected readonly activitiesMore = signal(false);
  protected readonly followUps = signal<FollowUp[]>([]);
  protected readonly completing = signal<FollowUp | null>(null);
  protected readonly editing = signal<FollowUp | null>(null);
  protected tab = 'timeline';
  protected logOpen = false;
  protected scheduleOpen = false;
  protected logType: ActivityType = 'Call';
  private activityPage = 1;

  protected readonly menuItems: MenuItem[] = [
    { label: 'Edit lead', icon: 'pi pi-pencil', visible: this.can.edit, command: () => this.router.navigate(['/crm/leads', this.id(), 'edit']) },
    { label: 'Delete lead', icon: 'pi pi-trash', visible: this.can.delete, command: () => this.remove() },
  ];

  ngOnInit(): void {
    this.lookups.ensure();
    this.refresh();
  }

  protected refresh(): void {
    this.service.get(this.id()).subscribe((l) => this.lead.set(l));
    this.loadActivities();
    this.service.followUps(this.id()).subscribe((f) => this.followUps.set(f));
  }

  protected loadActivities(more = false): void {
    this.activityPage = more ? this.activityPage + 1 : 1;
    this.service.activities(this.id(), this.activityPage).subscribe((r) => {
      this.activities.set(more ? [...this.activities(), ...r.items] : r.items);
      this.activitiesMore.set(r.hasNext);
    });
  }

  protected actions(l: LeadDetail): { label: string; icon: string; color: string; href?: string | null; external?: boolean; run?: () => void }[] {
    const list: { label: string; icon: string; color: string; href?: string | null; external?: boolean; run?: () => void }[] = [];
    if (l.phone) list.push({ label: 'Call', icon: 'pi pi-phone', color: '#0d9488', href: `tel:${l.phone}` });
    if (l.phone || l.whatsApp) list.push({ label: 'WhatsApp', icon: 'pi pi-whatsapp', color: '#16a34a', href: whatsAppLink(l.whatsApp ?? l.phone), external: true });
    if (l.pageUrl) list.push({ label: 'Page', icon: icon(l.source.icon), color: l.source.color, href: externalUrl(l.pageUrl), external: true });
    if (this.can.log) list.push({ label: 'Log', icon: 'pi pi-pencil', color: '#2563eb', run: () => this.log('Call') });
    if (this.can.followUps) list.push({ label: 'Schedule', icon: 'pi pi-calendar-plus', color: '#ea580c', run: () => this.schedule() });
    return list;

    function icon(i: string) {
      return sourceIcon(i);
    }
  }

  protected details(l: LeadDetail): { label: string; value: string | null; link?: string | null }[] {
    const n = (v: number | null) => (v === null ? null : new Intl.NumberFormat('en').format(v));
    return [
      { label: 'Mobile', value: l.phone, link: l.phone ? `tel:${l.phone}` : null },
      { label: 'Alt. phone', value: l.alternatePhone },
      { label: 'WhatsApp', value: l.whatsApp },
      { label: 'Email', value: l.email, link: l.email ? `mailto:${l.email}` : null },
      { label: 'Page', value: l.pageUrl, link: externalUrl(l.pageUrl) },
      { label: 'Website', value: l.website, link: externalUrl(l.website) },
      { label: 'Category', value: l.category },
      { label: 'Followers', value: n(l.followersCount) },
      { label: 'Likes', value: n(l.likesCount) },
      { label: 'Posts', value: n(l.postsCount) },
      { label: 'Rating', value: l.rating?.toString() ?? null },
      { label: 'Est. value', value: l.estimatedValue ? `৳ ${n(l.estimatedValue)}` : null },
      { label: 'City', value: l.city },
      { label: 'Address', value: l.address },
      { label: 'Last contacted', value: l.lastContactedAt ? new Date(l.lastContactedAt).toLocaleString() : null },
      { label: 'Converted', value: l.convertedAt ? new Date(l.convertedAt).toLocaleDateString() : null },
    ];
  }

  protected actIcon(t: ActivityType): string {
    return ACTIVITY_ICONS[t] ?? 'pi pi-circle';
  }

  protected log(type: ActivityType): void {
    this.completing.set(null);
    this.logType = type;
    this.logOpen = true;
  }

  protected schedule(): void {
    this.editing.set(null);
    this.scheduleOpen = true;
  }

  protected onFollowUp(f: FollowUp, action: FollowUpAction): void {
    if (action === 'done') {
      this.completing.set(f);
      this.logOpen = true;
    } else if (action === 'reschedule') {
      this.editing.set(f);
      this.scheduleOpen = true;
    } else
      this.notify.confirm('Cancel this follow-up?', () =>
        this.followUpsApi.cancel(f.id, null).subscribe({ next: () => this.refresh(), error: (e) => this.notify.error(e) }),
      );
  }

  protected changeStatus(statusId: string): void {
    this.service.changeStatus(this.id(), statusId).subscribe({
      next: (l) => {
        this.lead.set(l);
        this.loadActivities();
        this.notify.success(`Moved to ${l.status.name}`);
      },
      error: (e) => this.notify.error(e),
    });
  }

  protected assign(userId: string | null): void {
    this.service.assign([this.id()], userId).subscribe({
      next: () => {
        this.notify.success(userId ? 'Lead assigned' : 'Lead unassigned');
        this.refresh();
      },
      error: (e) => this.notify.error(e),
    });
  }

  private remove(): void {
    this.notify.confirm('Delete this lead?', () =>
      this.service.delete(this.id()).subscribe({
        next: () => {
          this.notify.success('Lead deleted');
          void this.router.navigateByUrl('/crm/leads');
        },
        error: (e) => this.notify.error(e),
      }),
      { danger: true },
    );
  }
}
