import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TagModule } from 'primeng/tag';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { AuthService } from '../../../core/auth/auth.service';
import { NotifyService } from '../../../core/notify/notify.service';
import { AppModule } from '../models/admin.models';
import { AdminSystemService } from '../services/admin-system.service';

/** Business modules (Sales CRM today, more later). A disabled module disappears from menus and its API is blocked. */
@Component({
  selector: 'app-modules',
  imports: [FormsModule, TagModule, ToggleSwitchModule],
  template: `
    <div class="page max-w-3xl">
      <p class="muted mb-4">Turn business modules on or off for the whole company.</p>
      <div class="card !p-0">
        @for (m of modules(); track m.code) {
          <div class="list-row">
            <span class="flex h-11 w-11 items-center justify-center rounded-xl bg-teal-50 text-teal-700"><i [class]="m.icon + ' text-xl'"></i></span>
            <div class="min-w-0 flex-1">
              <div class="flex items-center gap-2 font-medium">{{ m.name }} @if (m.isSystem) { <p-tag value="Core" severity="secondary" /> }</div>
              <div class="muted">{{ m.description }}</div>
            </div>
            <p-toggleswitch [ngModel]="m.isEnabled" (ngModelChange)="toggle(m, $event)" [disabled]="m.isSystem" />
          </div>
        }
      </div>
    </div>
  `,
})
export class ModulesPage implements OnInit {
  private readonly service = inject(AdminSystemService);
  private readonly notify = inject(NotifyService);
  private readonly auth = inject(AuthService);
  protected readonly modules = signal<AppModule[]>([]);

  ngOnInit(): void {
    this.service.modules().subscribe((m) => this.modules.set(m));
  }

  protected toggle(m: AppModule, enabled: boolean): void {
    this.service.setModule(m.code, enabled).subscribe({
      next: (updated) => {
        this.modules.update((list) => list.map((x) => (x.code === m.code ? updated : x)));
        this.auth.reloadUser().subscribe();
        this.notify.success(`${m.name} ${enabled ? 'enabled' : 'disabled'}`);
      },
      error: (e) => this.notify.error(e),
    });
  }
}
