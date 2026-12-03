import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ConfirmDialogModule } from 'primeng/confirmdialog';
import { ToastModule } from 'primeng/toast';
import { LayoutService } from './core/layout/layout.service';
import { NativeAppService } from './core/platform/native-app.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, ToastModule, ConfirmDialogModule],
  template: `
    <router-outlet />
    <p-toast [position]="layout.isMobile() ? 'top-center' : 'top-right'" [breakpoints]="{ '640px': { width: '92vw' } }" />
    <p-confirmdialog [style]="{ width: '26rem' }" [breakpoints]="{ '640px': '92vw' }" />
  `,
})
export class App {
  protected readonly layout = inject(LayoutService);

  constructor() {
    inject(NativeAppService).init();
  }
}
