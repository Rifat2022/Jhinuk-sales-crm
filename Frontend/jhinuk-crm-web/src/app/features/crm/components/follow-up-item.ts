import { DatePipe } from '@angular/common';
import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { MenuModule } from 'primeng/menu';
import { MenuItem } from 'primeng/api';
import { FOLLOW_UP_ICONS, FollowUp, whatsAppLink } from '../models/crm.models';
import { StatusChip } from './status-chip';

export type FollowUpAction = 'done' | 'reschedule' | 'cancel';

/** One follow-up row (agenda, lead page, calendar day list) with call/WhatsApp shortcuts. */
@Component({
  selector: 'app-follow-up-item',
  imports: [DatePipe, RouterLink, ButtonModule, MenuModule, StatusChip],
  template: `
    <div class="list-row items-start">
      <span class="mt-0.5 flex h-10 w-10 shrink-0 items-center justify-center rounded-xl"
            [class.bg-red-50]="f().isOverdue" [class.text-red-600]="f().isOverdue" [class.bg-teal-50]="!f().isOverdue" [class.text-teal-700]="!f().isOverdue">
        <i [class]="icons[f().type]"></i></span>
      <div class="min-w-0 flex-1">
        <div class="flex flex-wrap items-center gap-2">
          <span class="font-medium" [class.line-through]="f().status === 'Cancelled'">{{ f().title }}</span>
          @if (f().status !== 'Scheduled') { <span class="chip bg-slate-100 text-slate-600">{{ f().status }}</span> }
        </div>
        @if (showLead()) {
          <a [routerLink]="['/crm/leads', f().leadId]" class="text-sm text-teal-700">{{ f().leadName }}@if (f().leadBusinessName) { · {{ f().leadBusinessName }} }</a>
        }
        <div class="text-xs" [class.text-red-600]="f().isOverdue" [class.text-muted]="!f().isOverdue">
          <i class="pi pi-clock mr-1 text-[10px]"></i>{{ f().startAt | date: 'EEE d MMM, h:mm a' }}
          @if (f().location) { · <i class="pi pi-map-marker text-[10px]"></i> {{ f().location }} }
          · {{ f().assignedTo.fullName }}
        </div>
        @if (f().notes) { <div class="mt-1 text-xs text-slate-500">{{ f().notes }}</div> }
        @if (f().outcome) { <div class="mt-1 text-xs text-slate-500">Outcome: {{ f().outcome }}</div> }
        @if (showLead()) { <div class="mt-1"><app-status-chip [status]="f().leadStatus" /></div> }
      </div>
      <div class="flex shrink-0 items-center">
        @if (f().leadPhone && f().status === 'Scheduled') {
          <a [href]="'tel:' + f().leadPhone" class="flex h-9 w-9 items-center justify-center rounded-full text-teal-700 hover:bg-teal-50" aria-label="Call"><i class="pi pi-phone"></i></a>
          <a [href]="wa(f().leadPhone)" target="_blank" rel="noopener" class="flex h-9 w-9 items-center justify-center rounded-full text-green-600 hover:bg-green-50" aria-label="WhatsApp"><i class="pi pi-whatsapp"></i></a>
        }
        @if (f().status === 'Scheduled' && canManage()) {
          <p-button icon="pi pi-check" [rounded]="true" [text]="true" severity="success" ariaLabel="Done" (onClick)="action.emit('done')" />
          <p-button icon="pi pi-ellipsis-v" [rounded]="true" [text]="true" severity="secondary" ariaLabel="More" (onClick)="menu.toggle($event)" />
          <p-menu #menu [model]="items" [popup]="true" appendTo="body" />
        }
      </div>
    </div>
  `,
})
export class FollowUpItem {
  readonly f = input.required<FollowUp>({ alias: 'followUp' });
  readonly showLead = input(true);
  readonly canManage = input(true);
  readonly action = output<FollowUpAction>();
  protected readonly icons = FOLLOW_UP_ICONS;
  protected readonly wa = whatsAppLink;
  protected readonly items: MenuItem[] = [
    { label: 'Reschedule', icon: 'pi pi-calendar', command: () => this.action.emit('reschedule') },
    { label: 'Cancel', icon: 'pi pi-times', command: () => this.action.emit('cancel') },
  ];
}
