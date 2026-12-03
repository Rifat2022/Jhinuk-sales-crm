import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Avatar } from '../../../shared/avatar';
import { AgoPipe, CompactPipe } from '../../../shared/pipes';
import { LeadListItem, sourceIcon, whatsAppLink } from '../models/crm.models';
import { StatusChip } from './status-chip';

/** Lead as a phone card: tap to open, one-tap call / WhatsApp / log. */
@Component({
  selector: 'app-lead-card',
  imports: [RouterLink, Avatar, AgoPipe, CompactPipe, StatusChip],
  template: `
    <div class="border-b border-line bg-white px-3 py-3 last:border-b-0">
      <a [routerLink]="['/crm/leads', lead().id]" class="flex items-start gap-3">
        <span class="relative">
          <app-avatar [name]="lead().name" [size]="44" />
          <span class="absolute -bottom-1 -right-1 flex h-5 w-5 items-center justify-center rounded-full text-[10px] text-white ring-2 ring-white" [style.background]="lead().source.color">
            <i [class]="icon(lead().source.icon)"></i></span>
        </span>
        <span class="min-w-0 flex-1">
          <span class="flex items-center justify-between gap-2">
            <span class="truncate font-semibold">{{ lead().name }}</span>
            <app-status-chip [status]="lead().status" />
          </span>
          @if (lead().businessName) { <span class="block truncate text-sm text-slate-600">{{ lead().businessName }}</span> }
          <span class="mt-0.5 flex flex-wrap gap-x-3 text-xs text-muted">
            @if (lead().phone) { <span><i class="pi pi-phone text-[10px]"></i> {{ lead().phone }}</span> }
            @if (lead().followersCount) { <span><i class="pi pi-users text-[10px]"></i> {{ lead().followersCount | compact }}</span> }
            @if (lead().city) { <span><i class="pi pi-map-marker text-[10px]"></i> {{ lead().city }}</span> }
          </span>
          @if (lead().nextFollowUpAt) {
            <span class="mt-1 block text-xs" [class.text-red-600]="overdue()" [class.text-teal-700]="!overdue()">
              <i class="pi pi-calendar text-[10px]"></i> Follow-up {{ lead().nextFollowUpAt | ago }}</span>
          } @else if (lead().lastContactedAt) {
            <span class="mt-1 block text-xs text-muted">Contacted {{ lead().lastContactedAt | ago }}</span>
          }
        </span>
      </a>
      <div class="mt-2 flex gap-2 pl-14">
        @if (lead().phone) {
          <a [href]="'tel:' + lead().phone" class="chip bg-teal-50 py-1.5 text-teal-700 active:bg-teal-100"><i class="pi pi-phone"></i>Call</a>
          <a [href]="wa(lead().whatsApp ?? lead().phone)" target="_blank" rel="noopener" class="chip bg-green-50 py-1.5 text-green-700 active:bg-green-100"><i class="pi pi-whatsapp"></i>WhatsApp</a>
        }
        <button class="chip bg-slate-100 py-1.5 text-slate-700 active:bg-slate-200" (click)="log.emit()"><i class="pi pi-pencil"></i>Log</button>
      </div>
    </div>
  `,
})
export class LeadCard {
  readonly lead = input.required<LeadListItem>();
  readonly log = output<void>();
  protected readonly icon = sourceIcon;
  protected readonly wa = whatsAppLink;
  protected overdue(): boolean {
    const at = this.lead().nextFollowUpAt;
    return !!at && new Date(at).getTime() < Date.now();
  }
}
