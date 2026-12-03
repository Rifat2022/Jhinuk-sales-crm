import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SelectModule } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { AuditCategory, AuditLog } from '../models/admin.models';
import { AdminSystemService } from '../services/admin-system.service';

@Component({
  selector: 'app-audit',
  imports: [DatePipe, FormsModule, SelectModule, TableModule, TagModule],
  template: `
    <div class="page">
      <div class="mb-3"><p-select [options]="categories" [(ngModel)]="category" placeholder="All categories" [showClear]="true" (onChange)="reload()" /></div>
      <div class="card overflow-hidden !p-0">
        <p-table [value]="rows()" [lazy]="true" (onLazyLoad)="load($event)" [paginator]="true" [rows]="50" [totalRecords]="total()" [loading]="loading()"
                 [scrollable]="true" dataKey="id" [expandedRowKeys]="expanded">
          <ng-template #header><tr><th>When</th><th>Category</th><th>Action</th><th>Summary</th><th>User</th><th>IP</th></tr></ng-template>
          <ng-template #body let-r>
            <tr>
              <td class="whitespace-nowrap">{{ r.createdAt | date: 'dd MMM yy, HH:mm' }}</td>
              <td><p-tag [value]="r.category" [severity]="r.category === 'Security' ? 'warn' : r.category === 'System' ? 'secondary' : 'info'" /></td>
              <td class="font-mono text-xs">{{ r.action }}</td>
              <td class="min-w-64">{{ r.summary ?? (r.entityType + ' ' + (r.entityId ?? '')) }}
                @if (r.changes) { <details class="mt-1"><summary class="cursor-pointer text-xs text-teal-700">Changes</summary><pre class="whitespace-pre-wrap break-all text-xs">{{ r.changes }}</pre></details> }</td>
              <td>{{ r.userEmail ?? '—' }}</td>
              <td class="text-xs">{{ r.ipAddress }}</td>
            </tr>
          </ng-template>
        </p-table>
      </div>
    </div>
  `,
})
export class AuditPage {
  private readonly service = inject(AdminSystemService);
  protected readonly rows = signal<AuditLog[]>([]);
  protected readonly total = signal(0);
  protected readonly loading = signal(false);
  protected readonly categories: AuditCategory[] = ['Data', 'Security', 'System'];
  protected category: AuditCategory | null = null;
  protected expanded = {};
  private page = 1;

  protected load(e: TableLazyLoadEvent): void {
    this.page = Math.floor((e.first ?? 0) / 50) + 1;
    this.fetch();
  }

  protected reload(): void {
    this.page = 1;
    this.fetch();
  }

  private fetch(): void {
    this.loading.set(true);
    this.service.audit({ page: this.page, pageSize: 50, category: this.category }).subscribe({
      next: (r) => {
        this.rows.set(r.items);
        this.total.set(r.totalCount);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }
}
