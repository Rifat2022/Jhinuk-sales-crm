import { Component, computed, input } from '@angular/core';

/** Round avatar: the picture when there is one, otherwise initials on a colour derived from the name. */
@Component({
  selector: 'app-avatar',
  template: `
    @if (url()) {
      <img [src]="url()" [alt]="name()" class="rounded-full object-cover" [style.width.px]="size()" [style.height.px]="size()" />
    } @else {
      <span
        class="inline-flex items-center justify-center rounded-full font-semibold text-white"
        [style.width.px]="size()" [style.height.px]="size()" [style.fontSize.px]="size() * 0.4" [style.background]="color()"
      >{{ initials() }}</span>
    }
  `,
  host: { class: 'inline-flex shrink-0' },
})
export class Avatar {
  readonly name = input<string | null | undefined>('');
  readonly url = input<string | null | undefined>(null);
  readonly size = input(36);

  protected readonly initials = computed(() =>
    (this.name() ?? '?').split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0]!.toUpperCase()).join('') || '?',
  );
  protected readonly color = computed(() => {
    const palette = ['#0d9488', '#2563eb', '#7c3aed', '#db2777', '#ea580c', '#16a34a', '#0891b2', '#4f46e5'];
    let h = 0;
    for (const c of this.name() ?? '') h = (h * 31 + c.charCodeAt(0)) >>> 0;
    return palette[h % palette.length];
  });
}
