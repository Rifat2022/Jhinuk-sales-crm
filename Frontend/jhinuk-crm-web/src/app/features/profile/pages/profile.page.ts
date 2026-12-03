import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { PasswordModule } from 'primeng/password';
import { ProgressBarModule } from 'primeng/progressbar';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { AuthService } from '../../../core/auth/auth.service';
import { NotifyService, fieldErrors } from '../../../core/notify/notify.service';
import { Avatar } from '../../../shared/avatar';
import { fromDateOnly, toDateOnly } from '../../../shared/dates';
import { LoginHistory, Profile, ProfileInput, Session, toProfileInput } from '../models/profile.models';
import { ProfileService } from '../services/profile.service';
import { LoginHistoryList } from './login-history-list';
import { SessionList } from './session-list';


@Component({
  selector: 'app-profile',
  imports: [
    DatePipe, FormsModule, ButtonModule, InputTextModule, PasswordModule, SelectModule, DatePickerModule, TextareaModule, TabsModule,
    TagModule, ProgressBarModule, Avatar, SessionList, LoginHistoryList,
  ],
  template: `
    <div class="page">
      @if (profile(); as p) {
        <!-- Header card -->
        <div class="card mb-4 overflow-hidden !p-0">
          <div class="h-20 bg-gradient-to-r from-teal-600 to-cyan-500 lg:h-28"></div>
          <div class="-mt-10 flex flex-col gap-4 px-4 pb-4 sm:flex-row sm:items-end lg:px-6">
            <label class="relative w-fit cursor-pointer rounded-full ring-4 ring-white" title="Change photo">
              <app-avatar [name]="p.fullName" [url]="p.avatarUrl" [size]="88" />
              <span class="absolute bottom-0 right-0 flex h-7 w-7 items-center justify-center rounded-full bg-teal-600 text-white shadow">
                <i class="pi pi-camera text-xs"></i></span>
              <input type="file" accept="image/*" class="hidden" (change)="uploadAvatar($event)" />
            </label>
            <div class="min-w-0 flex-1">
              <h2 class="text-xl font-bold">{{ p.fullName }}</h2>
              <p class="muted">{{ p.designation ?? p.userType }}@if (p.department) { · {{ p.department }} }</p>
              <div class="mt-2 flex flex-wrap gap-1">
                @for (r of p.roles; track r) { <p-tag [value]="r" severity="info" /> }
                @for (l of p.linkedLogins; track l) { <p-tag [value]="l" severity="secondary" icon="pi pi-link" /> }
              </div>
            </div>
            <div class="w-full sm:w-56">
              <div class="mb-1 flex justify-between text-xs"><span>Profile completion</span><b>{{ p.profileCompletion }}%</b></div>
              <p-progressbar [value]="p.profileCompletion" [showValue]="false" styleClass="!h-2" />
            </div>
          </div>
        </div>

        <p-tabs [(value)]="tab" scrollable>
          <p-tablist>
            <p-tab value="overview"><i class="pi pi-user mr-2"></i>Overview</p-tab>
            <p-tab value="edit"><i class="pi pi-pencil mr-2"></i>Edit</p-tab>
            <p-tab value="devices" (click)="loadSessions()"><i class="pi pi-mobile mr-2"></i>Devices</p-tab>
            <p-tab value="history" (click)="loadHistory()"><i class="pi pi-history mr-2"></i>Login history</p-tab>
            <p-tab value="security"><i class="pi pi-lock mr-2"></i>Password</p-tab>
          </p-tablist>
          <p-tabpanels class="!bg-transparent !px-0">
            <p-tabpanel value="overview">
              <div class="grid gap-4 lg:grid-cols-3">
                <div class="card lg:col-span-2">
                  <h3 class="card-title">Details</h3>
                  <dl class="grid grid-cols-1 gap-x-6 gap-y-3 text-sm sm:grid-cols-2">
                    @for (row of details(p); track row[0]) {
                      <div><dt class="text-xs text-muted">{{ row[0] }}</dt><dd class="font-medium">{{ row[1] || '—' }}</dd></div>
                    }
                  </dl>
                  @if (p.bio) { <p class="mt-4 whitespace-pre-line text-sm text-slate-600">{{ p.bio }}</p> }
                </div>
                <div class="flex flex-col gap-4">
                  <div class="card">
                    <h3 class="card-title">Login info</h3>
                    <dl class="space-y-2 text-sm">
                      <div class="flex justify-between"><dt class="muted">Last sign-in</dt><dd>{{ p.lastLoginAt ? (p.lastLoginAt | date: 'medium') : '—' }}</dd></div>
                      <div class="flex justify-between"><dt class="muted">Member since</dt><dd>{{ p.createdAt | date: 'mediumDate' }}</dd></div>
                      <div class="flex justify-between"><dt class="muted">Email</dt><dd>@if (p.emailConfirmed) {<i class="pi pi-verified text-teal-600"></i>} {{ p.email ?? '—' }}</dd></div>
                      <div class="flex justify-between"><dt class="muted">Mobile</dt><dd>@if (p.phoneNumberConfirmed) {<i class="pi pi-verified text-teal-600"></i>} {{ p.phoneNumber ?? '—' }}</dd></div>
                    </dl>
                  </div>
                  @if (p.missingFields.length) {
                    <div class="card border-amber-200 bg-amber-50">
                      <h3 class="card-title text-amber-800">Complete your profile</h3>
                      <p class="text-sm text-amber-800">Missing: {{ p.missingFields.join(', ') }}</p>
                      <p-button class="mt-3" label="Fill in now" size="small" severity="warn" (onClick)="tab = 'edit'" />
                    </div>
                  }
                </div>
              </div>
            </p-tabpanel>

            <p-tabpanel value="edit">
              <form class="card" (ngSubmit)="save()">
                <div class="grid-form">
                  <div class="field sm:col-span-2"><label>Full name</label><input pInputText name="fullName" [(ngModel)]="form.fullName" />
                    @if (errors()['fullName']) { <small class="field-error">{{ errors()['fullName'] }}</small> }</div>
                  <div class="field"><label>WhatsApp</label><input pInputText name="whatsApp" [(ngModel)]="form.whatsApp" /></div>
                  <div class="field"><label>Gender</label>
                    <p-select name="gender" [(ngModel)]="form.gender" [options]="genders" /></div>
                  <div class="field"><label>Designation</label><input pInputText name="designation" [(ngModel)]="form.designation" /></div>
                  <div class="field"><label>Department</label><input pInputText name="department" [(ngModel)]="form.department" /></div>
                  <div class="field"><label>Date of birth</label>
                    <p-datepicker name="dob" [(ngModel)]="dob" dateFormat="dd/mm/yy" [showIcon]="true" [maxDate]="today" appendTo="body" /></div>
                  <div class="field"><label>City</label><input pInputText name="city" [(ngModel)]="form.city" /></div>
                  <div class="field sm:col-span-2"><label>Address</label><input pInputText name="address" [(ngModel)]="form.address" /></div>
                  <div class="field"><label>National ID</label><input pInputText name="nid" [(ngModel)]="form.nationalId" /></div>
                  <div class="field"><label>Working hours</label><input pInputText name="wh" [(ngModel)]="form.workingHours" placeholder="10am – 7pm" /></div>
                  <div class="field"><label>Emergency contact name</label><input pInputText name="ecn" [(ngModel)]="form.emergencyContactName" /></div>
                  <div class="field"><label>Emergency contact phone</label><input pInputText name="ecp" [(ngModel)]="form.emergencyContactPhone" /></div>
                  <div class="field"><label>Language</label>
                    <p-select name="lang" [(ngModel)]="form.preferredLanguage" [options]="languages" optionLabel="label" optionValue="value" /></div>
                  <div class="field sm:col-span-2"><label>About me</label><textarea pTextarea name="bio" rows="3" [(ngModel)]="form.bio"></textarea></div>
                </div>
                <div class="mt-4 flex justify-end"><p-button type="submit" label="Save changes" icon="pi pi-check" [loading]="saving()" /></div>
              </form>
            </p-tabpanel>

            <p-tabpanel value="devices">
              <div class="card !p-0">
                <div class="flex items-center justify-between border-b border-line p-4">
                  <div><h3 class="font-semibold">Signed-in devices</h3><p class="muted">Sign out any device you don't recognise.</p></div>
                  <p-button label="Sign out others" size="small" severity="danger" [outlined]="true" (onClick)="revokeOthers()" />
                </div>
                <app-session-list [sessions]="sessions()" (revoke)="revoke($event)" />
              </div>
            </p-tabpanel>

            <p-tabpanel value="history">
              <div class="card !p-0">
                <app-login-history-list [items]="history()" />
                @if (historyHasMore()) {
                  <div class="p-3 text-center"><p-button label="Load more" [text]="true" (onClick)="loadHistory(true)" /></div>
                }
              </div>
            </p-tabpanel>

            <p-tabpanel value="security">
              <form class="card max-w-lg" (ngSubmit)="changePassword()">
                <h3 class="card-title">{{ auth.user()?.hasPassword ? 'Change password' : 'Set a password' }}</h3>
                <div class="flex flex-col gap-4">
                  @if (auth.user()?.hasPassword) {
                    <div class="field"><label>Current password</label>
                      <p-password name="current" [(ngModel)]="pw.current" [feedback]="false" [toggleMask]="true" /></div>
                  }
                  <div class="field"><label>New password</label>
                    <p-password name="next" [(ngModel)]="pw.next" [toggleMask]="true" /></div>
                  <p-button type="submit" label="Save password" [loading]="saving()" />
                </div>
              </form>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>
      } @else {
        <div class="card h-64 animate-pulse"></div>
      }
    </div>
  `,
})
export class ProfilePage implements OnInit {
  private readonly service = inject(ProfileService);
  private readonly notify = inject(NotifyService);
  protected readonly auth = inject(AuthService);

  protected readonly profile = signal<Profile | null>(null);
  protected readonly sessions = signal<Session[]>([]);
  protected readonly history = signal<LoginHistory[]>([]);
  protected readonly historyHasMore = signal(false);
  protected readonly saving = signal(false);
  protected readonly errors = signal<Record<string, string>>({});
  protected tab = 'overview';
  protected form!: ProfileInput;
  protected dob: Date | null = null;
  protected pw = { current: '', next: '' };
  protected readonly today = new Date();
  protected readonly genders = ['Unspecified', 'Male', 'Female', 'Other'];
  protected readonly languages = [{ label: 'English', value: 'en' }, { label: 'বাংলা', value: 'bn' }];
  private historyPage = 1;

  ngOnInit(): void {
    this.service.get().subscribe((p) => this.setProfile(p));
  }

  protected details(p: Profile): [string, string | null][] {
    return [
      ['Email', p.email], ['Mobile', p.phoneNumber], ['WhatsApp', p.whatsApp], ['Employee code', p.employeeCode],
      ['Designation', p.designation], ['Department', p.department], ['Joining date', p.joiningDate], ['Date of birth', p.dateOfBirth],
      ['Gender', p.gender === 'Unspecified' ? null : p.gender], ['City', p.city], ['Address', p.address], ['National ID', p.nationalId],
      ['Emergency contact', p.emergencyContactName ? `${p.emergencyContactName} (${p.emergencyContactPhone ?? ''})` : null],
      ['Working hours', p.workingHours],
    ];
  }

  protected save(): void {
    this.saving.set(true);
    this.errors.set({});
    this.service.update({ ...this.form, dateOfBirth: toDateOnly(this.dob) }).subscribe({
      next: (p) => {
        this.saving.set(false);
        this.setProfile(p);
        this.auth.reloadUser().subscribe();
        this.notify.success('Profile saved');
        this.tab = 'overview';
      },
      error: (e) => {
        this.saving.set(false);
        this.errors.set(fieldErrors(e));
        this.notify.error(e);
      },
    });
  }

  protected uploadAvatar(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    this.service.uploadAvatar(file).subscribe({
      next: (p) => {
        this.setProfile(p);
        this.auth.reloadUser().subscribe();
        this.notify.success('Photo updated');
      },
      error: (e) => this.notify.error(e),
    });
  }

  protected loadSessions(): void {
    this.service.sessions().subscribe((s) => this.sessions.set(s));
  }

  protected revoke(s: Session): void {
    this.notify.confirm('Sign out this device?', () =>
      this.service.revokeSession(s.id).subscribe({ next: () => this.loadSessions(), error: (e) => this.notify.error(e) }),
    );
  }

  protected revokeOthers(): void {
    this.notify.confirm('Sign out all other devices?', () =>
      this.service.revokeOthers().subscribe({
        next: (n) => {
          this.notify.success(`${n} device(s) signed out`);
          this.loadSessions();
        },
        error: (e) => this.notify.error(e),
      }),
    );
  }

  protected loadHistory(more = false): void {
    this.historyPage = more ? this.historyPage + 1 : 1;
    this.service.loginHistory(this.historyPage).subscribe((r) => {
      this.history.set(more ? [...this.history(), ...r.items] : r.items);
      this.historyHasMore.set(r.page * r.pageSize < r.totalCount);
    });
  }

  protected changePassword(): void {
    this.saving.set(true);
    this.auth.changePassword(this.pw.current || null, this.pw.next).subscribe({
      next: () => {
        this.saving.set(false);
        this.pw = { current: '', next: '' };
        this.auth.reloadUser().subscribe();
        this.notify.success('Password saved');
      },
      error: (e) => {
        this.saving.set(false);
        this.notify.error(e);
      },
    });
  }

  private setProfile(p: Profile): void {
    this.profile.set(p);
    this.form = toProfileInput(p);
    this.dob = fromDateOnly(p.dateOfBirth);
  }
}
