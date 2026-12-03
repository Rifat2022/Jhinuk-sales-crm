import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { AuthService } from '../../../core/auth/auth.service';
import { NotifyService, errorMessage } from '../../../core/notify/notify.service';
import { AuthFrame } from './auth-frame';

/** Reached from the e-mailed link (?login=&token=) or after requesting an SMS code (?login=&sms=1). */
@Component({
  selector: 'app-reset-password',
  imports: [FormsModule, RouterLink, ButtonModule, InputTextModule, PasswordModule, MessageModule, AuthFrame],
  template: `
    <app-auth-frame heading="Set a new password">
      @if (error()) { <p-message severity="error" styleClass="mb-4 w-full" [text]="error()!" /> }
      @if (devCode) { <p-message severity="info" styleClass="mb-4 w-full" [text]="'Development code: ' + devCode" /> }
      <form class="flex flex-col gap-4" (ngSubmit)="submit()">
        <div class="field"><label for="login">Email or mobile</label>
          <input pInputText id="login" name="login" [(ngModel)]="login" required /></div>
        @if (sms) {
          <div class="field"><label for="token">SMS code</label>
            <input pInputText id="token" name="token" inputmode="numeric" [(ngModel)]="token" required /></div>
        }
        <div class="field"><label for="password">New password</label>
          <p-password inputId="password" name="password" [(ngModel)]="password" [toggleMask]="true" autocomplete="new-password" /></div>
        <p-button type="submit" label="Save password" styleClass="w-full" size="large" [loading]="busy()" />
      </form>
      <p class="mt-6 text-center text-sm"><a routerLink="/auth/login" class="font-medium text-teal-700">Back to sign in</a></p>
    </app-auth-frame>
  `,
})
export class ResetPasswordPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly notify = inject(NotifyService);
  private readonly query = inject(ActivatedRoute).snapshot.queryParamMap;
  protected login = this.query.get('login') ?? '';
  protected token = this.query.get('token') ?? '';
  protected readonly sms = this.query.has('sms');
  protected readonly devCode = this.query.get('dev');
  protected password = '';
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected submit(): void {
    this.busy.set(true);
    this.error.set(null);
    this.auth.resetPassword(this.login.trim(), this.token.trim(), this.password).subscribe({
      next: () => {
        this.notify.success('Password changed. Please sign in.');
        void this.router.navigateByUrl('/auth/login');
      },
      error: (e) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
