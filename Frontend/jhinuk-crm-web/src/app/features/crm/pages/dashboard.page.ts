import { DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ChartModule } from 'primeng/chart';
import { SelectButtonModule } from 'primeng/selectbutton';
import { SelectModule } from 'primeng/select';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { Avatar } from '../../../shared/avatar';
import { CrmDashboard } from '../models/crm.models';
import { CrmAdminService } from '../services/crm-admin.service';

@Component({
  selector: 'app-dashboard',
  imports: [DecimalPipe, FormsModule, RouterLink, ChartModule, SelectButtonModule, SelectModule, Avatar],
  template: `
    <div class="page">
      <div class="page-head">
        <div>
          <h2 class="page-title">Hi, {{ firstName() }} 👋</h2>
          <p class="muted">{{ d()?.isTeamView ? 'Team overview' : 'Your work' }} · last {{ days }} days</p>
        </div>
        <div class="flex gap-2">
          @if (viewAll) {
            <p-selectbutton [options]="scopes" [(ngModel)]="team" optionLabel="label" optionValue="value" [allowEmpty]="false" (onChange)="load()" />
          }
          <p-select [options]="ranges" optionLabel="label" optionValue="value" [(ngModel)]="days" (onChange)="load()" class="w-32" />
        </div>
      </div>

      @if (d(); as d) {
        <!-- Today strip -->
        <div class="mb-4 grid grid-cols-3 gap-3">
          <a routerLink="/crm/tasks" class="rounded-2xl bg-gradient-to-br from-red-500 to-rose-500 p-4 text-white shadow-sm">
            <div class="text-2xl font-bold">{{ d.followUpsOverdue }}</div><div class="text-xs opacity-90">Overdue follow-ups</div></a>
          <a routerLink="/crm/tasks" class="rounded-2xl bg-gradient-to-br from-teal-600 to-cyan-500 p-4 text-white shadow-sm">
            <div class="text-2xl font-bold">{{ d.followUpsToday }}</div><div class="text-xs opacity-90">Due today</div></a>
          <div class="rounded-2xl bg-gradient-to-br from-indigo-500 to-violet-500 p-4 text-white shadow-sm">
            <div class="text-2xl font-bold">{{ d.contactsToday }}</div><div class="text-xs opacity-90">Contacts today</div></div>
        </div>

        <div class="mb-4 grid grid-cols-2 gap-3 lg:grid-cols-4">
          <div class="kpi"><div class="kpi-label">Open leads</div><div class="kpi-value">{{ d.openLeads | number }}</div><div class="text-xs text-muted">of {{ d.totalLeads | number }} total</div></div>
          <div class="kpi"><div class="kpi-label">New leads</div><div class="kpi-value">{{ d.newLeads | number }}</div><div class="text-xs text-muted">in {{ days }} days</div></div>
          <div class="kpi"><div class="kpi-label">Converted</div><div class="kpi-value text-green-600">{{ d.conversions | number }}</div><div class="text-xs text-muted">{{ d.conversionRate | number: '1.0-1' }}% conversion</div></div>
          <div class="kpi"><div class="kpi-label">Pipeline value</div><div class="kpi-value">৳{{ d.pipelineValue | number: '1.0-0' }}</div><div class="text-xs text-muted">open leads</div></div>
        </div>

        @if (d.unassignedLeads || d.leadsWithoutFollowUp) {
          <div class="mb-4 flex flex-col gap-2 sm:flex-row">
            @if (d.unassignedLeads && viewAll) {
              <a routerLink="/crm/leads" class="flex flex-1 items-center gap-3 rounded-2xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900">
                <i class="pi pi-user-plus text-lg"></i><span><b>{{ d.unassignedLeads }}</b> leads have no owner</span><i class="pi pi-angle-right ml-auto"></i></a>
            }
            @if (d.leadsWithoutFollowUp) {
              <a routerLink="/crm/leads" [queryParams]="{ followUp: 'none' }" class="flex flex-1 items-center gap-3 rounded-2xl border border-sky-200 bg-sky-50 p-3 text-sm text-sky-900">
                <i class="pi pi-calendar-times text-lg"></i><span><b>{{ d.leadsWithoutFollowUp }}</b> open leads have no next step</span><i class="pi pi-angle-right ml-auto"></i></a>
            }
          </div>
        }

        <div class="grid gap-4 lg:grid-cols-3">
          <div class="card lg:col-span-2">
            <h3 class="card-title">Activity trend</h3>
            <p-chart type="line" [data]="trendData()" [options]="lineOptions" height="260px" />
          </div>
          <div class="card">
            <h3 class="card-title">Leads by source</h3>
            <p-chart type="doughnut" [data]="sourceData()" [options]="doughnutOptions" height="260px" />
          </div>
          <div class="card lg:col-span-2">
            <h3 class="card-title">Pipeline by status</h3>
            @for (s of d.byStatus; track s.id) {
              <a routerLink="/crm/leads" [queryParams]="{ status: s.id }" class="mb-2 flex items-center gap-3 text-sm">
                <span class="w-28 shrink-0 truncate">{{ s.name }}</span>
                <span class="h-3 flex-1 overflow-hidden rounded-full bg-slate-100">
                  <span class="block h-full rounded-full" [style.width.%]="pct(s.count)" [style.background]="s.color"></span></span>
                <b class="w-10 text-right">{{ s.count }}</b>
              </a>
            }
          </div>
          @if (d.isTeamView && d.leaderboard.length) {
            <div class="card">
              <h3 class="card-title">Leaderboard</h3>
              @for (r of d.leaderboard; track r.user.id; let i = $index) {
                <div class="flex items-center gap-3 border-b border-line py-2 last:border-0">
                  <span class="w-5 text-center font-bold text-muted">{{ i + 1 }}</span>
                  <app-avatar [name]="r.user.fullName" [url]="r.user.avatarUrl" [size]="32" />
                  <div class="min-w-0 flex-1">
                    <div class="truncate text-sm font-medium">{{ r.user.fullName }}</div>
                    <div class="text-xs text-muted">{{ r.contacts }} contacts · {{ r.openLeads }} open @if (r.followUpsOverdue) {· <span class="text-red-600">{{ r.followUpsOverdue }} overdue</span>}</div>
                  </div>
                  <span class="chip bg-green-50 text-green-700"><i class="pi pi-trophy text-[10px]"></i>{{ r.conversions }}</span>
                </div>
              }
            </div>
          }
        </div>
      } @else {
        <div class="grid grid-cols-2 gap-3 lg:grid-cols-4">@for (i of [1, 2, 3, 4]; track i) { <div class="kpi h-24 animate-pulse"></div> }</div>
      }
    </div>
  `,
})
export class DashboardPage implements OnInit {
  private readonly service = inject(CrmAdminService);
  private readonly auth = inject(AuthService);
  protected readonly viewAll = this.auth.hasPermission(P.leadsViewAll);
  protected readonly d = signal<CrmDashboard | null>(null);
  protected team = this.viewAll;
  protected days = 30;
  protected readonly scopes = [{ label: 'Me', value: false }, { label: 'Team', value: true }];
  protected readonly ranges = [{ label: '7 days', value: 7 }, { label: '30 days', value: 30 }, { label: '90 days', value: 90 }];
  protected readonly firstName = computed(() => this.auth.user()?.fullName.split(' ')[0] ?? '');

  protected readonly trendData = computed(() => {
    const t = this.d()?.trend ?? [];
    const labels = t.map((x) => new Date(x.date).toLocaleDateString('en', { day: 'numeric', month: 'short' }));
    const line = (label: string, data: number[], color: string) => ({ label, data, borderColor: color, backgroundColor: color + '22', fill: true, tension: 0.35, pointRadius: 0 });
    return {
      labels,
      datasets: [
        line('New leads', t.map((x) => x.newLeads), '#2563eb'),
        line('Contacts', t.map((x) => x.contacts), '#0d9488'),
        line('Conversions', t.map((x) => x.conversions), '#16a34a'),
      ],
    };
  });

  protected readonly sourceData = computed(() => {
    const s = this.d()?.bySource ?? [];
    return { labels: s.map((x) => x.name), datasets: [{ data: s.map((x) => x.count), backgroundColor: s.map((x) => x.color), borderWidth: 0 }] };
  });

  protected readonly lineOptions = {
    maintainAspectRatio: false,
    interaction: { mode: 'index', intersect: false },
    plugins: { legend: { position: 'bottom', labels: { usePointStyle: true, boxWidth: 8 } } },
    scales: { x: { grid: { display: false }, ticks: { maxTicksLimit: 8 } }, y: { beginAtZero: true, ticks: { precision: 0 } } },
  };
  protected readonly doughnutOptions = { maintainAspectRatio: false, cutout: '65%', plugins: { legend: { position: 'bottom', labels: { usePointStyle: true, boxWidth: 8 } } } };

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.service.dashboard(this.team, this.days).subscribe((d) => this.d.set(d));
  }

  protected pct(count: number): number {
    const max = Math.max(1, ...(this.d()?.byStatus.map((s) => s.count) ?? [1]));
    return (count / max) * 100;
  }
}
