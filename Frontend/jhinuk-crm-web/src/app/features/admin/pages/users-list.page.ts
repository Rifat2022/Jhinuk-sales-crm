import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { IconFieldModule } from 'primeng/iconfield';
import { InputIconModule } from 'primeng/inputicon';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { Subject, debounceTime } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { LayoutService } from '../../../core/layout/layout.service';
import { Avatar } from '../../../shared/avatar';
import { EmptyState } from '../../../shared/empty-state';
import { AgoPipe } from '../../../shared/pipes';
import { Role, UserFilter, UserListItem } from '../models/admin.models';
import { AdminSystemService } from '../services/admin-system.service';
import { AdminUsersService } from '../services/admin-users.service';

@Component({
  selector: 'app-users-list',
  imports: [
    DatePipe, FormsModule, RouterLink, ButtonModule, InputTextModule, IconFieldModule, InputIconModule, SelectModule, TableModule, TagModule,
    Avatar, EmptyState, AgoPipe,
  ],
  template: `
    <div class="page">
      <div class="page-head">
        <h2 class="page-title hidden lg:block">Users</h2>
        <div class="flex w-full flex-wrap gap-2 lg:w-auto">
          <p-iconfield class="min-w-0 flex-1 lg:w-72">
            <p-inputicon class="pi pi-search" />
            <input pInputText class="w-full" placeholder="Search name, email, mobile" [(ngModel)]="filter.search" (ngModelChange)="search$.next()" />
          </p-iconfield>
          <p-select [options]="types" [(ngModel)]="filter.userType" placeholder="Type" [showClear]="true" (onChange)="reload()" class="w-32" />
          <p-select [options]="roles()" optionLabel="name" optionValue="name" [(ngModel)]="filter.role" placeholder="Role" [showClear]="true" (onChange)="reload()" class="w-40" />
          @if (canCreate) { <p-button label="New user" icon="pi pi-plus" routerLink="/admin/users/new" class="hidden lg:block" /> }
        </div>
      </div>

      @if (layout.isMobile()) {
        <div class="card !p-0">
          @for (u of users(); track u.id) {
            <a class="list-row" [routerLink]="['/admin/users', u.id]">
              <app-avatar [name]="u.fullName" [url]="u.avatarUrl" [size]="44" />
              <div class="min-w-0 flex-1">
                <div class="flex items-center gap-2 font-medium">{{ u.fullName }}
                  @if (!u.isActive) { <p-tag value="Disabled" severity="danger" /> }</div>
                <div class="muted truncate">{{ u.roles.join(', ') || u.userType }}</div>
                <div class="text-xs text-slate-400">Last login {{ u.lastLoginAt | ago }}</div>
              </div>
              @if (u.activeSessions > 0) { <span class="chip bg-teal-50 text-teal-700"><i class="pi pi-circle-fill text-[6px]"></i>{{ u.activeSessions }}</span> }
            </a>
          } @empty { <app-empty icon="pi pi-users" title="No users found" /> }
          @if (hasMore()) { <div class="p-3 text-center"><p-button label="Load more" [text]="true" (onClick)="loadMore()" /></div> }
        </div>
        @if (canCreate) {
          <button class="fixed bottom-24 right-4 z-20 flex h-14 w-14 items-center justify-center rounded-2xl bg-teal-600 text-white shadow-lg active:scale-95" routerLink="/admin/users/new" aria-label="New user">
            <i class="pi pi-plus text-xl"></i></button>
        }
      } @else {
        <div class="card !p-0 overflow-hidden">
          <p-table [value]="users()" [lazy]="true" (onLazyLoad)="onLazy($event)" [paginator]="true" [rows]="filter.pageSize" [totalRecords]="total()"
                   [loading]="loading()" [rowsPerPageOptions]="[20, 50, 100]" [rowHover]="true" dataKey="id">
            <ng-template #header>
              <tr><th>User</th><th>Type</th><th>Roles</th><th>Status</th><th>Last login</th><th>Devices</th><th></th></tr>
            </ng-template>
            <ng-template #body let-u>
              <tr class="cursor-pointer" (click)="open(u)">
                <td><div class="flex items-center gap-3"><app-avatar [name]="u.fullName" [url]="u.avatarUrl" [size]="36" />
                  <div><div class="font-medium">{{ u.fullName }}</div><div class="text-xs text-muted">{{ u.email ?? u.phoneNumber }}</div></div></div></td>
                <td>{{ u.userType }}</td>
                <td><div class="flex flex-wrap gap-1">@for (r of u.roles; track r) { <p-tag [value]="r" severity="info" /> }</div></td>
                <td><p-tag [value]="u.isActive ? 'Active' : 'Disabled'" [severity]="u.isActive ? 'success' : 'danger'" /></td>
                <td>{{ u.lastLoginAt ? (u.lastLoginAt | date: 'dd MMM yyyy, h:mm a') : 'Never' }}</td>
                <td>{{ u.activeSessions }}</td>
                <td class="text-right"><i class="pi pi-angle-right text-slate-400"></i></td>
              </tr>
            </ng-template>
            <ng-template #emptymessage><tr><td colspan="7"><app-empty icon="pi pi-users" title="No users found" /></td></tr></ng-template>
          </p-table>
        </div>
      }
    </div>
  `,
})
export class UsersListPage implements OnInit {
  private readonly service = inject(AdminUsersService);
  private readonly system = inject(AdminSystemService);
  private readonly router = inject(Router);
  protected readonly layout = inject(LayoutService);
  protected readonly canCreate = inject(AuthService).hasPermission(P.usersCreate);

  protected readonly users = signal<UserListItem[]>([]);
  protected readonly total = signal(0);
  protected readonly loading = signal(false);
  protected readonly hasMore = signal(false);
  protected readonly roles = signal<Role[]>([]);
  protected readonly types = ['Employee', 'Customer'];
  protected filter: UserFilter = { page: 1, pageSize: 20, search: '', userType: null, role: null };
  protected readonly search$ = new Subject<void>();

  constructor() {
    this.search$.pipe(debounceTime(350)).subscribe(() => this.reload());
  }

  ngOnInit(): void {
    this.system.roles().subscribe({ next: (r) => this.roles.set(r), error: () => undefined });
    if (this.layout.isMobile()) this.reload();
  }

  protected onLazy(e: TableLazyLoadEvent): void {
    this.filter.pageSize = e.rows ?? 20;
    this.filter.page = Math.floor((e.first ?? 0) / this.filter.pageSize) + 1;
    this.fetch(false);
  }

  protected reload(): void {
    this.filter.page = 1;
    this.fetch(false);
  }

  protected loadMore(): void {
    this.filter.page++;
    this.fetch(true);
  }

  protected open(u: UserListItem): void {
    void this.router.navigate(['/admin/users', u.id]);
  }

  private fetch(append: boolean): void {
    this.loading.set(true);
    this.service.list(this.filter).subscribe({
      next: (r) => {
        this.users.set(append ? [...this.users(), ...r.items] : r.items);
        this.total.set(r.totalCount);
        this.hasMore.set(r.hasNext);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }
}
