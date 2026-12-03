import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { PasswordModule } from 'primeng/password';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { NotifyService } from '../../../core/notify/notify.service';
import { Avatar } from '../../../shared/avatar';
import { fromDateOnly, toDateOnly } from '../../../shared/dates';
import { LoginHistory, Session, toProfileInput } from '../../profile/models/profile.models';
import { LoginHistoryList } from '../../profile/pages/login-history-list';
import { SessionList } from '../../profile/pages/session-list';
import { AdminUpdateUserInput, Permission, Role, UserDetail } from '../models/admin.models';
import { AdminSystemService } from '../services/admin-system.service';
import { AdminUsersService } from '../services/admin-users.service';
import { PermissionMatrix } from './permission-matrix';

@Component({
  selector: 'app-user-detail',
  imports: [
    DatePipe, FormsModule, ButtonModule, CheckboxModule, DatePickerModule, DialogModule, InputTextModule, PasswordModule, SelectModule, TabsModule,
    TagModule, ToggleSwitchModule, Avatar, SessionList, LoginHistoryList, PermissionMatrix,
  ],
  template: `
    <div class="page">
      @if (user(); as u) {
        <div class="card mb-4 flex flex-col gap-4 sm:flex-row sm:items-center">
          <app-avatar [name]="u.profile.fullName" [url]="u.profile.avatarUrl" [size]="64" />
          <div class="min-w-0 flex-1">
            <h2 class="text-xl font-bold">{{ u.profile.fullName }}</h2>
            <p class="muted">{{ u.profile.email ?? '' }} {{ u.profile.phoneNumber ?? '' }}</p>
            <div class="mt-1 flex flex-wrap gap-1">
              <p-tag [value]="u.profile.userType" severity="secondary" />
              @for (r of u.profile.roles; track r) { <p-tag [value]="r" severity="info" /> }
              <p-tag [value]="u.isActive ? 'Active' : 'Disabled'" [severity]="u.isActive ? 'success' : 'danger'" />
              @if (u.isLockedOut) { <p-tag value="Locked out" severity="warn" /> }
            </div>
          </div>
          <div class="flex flex-wrap gap-2">
            @if (can.edit) { <p-button label="Reset password" icon="pi pi-key" severity="secondary" [outlined]="true" size="small" (onClick)="pwDialog = true" /> }
            @if (can.revoke) { <p-button label="Sign out everywhere" icon="pi pi-sign-out" severity="danger" [outlined]="true" size="small" (onClick)="revokeAll()" /> }
          </div>
        </div>

        <p-tabs [(value)]="tab" scrollable>
          <p-tablist>
            <p-tab value="profile">Profile</p-tab>
            <p-tab value="access">Roles & access</p-tab>
            @if (can.sessions) {
              <p-tab value="sessions" (click)="loadSessions()">Devices</p-tab>
              <p-tab value="history" (click)="loadHistory()">Login history</p-tab>
            }
          </p-tablist>
          <p-tabpanels class="!bg-transparent !px-0">
            <p-tabpanel value="profile">
              <form class="card" (ngSubmit)="saveProfile()">
                <div class="grid-form">
                  <div class="field sm:col-span-2"><label>Full name</label><input pInputText name="fn" [(ngModel)]="form.profile.fullName" [disabled]="!can.edit" /></div>
                  <div class="field"><label>Email</label><input pInputText name="em" [(ngModel)]="form.email" [disabled]="!can.edit" /></div>
                  <div class="field"><label>Mobile</label><input pInputText name="ph" [(ngModel)]="form.phone" [disabled]="!can.edit" /></div>
                  <div class="field"><label>Designation</label><input pInputText name="ds" [(ngModel)]="form.profile.designation" [disabled]="!can.edit" /></div>
                  <div class="field"><label>Department</label><input pInputText name="dp" [(ngModel)]="form.profile.department" [disabled]="!can.edit" /></div>
                  <div class="field"><label>Employee code</label><input pInputText name="ec" [(ngModel)]="form.employeeCode" [disabled]="!can.edit" /></div>
                  <div class="field"><label>Joining date</label><p-datepicker name="jd" [(ngModel)]="joining" dateFormat="dd/mm/yy" [showIcon]="true" appendTo="body" [disabled]="!can.edit" /></div>
                  <div class="field"><label>WhatsApp</label><input pInputText name="wa" [(ngModel)]="form.profile.whatsApp" [disabled]="!can.edit" /></div>
                  <div class="field"><label>City</label><input pInputText name="ct" [(ngModel)]="form.profile.city" [disabled]="!can.edit" /></div>
                  <div class="field"><label>Account type</label><p-select name="ut" [options]="types" [(ngModel)]="form.userType" [disabled]="!can.edit" /></div>
                  <div class="field"><label>Active</label><p-toggleswitch name="ac" [(ngModel)]="form.isActive" [disabled]="!can.edit" /></div>
                </div>
                <div class="mt-4 grid grid-cols-2 gap-2 text-sm text-muted sm:grid-cols-4">
                  <div>Joined<br /><b class="text-ink">{{ u.profile.createdAt | date: 'mediumDate' }}</b></div>
                  <div>Last login<br /><b class="text-ink">{{ u.profile.lastLoginAt ? (u.profile.lastLoginAt | date: 'medium') : 'Never' }}</b></div>
                  <div>Profile<br /><b class="text-ink">{{ u.profile.profileCompletion }}%</b></div>
                  <div>Sign-in methods<br /><b class="text-ink">{{ u.profile.linkedLogins.join(', ') || 'Password' }}</b></div>
                </div>
                @if (can.edit) { <div class="mt-4 flex justify-end"><p-button type="submit" label="Save" icon="pi pi-check" [loading]="saving()" /></div> }
              </form>
            </p-tabpanel>

            <p-tabpanel value="access">
              <div class="card">
                <h3 class="card-title">Roles</h3>
                <div class="mb-6 flex flex-wrap gap-3">
                  @for (r of roles(); track r.id) {
                    <label class="flex cursor-pointer items-center gap-2 rounded-xl border px-3 py-2"
                           [class.border-teal-500]="selectedRoles.includes(r.name)" [class.bg-teal-50]="selectedRoles.includes(r.name)" [class.border-line]="!selectedRoles.includes(r.name)">
                      <p-checkbox [value]="r.name" [(ngModel)]="selectedRoles" (ngModelChange)="rolesSignal.set($event)" [disabled]="!can.roles" />
                      <span><b class="text-sm">{{ r.name }}</b>@if (r.description) {<span class="block text-xs text-muted">{{ r.description }}</span>}</span>
                    </label>
                  }
                </div>
                <h3 class="card-title">Extra permissions <span class="muted font-normal">(on top of the roles)</span></h3>
                <app-permission-matrix [permissions]="permissions()" [(selected)]="directPermissions" [inherited]="rolePermissions()" [readonly]="!can.roles" />
                @if (can.roles) { <div class="mt-4 flex justify-end"><p-button label="Save access" icon="pi pi-check" [loading]="saving()" (onClick)="saveAccess()" /></div> }
              </div>
            </p-tabpanel>

            <p-tabpanel value="sessions">
              <div class="card !p-0"><app-session-list [sessions]="sessions()" [canRevoke]="can.revoke" (revoke)="revoke($event)" /></div>
            </p-tabpanel>
            <p-tabpanel value="history">
              <div class="card !p-0">
                <app-login-history-list [items]="history()" />
                @if (historyMore()) { <div class="p-3 text-center"><p-button label="Load more" [text]="true" (onClick)="loadHistory(true)" /></div> }
              </div>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>

        <p-dialog header="Reset password" [(visible)]="pwDialog" [modal]="true" [style]="{ width: '24rem' }" [breakpoints]="{ '640px': '92vw' }">
          <p class="muted mb-3">The user is signed out of every device and must use the new password.</p>
          <p-password [(ngModel)]="newPassword" [toggleMask]="true" styleClass="w-full" inputStyleClass="w-full" />
          <ng-template #footer><p-button label="Reset" severity="danger" (onClick)="resetPassword()" [loading]="saving()" /></ng-template>
        </p-dialog>
      } @else {
        <div class="card h-48 animate-pulse"></div>
      }
    </div>
  `,
})
export class UserDetailPage implements OnInit {
  readonly id = input.required<string>();
  private readonly service = inject(AdminUsersService);
  private readonly system = inject(AdminSystemService);
  private readonly notify = inject(NotifyService);
  private readonly auth = inject(AuthService);

  protected readonly can = {
    edit: this.auth.hasPermission(P.usersEdit),
    roles: this.auth.hasPermission(P.usersRoles),
    sessions: this.auth.hasPermission(P.usersSessions),
    revoke: this.auth.hasPermission(P.usersRevoke),
  };
  protected readonly user = signal<UserDetail | null>(null);
  protected readonly roles = signal<Role[]>([]);
  protected readonly permissions = signal<Permission[]>([]);
  protected readonly sessions = signal<Session[]>([]);
  protected readonly history = signal<LoginHistory[]>([]);
  protected readonly historyMore = signal(false);
  protected readonly saving = signal(false);
  protected readonly types = ['Employee', 'Customer'];
  protected tab = 'profile';
  protected form!: AdminUpdateUserInput;
  protected joining: Date | null = null;
  protected selectedRoles: string[] = [];
  protected directPermissions: string[] = [];
  protected pwDialog = false;
  protected newPassword = '';
  private historyPage = 1;
  protected readonly rolesSignal = signal<string[]>([]);
  protected readonly rolePermissions = computed(() =>
    this.roles().filter((r) => this.rolesSignal().includes(r.name)).flatMap((r) => r.permissions),
  );

  ngOnInit(): void {
    this.load();
    this.system.roles().subscribe({ next: (r) => this.roles.set(r), error: () => undefined });
    this.system.permissions().subscribe({ next: (p) => this.permissions.set(p), error: () => undefined });
  }

  protected saveProfile(): void {
    this.saving.set(true);
    this.service.update(this.id(), { ...this.form, joiningDate: toDateOnly(this.joining) }).subscribe({
      next: (u) => this.done(u, 'User saved'),
      error: (e) => this.fail(e),
    });
  }

  protected saveAccess(): void {
    this.saving.set(true);
    this.service.setAccess(this.id(), this.selectedRoles, this.directPermissions).subscribe({
      next: (u) => this.done(u, 'Access updated. It applies at the user\'s next token refresh (within 15 minutes).'),
      error: (e) => this.fail(e),
    });
  }

  protected resetPassword(): void {
    this.saving.set(true);
    this.service.resetPassword(this.id(), this.newPassword).subscribe({
      next: () => {
        this.saving.set(false);
        this.pwDialog = false;
        this.newPassword = '';
        this.notify.success('Password reset');
      },
      error: (e) => this.fail(e),
    });
  }

  protected loadSessions(): void {
    this.service.sessions(this.id()).subscribe((s) => this.sessions.set(s));
  }

  protected revoke(s: Session): void {
    this.notify.confirm('Sign this device out?', () =>
      this.service.revokeSession(this.id(), s.id).subscribe(() => this.loadSessions()),
    );
  }

  protected revokeAll(): void {
    this.notify.confirm('Sign this user out of every device?', () =>
      this.service.revokeAll(this.id()).subscribe(() => {
        this.notify.success('Signed out everywhere');
        this.loadSessions();
      }),
      { danger: true },
    );
  }

  protected loadHistory(more = false): void {
    this.historyPage = more ? this.historyPage + 1 : 1;
    this.service.loginHistory({ userId: this.id(), page: this.historyPage, pageSize: 30 }).subscribe((r) => {
      this.history.set(more ? [...this.history(), ...r.items] : r.items);
      this.historyMore.set(r.hasNext);
    });
  }

  private load(): void {
    this.service.get(this.id()).subscribe((u) => this.set(u));
  }

  private set(u: UserDetail): void {
    this.user.set(u);
    this.form = {
      profile: toProfileInput(u.profile), email: u.profile.email, phone: u.profile.phoneNumber, employeeCode: u.profile.employeeCode,
      joiningDate: u.profile.joiningDate, userType: u.profile.userType, isActive: u.isActive,
    };
    this.joining = fromDateOnly(u.profile.joiningDate);
    this.selectedRoles = [...u.profile.roles];
    this.rolesSignal.set(this.selectedRoles);
    this.directPermissions = [...u.directPermissions];
  }

  private done(u: UserDetail, message: string): void {
    this.saving.set(false);
    this.set(u);
    this.notify.success(message);
  }

  private fail(e: unknown): void {
    this.saving.set(false);
    this.notify.error(e);
  }
}
