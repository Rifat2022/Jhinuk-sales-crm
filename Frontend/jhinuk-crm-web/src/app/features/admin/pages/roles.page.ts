import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { DrawerModule } from 'primeng/drawer';
import { InputTextModule } from 'primeng/inputtext';
import { TagModule } from 'primeng/tag';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { LayoutService } from '../../../core/layout/layout.service';
import { NotifyService } from '../../../core/notify/notify.service';
import { Permission, Role, RoleInput } from '../models/admin.models';
import { AdminSystemService } from '../services/admin-system.service';
import { PermissionMatrix } from './permission-matrix';

@Component({
  selector: 'app-roles',
  imports: [FormsModule, ButtonModule, DrawerModule, InputTextModule, TagModule, PermissionMatrix],
  template: `
    <div class="page">
      <div class="page-head">
        <p class="muted">Roles bundle permissions. Give users roles, and extra permissions where needed.</p>
        @if (canManage) { <p-button label="New role" icon="pi pi-plus" (onClick)="edit(null)" /> }
      </div>
      <div class="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
        @for (r of roles(); track r.id) {
          <button class="card text-left transition hover:border-teal-400 hover:shadow" (click)="edit(r)">
            <div class="flex items-center justify-between">
              <span class="flex items-center gap-2 text-lg font-semibold"><i class="pi pi-shield text-teal-600"></i>{{ r.name }}</span>
              @if (r.isSystem) { <p-tag value="System" severity="secondary" /> }
            </div>
            <p class="muted mt-1 min-h-10">{{ r.description }}</p>
            <div class="mt-3 flex gap-4 text-sm"><span><b>{{ r.userCount }}</b> users</span><span><b>{{ r.permissions.length }}</b> permissions</span></div>
          </button>
        }
      </div>
    </div>

    <p-drawer [(visible)]="open" [position]="layout.isMobile() ? 'bottom' : 'right'" [style]="layout.isMobile() ? { height: '92vh' } : { width: '44rem' }"
              [header]="form.name ? form.name : 'New role'">
      <div class="flex flex-col gap-4">
        <div class="field"><label>Name</label><input pInputText [(ngModel)]="form.name" [disabled]="!!current?.isSystem || !canManage" /></div>
        <div class="field"><label>Description</label><input pInputText [(ngModel)]="form.description" [disabled]="!canManage" /></div>
        @if (current?.name === 'SuperAdmin') {
          <p class="rounded-xl bg-amber-50 p-3 text-sm text-amber-800">SuperAdmin always has every permission.</p>
        } @else {
          <app-permission-matrix [permissions]="permissions()" [(selected)]="form.permissions" [readonly]="!canManage" />
        }
      </div>
      <ng-template #footer>
        @if (canManage) {
          <div class="flex justify-between gap-2">
            @if (current && !current.isSystem) { <p-button label="Delete" severity="danger" [text]="true" icon="pi pi-trash" (onClick)="remove()" /> } @else { <span></span> }
            <p-button label="Save" icon="pi pi-check" (onClick)="save()" [loading]="saving()" />
          </div>
        }
      </ng-template>
    </p-drawer>
  `,
})
export class RolesPage implements OnInit {
  private readonly service = inject(AdminSystemService);
  private readonly notify = inject(NotifyService);
  protected readonly layout = inject(LayoutService);
  protected readonly canManage = inject(AuthService).hasPermission(P.rolesManage);
  protected readonly roles = signal<Role[]>([]);
  protected readonly permissions = signal<Permission[]>([]);
  protected readonly saving = signal(false);
  protected open = false;
  protected current: Role | null = null;
  protected form: RoleInput = { name: '', description: null, permissions: [] };

  ngOnInit(): void {
    this.load();
    this.service.permissions().subscribe((p) => this.permissions.set(p));
  }

  protected edit(role: Role | null): void {
    this.current = role;
    this.form = role ? { name: role.name, description: role.description, permissions: [...role.permissions] } : { name: '', description: null, permissions: [] };
    this.open = true;
  }

  protected save(): void {
    this.saving.set(true);
    const req = this.current ? this.service.updateRole(this.current.id, this.form) : this.service.createRole(this.form);
    req.subscribe({
      next: () => {
        this.saving.set(false);
        this.open = false;
        this.notify.success('Role saved');
        this.load();
      },
      error: (e) => {
        this.saving.set(false);
        this.notify.error(e);
      },
    });
  }

  protected remove(): void {
    const role = this.current;
    if (!role) return;
    this.notify.confirm(`Delete role "${role.name}"?`, () =>
      this.service.deleteRole(role.id).subscribe({
        next: () => {
          this.open = false;
          this.load();
        },
        error: (e) => this.notify.error(e),
      }),
      { danger: true },
    );
  }

  private load(): void {
    this.service.roles().subscribe((r) => this.roles.set(r));
  }
}
