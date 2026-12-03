import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MenuItem } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DrawerModule } from 'primeng/drawer';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { MenuModule } from 'primeng/menu';
import { MultiSelectModule } from 'primeng/multiselect';
import { SelectModule } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { Subject, debounceTime } from 'rxjs';
import { saveBlob } from '../../../core/api/api.service';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { LayoutService } from '../../../core/layout/layout.service';
import { NotifyService } from '../../../core/notify/notify.service';
import { Avatar } from '../../../shared/avatar';
import { EmptyState } from '../../../shared/empty-state';
import { AgoPipe, CompactPipe } from '../../../shared/pipes';
import { LeadCard } from '../components/lead-card';
import { LogActivityDialog } from '../components/log-activity-dialog';
import { StatusChip } from '../components/status-chip';
import { LeadFilter, LeadListItem, sourceIcon, whatsAppLink } from '../models/crm.models';
import { CrmLookupsService } from '../services/crm-lookups.service';
import { LeadsService } from '../services/leads.service';

@Component({
  selector: 'app-leads-list',
  imports: [
    DatePipe, DecimalPipe, FormsModule, RouterLink, ButtonModule, DrawerModule, IconFieldModule, InputIconModule, InputTextModule, MenuModule,
    MultiSelectModule, SelectModule, TableModule, ToggleSwitchModule, Avatar, EmptyState, AgoPipe, CompactPipe, LeadCard, LogActivityDialog, StatusChip,
  ],
  template: `
    <div class="page">
      <!-- Search + actions -->
      <div class="mb-3 flex flex-wrap items-center gap-2">
        <p-iconfield class="min-w-0 flex-1 lg:max-w-sm">
          <p-inputicon class="pi pi-search" />
          <input pInputText class="w-full" placeholder="Search name, phone, page, tag…" [(ngModel)]="filter.search" (ngModelChange)="search$.next()" />
        </p-iconfield>
        <p-button icon="pi pi-filter" [label]="layout.isMobile() ? '' : 'Filters'" [badge]="activeFilters() ? '' + activeFilters() : undefined" severity="secondary" [outlined]="true" (onClick)="filtersOpen = true" />
        @if (!layout.isMobile()) {
          <span class="flex-1"></span>
          @if (can.export) { <p-button icon="pi pi-download" label="Export" severity="secondary" [outlined]="true" (onClick)="exportMenu.toggle($event)" />
            <p-menu #exportMenu [model]="exportItems" [popup]="true" appendTo="body" /> }
          @if (can.import) { <p-button icon="pi pi-cloud-download" label="Import" severity="secondary" [outlined]="true" routerLink="/crm/import" /> }
          @if (can.create) { <p-button icon="pi pi-plus" label="New lead" routerLink="/crm/leads/new" /> }
        }
      </div>

      <!-- Quick tabs -->
      <div class="-mx-3 mb-3 flex gap-2 overflow-x-auto px-3 pb-1 lg:mx-0 lg:px-0">
        @for (q of quick; track q.key) {
          <button class="chip shrink-0 border px-3 py-1.5 text-sm" [class.bg-teal-600]="quickKey === q.key" [class.text-white]="quickKey === q.key"
                  [class.border-teal-600]="quickKey === q.key" [class.bg-white]="quickKey !== q.key" [class.border-line]="quickKey !== q.key" (click)="setQuick(q.key)">{{ q.label }}</button>
        }
        @for (s of lookups.statuses(); track s.id) {
          <button class="chip shrink-0 border px-3 py-1.5 text-sm" [style.borderColor]="s.color" [style.background]="isOnlyStatus(s.id) ? s.color : '#fff'"
                  [style.color]="isOnlyStatus(s.id) ? '#fff' : s.color" (click)="toggleStatus(s.id)">{{ s.name }}</button>
        }
      </div>

      @if (selection.length && !layout.isMobile()) {
        <div class="mb-3 flex flex-wrap items-center gap-2 rounded-xl bg-teal-50 p-2 text-sm">
          <b class="px-2">{{ selection.length }} selected</b>
          @if (can.assign) { <p-select [options]="lookups.users()" optionLabel="fullName" optionValue="id" placeholder="Assign to…" (onChange)="bulkAssign($event.value)" appendTo="body" /> }
          @if (can.edit) { <p-select [options]="lookups.statuses()" optionLabel="name" optionValue="id" placeholder="Set status…" (onChange)="bulkStatus($event.value)" appendTo="body" /> }
          @if (can.delete) { <p-button label="Delete" icon="pi pi-trash" severity="danger" [text]="true" (onClick)="bulkDelete()" /> }
          <p-button label="Clear" [text]="true" (onClick)="selection = []" />
        </div>
      }

      @if (layout.isMobile()) {
        <p class="muted mb-2 px-1">{{ total() | number }} leads</p>
        <div class="overflow-hidden rounded-2xl shadow-sm">
          @for (l of leads(); track l.id) {
            <app-lead-card [lead]="l" (log)="openLog(l)" />
          } @empty {
            @if (!loading()) { <div class="bg-white"><app-empty icon="pi pi-users" title="No leads found" hint="Try another filter or add a lead." /></div> }
          }
        </div>
        @if (hasMore()) { <div class="p-3 text-center"><p-button label="Load more" [text]="true" [loading]="loading()" (onClick)="loadMore()" /></div> }
        @if (can.create) {
          <button class="fixed bottom-24 right-4 z-20 flex h-14 w-14 items-center justify-center rounded-2xl bg-teal-600 text-white shadow-lg active:scale-95" routerLink="/crm/leads/new" aria-label="New lead">
            <i class="pi pi-plus text-xl"></i></button>
        }
      } @else {
        <div class="card overflow-hidden !p-0">
          <p-table [value]="leads()" [lazy]="true" (onLazyLoad)="onLazy($event)" [paginator]="true" [rows]="filter.pageSize" [totalRecords]="total()"
                   [loading]="loading()" [rowsPerPageOptions]="[25, 50, 100]" dataKey="id" [(selection)]="selection" [rowHover]="true"
                   [sortField]="'createdAt'" [sortOrder]="-1" [scrollable]="true" currentPageReportTemplate="{first}–{last} of {totalRecords}" [showCurrentPageReport]="true">
            <ng-template #header>
              <tr>
                <th class="w-10"><p-tableHeaderCheckbox /></th>
                <th pSortableColumn="name">Lead <p-sortIcon field="name" /></th>
                <th>Contact</th>
                <th pSortableColumn="status">Status <p-sortIcon field="status" /></th>
                <th>Source</th>
                <th pSortableColumn="followers">Followers <p-sortIcon field="followers" /></th>
                <th>Owner</th>
                <th pSortableColumn="nextFollowUpAt">Next follow-up <p-sortIcon field="nextFollowUpAt" /></th>
                <th pSortableColumn="createdAt">Added <p-sortIcon field="createdAt" /></th>
              </tr>
            </ng-template>
            <ng-template #body let-l>
              <tr>
                <td><p-tableCheckbox [value]="l" /></td>
                <td class="min-w-56"><a [routerLink]="['/crm/leads', l.id]" class="font-medium text-ink hover:text-teal-700">{{ l.name }}</a>
                  @if (l.businessName) { <div class="text-xs text-muted">{{ l.businessName }}</div> }
                  @if (l.tags.length) { <div class="mt-1 flex flex-wrap gap-1">@for (t of l.tags; track t) { <span class="chip bg-slate-100 text-slate-600">{{ t }}</span> }</div> }</td>
                <td class="whitespace-nowrap">
                  @if (l.phone) { <a [href]="'tel:' + l.phone" class="hover:text-teal-700">{{ l.phone }}</a>
                    <a [href]="wa(l.whatsApp ?? l.phone)" target="_blank" rel="noopener" class="ml-2 text-green-600"><i class="pi pi-whatsapp"></i></a> }
                  @if (l.pageUrl) { <div class="max-w-48 truncate text-xs text-muted">{{ l.pageUrl }}</div> }
                </td>
                <td><app-status-chip [status]="l.status" /></td>
                <td class="whitespace-nowrap"><i [class]="icon(l.source.icon)" [style.color]="l.source.color"></i> {{ l.source.name }}</td>
                <td>{{ l.followersCount | compact }}</td>
                <td>@if (l.assignedTo) { <span class="flex items-center gap-2 whitespace-nowrap"><app-avatar [name]="l.assignedTo.fullName" [url]="l.assignedTo.avatarUrl" [size]="24" />{{ l.assignedTo.fullName }}</span> } @else { <span class="text-muted">Unassigned</span> }</td>
                <td class="whitespace-nowrap" [class.text-red-600]="l.nextFollowUpAt && isPast(l.nextFollowUpAt)">{{ l.nextFollowUpAt ? (l.nextFollowUpAt | date: 'd MMM, h:mm a') : '—' }}</td>
                <td class="whitespace-nowrap text-muted">{{ l.createdAt | ago }}</td>
              </tr>
            </ng-template>
            <ng-template #emptymessage><tr><td colspan="9"><app-empty icon="pi pi-users" title="No leads found" hint="Try another filter or add a lead." /></td></tr></ng-template>
          </p-table>
        </div>
      }
    </div>

    <!-- Filters -->
    <p-drawer [(visible)]="filtersOpen" header="Filters" [position]="layout.isMobile() ? 'bottom' : 'right'" [style]="layout.isMobile() ? { height: 'auto', maxHeight: '90vh' } : { width: '24rem' }">
      <div class="flex flex-col gap-4">
        <div class="field"><label>Status</label>
          <p-multiselect [options]="lookups.statuses()" optionLabel="name" optionValue="id" [(ngModel)]="filter.statusIds" display="chip" placeholder="Any" appendTo="body" /></div>
        <div class="field"><label>Source</label>
          <p-multiselect [options]="lookups.sources()" optionLabel="name" optionValue="id" [(ngModel)]="filter.sourceIds" display="chip" placeholder="Any" appendTo="body" /></div>
        @if (can.viewAll) {
          <div class="field"><label>Owner</label>
            <p-select [options]="lookups.users()" optionLabel="fullName" optionValue="id" [(ngModel)]="filter.assignedToId" placeholder="Anyone" [showClear]="true" appendTo="body" /></div>
          <label class="flex items-center justify-between"><span>Unassigned only</span><p-toggleswitch [(ngModel)]="filter.unassigned" /></label>
        }
        <div class="field"><label>Tag</label>
          <p-select [options]="lookups.tags()" [(ngModel)]="filter.tag" placeholder="Any" [showClear]="true" [filter]="true" appendTo="body" /></div>
        <div class="field"><label>Follow-up</label>
          <p-select [options]="followUpOptions" optionLabel="label" optionValue="value" [(ngModel)]="filter.followUp" placeholder="Any" [showClear]="true" appendTo="body" /></div>
        <label class="flex items-center justify-between"><span>Include closed (client, junk…)</span><p-toggleswitch [(ngModel)]="filter.includeClosed" /></label>
        <div class="flex gap-2 pt-2">
          <p-button label="Reset" severity="secondary" [outlined]="true" class="flex-1" styleClass="w-full" (onClick)="resetFilters()" />
          <p-button label="Apply" class="flex-1" styleClass="w-full" (onClick)="filtersOpen = false; reload()" />
        </div>
      </div>
    </p-drawer>

    @if (logLead(); as l) {
      <app-log-activity-dialog [(visible)]="logOpen" [leadId]="l.id" [leadName]="l.name" [status]="l.status" (saved)="reload()" />
    }
  `,
})
export class LeadsListPage implements OnInit {
  private readonly service = inject(LeadsService);
  private readonly notify = inject(NotifyService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly lookups = inject(CrmLookupsService);
  protected readonly layout = inject(LayoutService);
  private readonly auth = inject(AuthService);

  protected readonly can = {
    create: this.auth.hasPermission(P.leadsCreate), edit: this.auth.hasPermission(P.leadsEdit), delete: this.auth.hasPermission(P.leadsDelete),
    assign: this.auth.hasPermission(P.leadsAssign), export: this.auth.hasPermission(P.leadsExport), import: this.auth.hasPermission(P.leadsImport),
    viewAll: this.auth.hasPermission(P.leadsViewAll),
  };
  protected readonly icon = sourceIcon;
  protected readonly wa = whatsAppLink;
  protected readonly leads = signal<LeadListItem[]>([]);
  protected readonly total = signal(0);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly logLead = signal<LeadListItem | null>(null);
  protected logOpen = false;
  protected filtersOpen = false;
  protected selection: LeadListItem[] = [];
  protected quickKey = 'all';
  protected readonly search$ = new Subject<void>();
  protected filter: LeadFilter = this.defaultFilter();

  protected readonly quick = [
    { key: 'all', label: 'All' },
    { key: 'mine', label: 'Mine' },
    { key: 'today', label: 'Due today' },
    { key: 'overdue', label: 'Overdue' },
    { key: 'none', label: 'No follow-up' },
  ];
  protected readonly followUpOptions = [
    { label: 'Due today', value: 'today' }, { label: 'Overdue', value: 'overdue' }, { label: 'Upcoming', value: 'upcoming' }, { label: 'None planned', value: 'none' },
  ];
  protected readonly exportItems: MenuItem[] = [
    { label: 'Excel (.xlsx)', icon: 'pi pi-file-excel', command: () => this.export('xlsx') },
    { label: 'CSV', icon: 'pi pi-file', command: () => this.export('csv') },
  ];

  constructor() {
    this.search$.pipe(debounceTime(350)).subscribe(() => this.reload());
  }

  ngOnInit(): void {
    this.lookups.ensure();
    const q = this.route.snapshot.queryParamMap;
    if (q.get('status')) this.filter.statusIds = [q.get('status')!];
    if (q.get('importJobId')) this.filter.importJobId = q.get('importJobId');
    if (q.get('followUp')) {
      this.quickKey = q.get('followUp')!;
      this.filter.followUp = this.quickKey;
    }
    if (this.layout.isMobile()) this.reload();
  }

  protected activeFilters(): number {
    const f = this.filter;
    return (f.statusIds?.length ? 1 : 0) + (f.sourceIds?.length ? 1 : 0) + (f.assignedToId ? 1 : 0) + (f.unassigned ? 1 : 0) + (f.tag ? 1 : 0)
      + (f.followUp ? 1 : 0) + (f.includeClosed ? 0 : 1);
  }

  protected setQuick(key: string): void {
    this.quickKey = key;
    this.filter.mine = key === 'mine';
    this.filter.followUp = ['today', 'overdue', 'none'].includes(key) ? key : null;
    this.reload();
  }

  protected isOnlyStatus(id: string): boolean {
    return this.filter.statusIds?.length === 1 && this.filter.statusIds[0] === id;
  }

  protected toggleStatus(id: string): void {
    this.filter.statusIds = this.isOnlyStatus(id) ? [] : [id];
    this.reload();
  }

  protected resetFilters(): void {
    this.filter = this.defaultFilter();
    this.quickKey = 'all';
    this.filtersOpen = false;
    this.reload();
  }

  protected onLazy(e: TableLazyLoadEvent): void {
    this.filter.pageSize = e.rows ?? 25;
    this.filter.page = Math.floor((e.first ?? 0) / this.filter.pageSize) + 1;
    this.filter.sortBy = (e.sortField as string) ?? 'createdAt';
    this.filter.descending = e.sortOrder === -1;
    this.fetch(false);
  }

  protected reload(): void {
    this.filter.page = 1;
    this.selection = [];
    this.fetch(false);
  }

  protected loadMore(): void {
    this.filter.page++;
    this.fetch(true);
  }

  protected openLog(l: LeadListItem): void {
    this.logLead.set(l);
    this.logOpen = true;
  }

  protected isPast(d: string): boolean {
    return new Date(d).getTime() < Date.now();
  }

  protected bulkAssign(userId: string): void {
    this.service.assign(this.ids(), userId).subscribe({ next: (n) => this.afterBulk(`${n} lead(s) assigned`), error: (e) => this.notify.error(e) });
  }

  protected bulkStatus(statusId: string): void {
    this.service.bulkStatus(this.ids(), statusId).subscribe({ next: (n) => this.afterBulk(`${n} lead(s) updated`), error: (e) => this.notify.error(e) });
  }

  protected bulkDelete(): void {
    this.notify.confirm(`Delete ${this.selection.length} lead(s)?`, () =>
      this.service.bulkDelete(this.ids()).subscribe({ next: (n) => this.afterBulk(`${n} lead(s) deleted`), error: (e) => this.notify.error(e) }),
      { danger: true },
    );
  }

  private export(format: 'xlsx' | 'csv'): void {
    this.service.export(this.filter, format).subscribe({
      next: (blob) => saveBlob(blob, `leads-${new Date().toISOString().slice(0, 10)}.${format}`),
      error: (e) => this.notify.error(e),
    });
  }

  private ids(): string[] {
    return this.selection.map((l) => l.id);
  }

  private afterBulk(message: string): void {
    this.notify.success(message);
    this.reload();
  }

  private fetch(append: boolean): void {
    this.loading.set(true);
    this.service.list(this.filter).subscribe({
      next: (r) => {
        this.leads.set(append ? [...this.leads(), ...r.items] : r.items);
        this.total.set(r.totalCount);
        this.hasMore.set(r.hasNext);
        this.loading.set(false);
      },
      error: (e) => {
        this.loading.set(false);
        this.notify.error(e);
      },
    });
  }

  private defaultFilter(): LeadFilter {
    return {
      page: 1, pageSize: this.layout.isMobile() ? 30 : 25, search: '', statusIds: [], sourceIds: [], assignedToId: null, unassigned: false,
      mine: false, tag: null, followUp: null, includeClosed: true, sortBy: 'createdAt', descending: true, importJobId: null,
    };
  }
}
