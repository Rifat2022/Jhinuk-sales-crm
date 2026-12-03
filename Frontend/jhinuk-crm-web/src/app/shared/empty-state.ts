import { Component, input } from '@angular/core';

@Component({
  selector: 'app-empty',
  template: `
    <div class="flex flex-col items-center justify-center px-4 py-12 text-center">
      <i class="{{ icon() }} mb-3 text-4xl text-slate-300"></i>
      <p class="font-medium text-slate-600">{{ title() }}</p>
      @if (hint()) { <p class="muted mt-1">{{ hint() }}</p> }
      <ng-content />
    </div>
  `,
})
export class EmptyState {
  readonly icon = input('pi pi-inbox');
  readonly title = input('Nothing here yet');
  readonly hint = input<string | null>(null);
}
