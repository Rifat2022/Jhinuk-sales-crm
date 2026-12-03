import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { AuthService } from '../../../core/auth/auth.service';
import { errorMessage } from '../../../core/notify/notify.service';
import { AuthFrame } from './auth-frame';

@Component({
  selector: 'app-forgot-password',
  imports: [FormsModule, RouterLink, ButtonModule, InputTextModule, MessageModule, AuthFrame],
  template: `
    <app-auth-frame heading="Forgot password" subheading="We'll send you a reset link or code">
      @if (error()) { <p-message severity="error" styleClass="mb-4 w-full" [text]="error()!" /> }
      @if (sent()) {
        <p-message severity="success" styleClass="mb-4 w-full" text="If an account exists, a reset link has been sent to your email." />
      }
      <form class="flex flex-col gap-4" (ngSubmit)="submit()">
        <div class="field"><label for="login">Email or mobile number</label>
          <input pInputText id="login" name="login" [(ngModel)]="login" required /></div>
        <p-button type="submit" label="Continue" styleClass="w-full" size="large" [loading]="busy()" />
      </form>
      <p class="mt-6 text-center text-sm"><a routerLink="/auth/login" class="font-medium text-teal-700"><i class="pi pi-arrow-left mr-1 text-xs"></i>Back to sign in</a></p>
    </app-auth-frame>
  `,
})
export class ForgotPasswordPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected login = '';
  protected readonly busy = signal(false);
  protected readonly sent = signal(false);
  protected readonly error = signal<string | null>(null);

  protected submit(): void {
    if (!this.login.trim()) return;
    this.busy.set(true);
    this.error.set(null);
    this.auth.forgotPassword(this.login.trim()).subscribe({
      next: (challenge) => {
        this.busy.set(false);
        // Mobile numbers get an SMS code: continue on the reset page.
        if (challenge)
          void this.router.navigate(['/auth/reset-password'], {
            queryParams: { login: this.login.trim(), sms: 1, dev: challenge.developmentCode ?? undefined },
          });
        else this.sent.set(true);
      },
      error: (e) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
