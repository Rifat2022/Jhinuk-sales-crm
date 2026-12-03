import { Component, input } from '@angular/core';
import { StatusRef } from '../models/crm.models';

@Component({
  selector: 'app-status-chip',
  template: `
    <span class="chip whitespace-nowrap" [style.background]="status().color + '1f'" [style.color]="status().color">
      <span class="h-1.5 w-1.5 rounded-full" [style.background]="status().color"></span>{{ status().name }}
    </span>
  `,
  host: { class: 'inline-flex' },
})
export class StatusChip {
  readonly status = input.required<StatusRef>();
}
