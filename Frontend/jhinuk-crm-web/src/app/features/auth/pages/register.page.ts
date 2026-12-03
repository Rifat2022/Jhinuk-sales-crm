import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { AuthService } from '../../../core/auth/auth.service';
import { errorMessage, fieldErrors } from '../../../core/notify/notify.service';
import { AuthFrame } from './auth-frame';

/** Customer self-registration (employees are created by an administrator). */
@Component({
  selector: 'app-register',
  imports: [FormsModule, RouterLink, ButtonModule, InputTextModule, PasswordModule, MessageModule, AuthFrame],
  template: `
    <app-auth-frame heading="Create account" subheading="Register as a customer">
      @if (error()) { <p-message severity="error" styleClass="mb-4 w-full" [text]="error()!" /> }
      <form class="flex flex-col gap-4" (ngSubmit)="submit()">
        <div class="field"><label for="fullName">Full name</label>
          <input pInputText id="fullName" name="fullName" [(ngModel)]="form.fullName" required />
          @if (errors()['fullName']) { <small class="field-error">{{ errors()['fullName'] }}</small> }</div>
        <div class="field"><label for="email">Email</label>
          <input pInputText id="email" name="email" type="email" [(ngModel)]="form.email" />
          @if (errors()['email']) { <small class="field-error">{{ errors()['email'] }}</small> }</div>
        <div class="field"><label for="phone">Mobile number</label>
          <input pInputText id="phone" name="phone" type="tel" [(ngModel)]="form.phone" placeholder="01XXXXXXXXX" />
          @if (errors()['phone']) { <small class="field-error">{{ errors()['phone'] }}</small> }</div>
        <div class="field"><label for="password">Password</label>
          <p-password inputId="password" name="password" [(ngModel)]="form.password" [toggleMask]="true" autocomplete="new-password" />
          @if (errors()['password']) { <small class="field-error">{{ errors()['password'] }}</small> }</div>
        <p-button type="submit" label="Create account" styleClass="w-full" size="large" [loading]="busy()" />
      </form>
      <p class="mt-6 text-center text-sm">Already have an account? <a routerLink="/auth/login" class="font-medium text-teal-700">Sign in</a></p>
    </app-auth-frame>
  `,
})
export class RegisterPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected form = { fullName: '', email: '', phone: '', password: '' };
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly errors = signal<Record<string, string>>({});

  protected submit(): void {
    this.busy.set(true);
    this.error.set(null);
    this.errors.set({});
    this.auth
      .register({ fullName: this.form.fullName.trim(), email: this.form.email.trim() || null, phone: this.form.phone.trim() || null, password: this.form.password })
      .subscribe({
        next: () => void this.router.navigateByUrl(this.auth.homeUrl()),
        error: (e) => {
          this.busy.set(false);
          this.errors.set(fieldErrors(e));
          this.error.set(errorMessage(e));
        },
      });
  }
}
