import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { PasswordModule } from 'primeng/password';
import { ToggleSwitchModule } from 'primeng/toggleswitch';
import { LayoutService } from '../../../core/layout/layout.service';
import { NotifyService } from '../../../core/notify/notify.service';
import { WordsPipe } from '../../../shared/pipes';
import { SECRET_MASK, SETTING_GROUPS } from '../models/admin.models';
import { AdminSystemService } from '../services/admin-system.service';

const SECRET_KEYS = new Set(['facebookAppSecret', 'password', 'apiKey', 'apiToken']);
const HINTS: Record<string, string> = {
  googleClientIds: 'Comma-separated OAuth client IDs (web, Android) that may sign in.',
  urlTemplate: 'HTTP GET URL with {apiKey}, {senderId}, {to} and {message} placeholders.',
  apiToken: 'Apify → Settings → Integrations → Personal API token.',
  autoAssignRoundRobin: 'New and imported leads go to the moderator with the fewest open leads.',
  blockDuplicates: 'Reject a new lead whose phone, page link or e-mail already exists.',
  maxActiveSessionsPerUser: 'Oldest device is signed out when the limit is reached.',
};

type FieldKind = 'bool' | 'number' | 'secret' | 'text';

/** Typed settings groups rendered as simple forms. Secrets come back masked and are kept unless replaced. */
@Component({
  selector: 'app-settings',
  imports: [FormsModule, ButtonModule, InputNumberModule, InputTextModule, PasswordModule, ToggleSwitchModule, WordsPipe],
  template: `
    <div class="page">
      <div class="flex flex-col gap-4 lg:flex-row">
        <nav class="flex gap-2 overflow-x-auto pb-1 lg:w-60 lg:flex-col lg:overflow-visible">
          @for (g of groups; track g.key) {
            <button class="flex shrink-0 items-center gap-2 rounded-xl px-3 py-2.5 text-left text-sm font-medium"
                    [class.bg-teal-600]="g.key === group()" [class.text-white]="g.key === group()" [class.bg-white]="g.key !== group()"
                    (click)="select(g.key)"><i [class]="g.icon"></i>{{ g.label }}</button>
          }
        </nav>
        <form class="card flex-1" (ngSubmit)="save()">
          <div class="grid-form">
            @for (f of fields(); track f.key) {
              <div [class]="f.wide ? 'field sm:col-span-2' : 'field'">
                <label>{{ f.key | words }}</label>
                @switch (f.kind) {
                  @case ('bool') { <p-toggleswitch [name]="f.key" [(ngModel)]="values[f.key]" /> }
                  @case ('number') { <p-inputnumber [name]="f.key" [(ngModel)]="values[f.key]" [useGrouping]="false" /> }
                  @case ('secret') { <p-password [name]="f.key" [(ngModel)]="values[f.key]" [feedback]="false" [toggleMask]="true" placeholder="Not set" /> }
                  @default { <input pInputText [name]="f.key" [(ngModel)]="values[f.key]" /> }
                }
                @if (hints[f.key]) { <small class="text-xs text-muted">{{ hints[f.key] }}</small> }
              </div>
            }
          </div>
          <div class="mt-6 flex justify-end"><p-button type="submit" label="Save" icon="pi pi-check" [loading]="saving()" /></div>
        </form>
      </div>
    </div>
  `,
})
export class SettingsPage implements OnInit {
  private readonly service = inject(AdminSystemService);
  private readonly notify = inject(NotifyService);
  protected readonly layout = inject(LayoutService);
  protected readonly groups = SETTING_GROUPS;
  protected readonly hints = HINTS;
  protected readonly group = signal('General');
  protected readonly fields = signal<{ key: string; kind: FieldKind; wide: boolean }[]>([]);
  protected readonly saving = signal(false);
  protected values: Record<string, unknown> = {};

  ngOnInit(): void {
    this.select('General');
  }

  protected select(key: string): void {
    this.group.set(key);
    this.service.settings(key).subscribe((v) => this.apply(v));
  }

  protected save(): void {
    this.saving.set(true);
    this.service.saveSettings(this.group(), this.values).subscribe({
      next: (v) => {
        this.saving.set(false);
        this.apply(v);
        this.notify.success('Settings saved');
      },
      error: (e) => {
        this.saving.set(false);
        this.notify.error(e);
      },
    });
  }

  private apply(v: Record<string, unknown>): void {
    this.values = { ...v };
    this.fields.set(
      Object.entries(v).map(([key, value]) => ({
        key,
        wide: key.endsWith('Template') || key.endsWith('Ids'),
        kind: SECRET_KEYS.has(key) || value === SECRET_MASK ? 'secret' : typeof value === 'boolean' ? 'bool' : typeof value === 'number' ? 'number' : 'text',
      })),
    );
  }
}
