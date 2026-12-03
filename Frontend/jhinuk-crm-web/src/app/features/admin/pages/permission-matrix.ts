import { Component, computed, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { CheckboxModule } from 'primeng/checkbox';
import { Permission, groupPermissions } from '../models/admin.models';

/** Checkbox grid of permissions grouped by module and area; `inherited` ones are shown ticked and locked. */
@Component({
  selector: 'app-permission-matrix',
  imports: [FormsModule, CheckboxModule],
  template: `
    @for (m of grouped(); track m.module) {
      <div class="mb-4">
        <div class="mb-2 text-xs font-semibold uppercase tracking-wider text-teal-700">{{ m.module }}</div>
        <div class="grid gap-3 md:grid-cols-2">
          @for (g of m.groups; track g.group) {
            <div class="rounded-xl border border-line p-3">
              <div class="mb-2 flex items-center justify-between">
                <span class="font-medium">{{ g.group }}</span>
                @if (!readonly()) {
                  <button type="button" class="text-xs text-teal-700" (click)="toggleGroup(g.items)">Toggle all</button>
                }
              </div>
              @for (p of g.items; track p.code) {
                <label class="flex cursor-pointer items-start gap-2 py-1 text-sm" [title]="p.code">
                  <p-checkbox [binary]="true" [ngModel]="has(p.code)" (ngModelChange)="toggle(p.code, $event)"
                              [disabled]="readonly() || inherited().includes(p.code)" />
                  <span>{{ p.name }}
                    @if (inherited().includes(p.code)) { <span class="text-xs text-muted">(from role)</span> }
                    @if (p.description) { <span class="block text-xs text-muted">{{ p.description }}</span> }
                  </span>
                </label>
              }
            </div>
          }
        </div>
      </div>
    }
  `,
})
export class PermissionMatrix {
  readonly permissions = input.required<Permission[]>();
  readonly selected = model<string[]>([]);
  readonly inherited = input<string[]>([]);
  readonly readonly = input(false);
  protected readonly grouped = computed(() => groupPermissions(this.permissions()));

  protected has(code: string): boolean {
    return this.selected().includes(code) || this.inherited().includes(code);
  }

  protected toggle(code: string, on: boolean): void {
    const set = new Set(this.selected());
    if (on) set.add(code);
    else set.delete(code);
    this.selected.set([...set]);
  }

  protected toggleGroup(items: Permission[]): void {
    const editable = items.filter((p) => !this.inherited().includes(p.code));
    const allOn = editable.every((p) => this.selected().includes(p.code));
    editable.forEach((p) => this.toggle(p.code, !allOn));
  }
}
