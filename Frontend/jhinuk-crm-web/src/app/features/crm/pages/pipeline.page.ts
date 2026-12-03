import { DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { Subject, debounceTime } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { LayoutService } from '../../../core/layout/layout.service';
import { NotifyService } from '../../../core/notify/notify.service';
import { Avatar } from '../../../shared/avatar';
import { AgoPipe, CompactPipe } from '../../../shared/pipes';
import { LeadListItem, PipelineColumn, sourceIcon } from '../models/crm.models';
import { CrmLookupsService } from '../services/crm-lookups.service';
import { LeadsService } from '../services/leads.service';

/** Kanban board: drag a lead card to another column to change its status (desktop), or pick from the menu (phone). */
@Component({
  selector: 'app-pipeline',
  imports: [DecimalPipe, FormsModule, RouterLink, IconFieldModule, InputIconModule, InputTextModule, SelectModule, ToggleSwitchModule, Avatar, AgoPipe, CompactPipe],
  template: `
    <div class="p-3 lg:p-6">
      <div class="mb-3 flex flex-wrap items-center gap-2">
        <p-iconfield class="min-w-0 flex-1 lg:max-w-xs">
          <p-inputicon class="pi pi-search" />
          <input pInputText class="w-full" placeholder="Search" [(ngModel)]="search" (ngModelChange)="search$.next()" />
        </p-iconfield>
        <p-select [options]="lookups.sources()" optionLabel="name" optionValue="id" [(ngModel)]="sourceId" placeholder="All sources" [showClear]="true" (onChange)="load()" />
        @if (viewAll) {
          <p-select [options]="lookups.users()" optionLabel="fullName" optionValue="id" [(ngModel)]="assignedToId" placeholder="Everyone" [showClear]="true" (onChange)="load()" />
        }
        <label class="flex items-center gap-2 text-sm"><p-toggleswitch [(ngModel)]="mine" (onChange)="load()" />Mine</label>
      </div>

      <div class="flex snap-x snap-mandatory gap-3 overflow-x-auto pb-4" [style.height]="layout.isMobile() ? null : 'calc(100dvh - 14rem)'">
        @for (col of columns(); track col.status.id) {
          <section class="flex w-[85vw] shrink-0 snap-start flex-col rounded-2xl bg-slate-200/60 sm:w-72"
                   (dragover)="onDragOver($event, col)" (dragleave)="dragOver.set(null)" (drop)="onDrop($event, col)"
                   [class.ring-2]="dragOver() === col.status.id" [class.ring-teal-500]="dragOver() === col.status.id">
            <header class="flex items-center gap-2 p-3">
              <span class="h-3 w-3 rounded-full" [style.background]="col.status.color"></span>
              <span class="flex-1 font-semibold">{{ col.status.name }}</span>
              <span class="chip bg-white text-slate-700">{{ col.total }}</span>
            </header>
            @if (col.totalValue) { <p class="-mt-2 px-3 pb-2 text-xs text-muted">৳ {{ col.totalValue | number: '1.0-0' }}</p> }
            <div class="flex flex-1 flex-col gap-2 overflow-y-auto px-2 pb-2">
              @for (l of col.leads; track l.id) {
                <article class="cursor-grab rounded-xl bg-white p-3 shadow-sm active:cursor-grabbing" [draggable]="canEdit && !layout.isMobile()" (dragstart)="onDragStart($event, l, col)">
                  <a [routerLink]="['/crm/leads', l.id]" class="block">
                    <div class="flex items-start justify-between gap-2">
                      <span class="font-medium leading-tight">{{ l.name }}</span>
                      <i [class]="icon(l.source.icon)" [style.color]="l.source.color"></i>
                    </div>
                    @if (l.businessName) { <div class="truncate text-xs text-muted">{{ l.businessName }}</div> }
                    <div class="mt-2 flex items-center justify-between text-xs text-muted">
                      <span>@if (l.followersCount) { <i class="pi pi-users text-[10px]"></i> {{ l.followersCount | compact }} }</span>
                      @if (l.nextFollowUpAt) { <span [class.text-red-600]="past(l.nextFollowUpAt)"><i class="pi pi-calendar text-[10px]"></i> {{ l.nextFollowUpAt | ago }}</span> }
                      @if (l.assignedTo) { <app-avatar [name]="l.assignedTo.fullName" [url]="l.assignedTo.avatarUrl" [size]="22" /> }
                    </div>
                  </a>
                  @if (layout.isMobile() && canEdit) {
                    <select class="mt-2 w-full rounded-lg border border-line bg-slate-50 p-1.5 text-xs" [ngModel]="col.status.id" (ngModelChange)="move(l, col, $event)">
                      @for (s of lookups.statuses(); track s.id) { <option [value]="s.id">Move to: {{ s.name }}</option> }
                    </select>
                  }
                </article>
              } @empty { <p class="p-4 text-center text-xs text-muted">No leads</p> }
              @if (col.total > col.leads.length) {
                <a [routerLink]="['/crm/leads']" [queryParams]="{ status: col.status.id }" class="p-2 text-center text-xs font-medium text-teal-700">+{{ col.total - col.leads.length }} more</a>
              }
            </div>
          </section>
        }
      </div>
    </div>
  `,
})
export class PipelinePage implements OnInit {
  private readonly service = inject(LeadsService);
  private readonly notify = inject(NotifyService);
  private readonly auth = inject(AuthService);
  protected readonly lookups = inject(CrmLookupsService);
  protected readonly layout = inject(LayoutService);
  protected readonly canEdit = this.auth.hasPermission(P.leadsEdit);
  protected readonly viewAll = this.auth.hasPermission(P.leadsViewAll);
  protected readonly icon = sourceIcon;
  protected readonly columns = signal<PipelineColumn[]>([]);
  protected readonly dragOver = signal<string | null>(null);
  protected search = '';
  protected sourceId: string | null = null;
  protected assignedToId: string | null = null;
  protected mine = false;
  protected readonly search$ = new Subject<void>();
  private dragged: { lead: LeadListItem; from: PipelineColumn } | null = null;

  constructor() {
    this.search$.pipe(debounceTime(350)).subscribe(() => this.load());
  }

  ngOnInit(): void {
    this.lookups.ensure();
    this.load();
  }

  protected load(): void {
    this.service
      .pipeline({ mine: this.mine, assignedToId: this.assignedToId, sourceId: this.sourceId, search: this.search })
      .subscribe((c) => this.columns.set(c));
  }

  protected past(d: string): boolean {
    return new Date(d).getTime() < Date.now();
  }

  protected onDragStart(e: DragEvent, lead: LeadListItem, from: PipelineColumn): void {
    this.dragged = { lead, from };
    e.dataTransfer?.setData('text/plain', lead.id);
    if (e.dataTransfer) e.dataTransfer.effectAllowed = 'move';
  }

  protected onDragOver(e: DragEvent, col: PipelineColumn): void {
    if (!this.dragged || this.dragged.from.status.id === col.status.id) return;
    e.preventDefault();
    this.dragOver.set(col.status.id);
  }

  protected onDrop(e: DragEvent, to: PipelineColumn): void {
    e.preventDefault();
    this.dragOver.set(null);
    const d = this.dragged;
    this.dragged = null;
    if (d) this.move(d.lead, d.from, to.status.id);
  }

  protected move(lead: LeadListItem, from: PipelineColumn, statusId: string): void {
    if (from.status.id === statusId) return;
    const to = this.columns().find((c) => c.status.id === statusId);
    // Optimistic move; reload on failure.
    this.columns.update((cols) =>
      cols.map((c) =>
        c.status.id === from.status.id ? { ...c, total: c.total - 1, leads: c.leads.filter((x) => x.id !== lead.id) }
        : c.status.id === statusId ? { ...c, total: c.total + 1, leads: [{ ...lead, status: c.status }, ...c.leads] }
        : c,
      ),
    );
    this.service.changeStatus(lead.id, statusId).subscribe({
      next: () => this.notify.success(`${lead.name} → ${to?.status.name ?? 'new status'}`),
      error: (e) => {
        this.notify.error(e);
        this.load();
      },
    });
  }
}
