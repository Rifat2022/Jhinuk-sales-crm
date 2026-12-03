import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { InputTextModule } from 'primeng/inputtext';
import { MultiSelectModule } from 'primeng/multiselect';
import { PasswordModule } from 'primeng/password';
import { SelectButtonModule } from 'primeng/selectbutton';
import { NotifyService, fieldErrors } from '../../../core/notify/notify.service';
import { CreateUserInput, Role } from '../models/admin.models';
import { AdminSystemService } from '../services/admin-system.service';
import { AdminUsersService } from '../services/admin-users.service';
import { toDateOnly } from '../../../shared/dates';

@Component({
  selector: 'app-user-create',
  imports: [FormsModule, ButtonModule, InputTextModule, PasswordModule, MultiSelectModule, SelectButtonModule, DatePickerModule],
  template: `
    <div class="page max-w-3xl">
      <h2 class="page-title mb-4 hidden lg:block">New user</h2>
      <form class="card" (ngSubmit)="save()">
        <div class="grid-form">
          <div class="field sm:col-span-2"><label>Account type</label>
            <p-selectbutton name="type" [options]="types" [(ngModel)]="form.userType" [allowEmpty]="false" /></div>
          <div class="field sm:col-span-2"><label>Full name *</label><input pInputText name="fullName" [(ngModel)]="form.fullName" />
            @if (errors()['fullName']) { <small class="field-error">{{ errors()['fullName'] }}</small> }</div>
          <div class="field"><label>Email</label><input pInputText name="email" type="email" [(ngModel)]="form.email" />
            @if (errors()['email']) { <small class="field-error">{{ errors()['email'] }}</small> }</div>
          <div class="field"><label>Mobile</label><input pInputText name="phone" [(ngModel)]="form.phone" placeholder="01XXXXXXXXX" />
            @if (errors()['phone']) { <small class="field-error">{{ errors()['phone'] }}</small> }</div>
          <div class="field"><label>Initial password *</label>
            <p-password name="password" [(ngModel)]="form.password" [toggleMask]="true" autocomplete="new-password" />
            @if (errors()['password']) { <small class="field-error">{{ errors()['password'] }}</small> }</div>
          <div class="field"><label>Roles</label>
            <p-multiselect name="roles" [options]="roles()" optionLabel="name" optionValue="name" [(ngModel)]="form.roles" display="chip" appendTo="body" /></div>
          @if (form.userType === 'Employee') {
            <div class="field"><label>Designation</label><input pInputText name="designation" [(ngModel)]="form.designation" /></div>
            <div class="field"><label>Department</label><input pInputText name="department" [(ngModel)]="form.department" /></div>
            <div class="field"><label>Employee code</label><input pInputText name="code" [(ngModel)]="form.employeeCode" /></div>
            <div class="field"><label>Joining date</label><p-datepicker name="jd" [(ngModel)]="joining" dateFormat="dd/mm/yy" [showIcon]="true" appendTo="body" /></div>
          }
        </div>
        <div class="mt-6 flex justify-end gap-2">
          <p-button label="Cancel" severity="secondary" [text]="true" (onClick)="cancel()" />
          <p-button type="submit" label="Create user" icon="pi pi-check" [loading]="saving()" />
        </div>
      </form>
    </div>
  `,
})
export class UserCreatePage implements OnInit {
  private readonly service = inject(AdminUsersService);
  private readonly system = inject(AdminSystemService);
  private readonly router = inject(Router);
  private readonly notify = inject(NotifyService);
  protected readonly roles = signal<Role[]>([]);
  protected readonly saving = signal(false);
  protected readonly errors = signal<Record<string, string>>({});
  protected readonly types = ['Employee', 'Customer'];
  protected joining: Date | null = null;
  protected form: CreateUserInput = {
    fullName: '', email: null, phone: null, password: '', userType: 'Employee', roles: ['Moderator'],
    designation: null, department: null, employeeCode: null, joiningDate: null,
  };

  ngOnInit(): void {
    this.system.roles().subscribe((r) => this.roles.set(r));
  }

  protected save(): void {
    this.saving.set(true);
    this.errors.set({});
    const input = { ...this.form, email: this.form.email || null, phone: this.form.phone || null, joiningDate: toDateOnly(this.joining) };
    this.service.create(input).subscribe({
      next: (u) => {
        this.notify.success('User created');
        void this.router.navigate(['/admin/users', u.profile.id], { replaceUrl: true });
      },
      error: (e) => {
        this.saving.set(false);
        this.errors.set(fieldErrors(e));
        this.notify.error(e);
      },
    });
  }

  protected cancel(): void {
    void this.router.navigateByUrl('/admin/users');
  }
}
