import { Component, ElementRef, OnInit, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputOtpModule } from 'primeng/inputotp';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { PasswordModule } from 'primeng/password';
import { SelectButtonModule } from 'primeng/selectbutton';
import { LoginOptions, OtpChallenge } from '../../../core/auth/auth.models';
import { AuthService } from '../../../core/auth/auth.service';
import { errorMessage } from '../../../core/notify/notify.service';
import { SocialLoginService } from '../services/social-login.service';
import { AuthFrame } from './auth-frame';

type Mode = 'password' | 'otp';

@Component({
  selector: 'app-login',
  imports: [FormsModule, RouterLink, ButtonModule, InputTextModule, PasswordModule, InputOtpModule, MessageModule, SelectButtonModule, AuthFrame],
  template: `
    <app-auth-frame heading="Welcome back" subheading="Sign in to continue">
      @if (options()?.otpLoginEnabled) {
        <p-selectbutton class="mb-5 w-full" styleClass="w-full" [options]="modes" [(ngModel)]="mode" optionLabel="label" optionValue="value" [allowEmpty]="false" />
      }
      @if (error()) { <p-message severity="error" styleClass="mb-4 w-full" [text]="error()!" /> }

      @if (mode === 'password') {
        <form class="flex flex-col gap-4" (ngSubmit)="loginWithPassword()">
          <div class="field">
            <label for="login">Email or mobile number</label>
            <input pInputText id="login" name="login" [(ngModel)]="login" autocomplete="username" required placeholder="you@company.com / 01XXXXXXXXX" />
          </div>
          <div class="field">
            <div class="flex justify-between"><label for="password">Password</label>
              <a routerLink="/auth/forgot-password" class="text-sm text-teal-700">Forgot?</a></div>
            <p-password inputId="password" name="password" [(ngModel)]="password" [feedback]="false" [toggleMask]="true" autocomplete="current-password" required />
          </div>
          <p-button type="submit" label="Sign in" icon="pi pi-sign-in" styleClass="w-full" size="large" [loading]="busy()" />
        </form>
      } @else {
        @if (!challenge()) {
          <form class="flex flex-col gap-4" (ngSubmit)="requestOtp()">
            <div class="field">
              <label for="phone">Mobile number</label>
              <input pInputText id="phone" name="phone" type="tel" inputmode="tel" [(ngModel)]="phone" placeholder="01XXXXXXXXX" required />
            </div>
            <p-button type="submit" label="Send code" icon="pi pi-send" styleClass="w-full" size="large" [loading]="busy()" />
          </form>
        } @else {
          <form class="flex flex-col gap-4" (ngSubmit)="verifyOtp()">
            <p class="muted">Enter the {{ challenge()!.length }}-digit code sent to <b>{{ challenge()!.destination }}</b>.</p>
            @if (challenge()!.developmentCode) {
              <p-message severity="info" styleClass="w-full" [text]="'Development code: ' + challenge()!.developmentCode" />
            }
            <p-inputotp name="code" [(ngModel)]="code" [length]="challenge()!.length" [integerOnly]="true" />
            <div class="field">
              <label for="fullName">Your name <span class="muted">(only for a new account)</span></label>
              <input pInputText id="fullName" name="fullName" [(ngModel)]="fullName" />
            </div>
            <p-button type="submit" label="Verify & sign in" icon="pi pi-check" styleClass="w-full" size="large" [loading]="busy()" />
            <button type="button" class="text-sm text-teal-700" (click)="challenge.set(null)">Use another number</button>
          </form>
        }
      }

      @if (social.supported && (options()?.googleEnabled || options()?.facebookEnabled)) {
        <div class="my-6 flex items-center gap-3 text-xs text-muted"><span class="h-px flex-1 bg-line"></span>OR<span class="h-px flex-1 bg-line"></span></div>
        <div class="flex flex-col items-stretch gap-3">
          @if (options()?.googleEnabled) { <div #googleBtn class="flex min-h-11 justify-center"></div> }
          @if (options()?.facebookEnabled) {
            <button type="button" class="flex h-11 items-center justify-center gap-2 rounded-full bg-[#1877f2] font-medium text-white hover:bg-[#166fe5]" (click)="facebook()">
              <i class="pi pi-facebook"></i> Continue with Facebook
            </button>
          }
        </div>
      }

      @if (options()?.selfRegistration) {
        <p class="mt-6 text-center text-sm">New customer? <a routerLink="/auth/register" class="font-medium text-teal-700">Create an account</a></p>
      }
    </app-auth-frame>
  `,
})
export class LoginPage implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  protected readonly social = inject(SocialLoginService);
  private readonly googleBtn = viewChild<ElementRef<HTMLElement>>('googleBtn');

  protected readonly modes = [
    { label: 'Password', value: 'password' },
    { label: 'Mobile OTP', value: 'otp' },
  ];
  protected mode: Mode = 'password';
  protected login = '';
  protected password = '';
  protected phone = '';
  protected code = '';
  protected fullName = '';
  protected readonly options = signal<LoginOptions | null>(null);
  protected readonly challenge = signal<OtpChallenge | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  ngOnInit(): void {
    this.auth.options().subscribe({
      next: (o) => {
        this.options.set(o);
        if (o.googleEnabled && o.googleClientId && this.social.supported) {
          setTimeout(() => {
            const el = this.googleBtn()?.nativeElement;
            if (el) this.social.renderGoogleButton(el, o.googleClientId!, (t) => this.external('Google', t)).catch(() => undefined);
          });
        }
      },
      error: () => this.options.set(null),
    });
  }

  protected loginWithPassword(): void {
    if (!this.login || !this.password) return this.error.set('Enter your email/mobile and password.');
    this.run(this.auth.login(this.login.trim(), this.password));
  }

  protected requestOtp(): void {
    if (!this.phone) return this.error.set('Enter your mobile number.');
    this.busy.set(true);
    this.error.set(null);
    this.auth.requestOtp(this.phone.trim()).subscribe({
      next: (c) => {
        this.busy.set(false);
        this.challenge.set(c);
      },
      error: (e) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }

  protected verifyOtp(): void {
    this.run(this.auth.verifyOtp(this.phone.trim(), this.code, this.fullName.trim() || null));
  }

  protected facebook(): void {
    const appId = this.options()?.facebookAppId;
    if (!appId) return;
    this.social.facebookLogin(appId).then(
      (token) => this.external('Facebook', token),
      () => undefined,
    );
  }

  private external(provider: 'Google' | 'Facebook', token: string): void {
    this.run(this.auth.external(provider, token));
  }

  private run(request: ReturnType<AuthService['login']>): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: () => {
        this.busy.set(false);
        const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
        void this.router.navigateByUrl(returnUrl && returnUrl.startsWith('/') && !returnUrl.startsWith('//') ? returnUrl : this.auth.homeUrl());
      },
      error: (e) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
