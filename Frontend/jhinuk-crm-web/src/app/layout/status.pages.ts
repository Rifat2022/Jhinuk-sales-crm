import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';

@Component({
  selector: 'app-forbidden',
  imports: [RouterLink, ButtonModule],
  template: `
    <div class="page flex flex-col items-center py-20 text-center">
      <i class="pi pi-lock mb-4 text-5xl text-slate-300"></i>
      <h1 class="text-2xl font-bold">No access</h1>
      <p class="muted mt-2">You don't have permission to open this page. Ask an administrator if you need it.</p>
      <p-button class="mt-6" label="Go home" icon="pi pi-home" routerLink="/" />
    </div>
  `,
})
export class ForbiddenPage {}

@Component({
  selector: 'app-not-found',
  imports: [RouterLink, ButtonModule],
  template: `
    <div class="page flex flex-col items-center py-20 text-center">
      <i class="pi pi-compass mb-4 text-5xl text-slate-300"></i>
      <h1 class="text-2xl font-bold">Page not found</h1>
      <p-button class="mt-6" label="Go home" icon="pi pi-home" routerLink="/" />
    </div>
  `,
})
export class NotFoundPage {}
