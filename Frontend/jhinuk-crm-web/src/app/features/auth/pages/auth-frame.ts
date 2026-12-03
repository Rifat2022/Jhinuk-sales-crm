import { Component, input } from '@angular/core';

/** Brand panel + form card used by every sign-in page; on phones it is a full-screen app-style page. */
@Component({
  selector: 'app-auth-frame',
  template: `
    <div class="flex min-h-dvh">
      <div class="relative hidden flex-1 flex-col justify-between overflow-hidden bg-gradient-to-br from-teal-700 via-teal-600 to-cyan-600 p-12 text-white lg:flex">
        <div class="flex items-center gap-3">
          <span class="flex h-11 w-11 items-center justify-center rounded-2xl bg-white/20 text-xl font-bold">J</span>
          <span class="text-xl font-bold">Jhinuk Business Suite</span>
        </div>
        <div>
          <h2 class="max-w-md text-4xl font-bold leading-tight">Turn every lead into a lasting customer.</h2>
          <ul class="mt-8 space-y-3 text-teal-50">
            <li><i class="pi pi-check-circle mr-2"></i>Leads from Facebook, Instagram, Google, TikTok & more</li>
            <li><i class="pi pi-check-circle mr-2"></i>Follow-ups and meetings on one calendar</li>
            <li><i class="pi pi-check-circle mr-2"></i>Works on desktop and as a mobile app</li>
          </ul>
        </div>
        <p class="text-sm text-teal-100">© Jhinuk</p>
        <div class="absolute -bottom-32 -right-32 h-96 w-96 rounded-full bg-white/10"></div>
      </div>
      <div class="flex flex-1 flex-col bg-white lg:items-center lg:justify-center lg:bg-canvas">
        <div class="safe-top bg-gradient-to-br from-teal-700 to-cyan-600 px-6 pb-10 pt-12 text-white lg:hidden">
          <span class="mb-4 flex h-12 w-12 items-center justify-center rounded-2xl bg-white/20 text-2xl font-bold">J</span>
          <h1 class="text-2xl font-bold">{{ heading() }}</h1>
          @if (subheading()) { <p class="mt-1 text-teal-50">{{ subheading() }}</p> }
        </div>
        <div class="-mt-6 w-full flex-1 rounded-t-3xl bg-white px-6 pb-8 pt-6 lg:mt-0 lg:max-w-md lg:flex-none lg:rounded-2xl lg:p-8 lg:shadow-xl">
          <div class="mb-6 hidden lg:block">
            <h1 class="text-2xl font-bold">{{ heading() }}</h1>
            @if (subheading()) { <p class="muted mt-1">{{ subheading() }}</p> }
          </div>
          <ng-content />
        </div>
      </div>
    </div>
  `,
})
export class AuthFrame {
  readonly heading = input.required<string>();
  readonly subheading = input<string | null>(null);
}
