import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { AgoPipe } from '../../../shared/pipes';
import { EmptyState } from '../../../shared/empty-state';
import { LoginHistory, deviceIcon } from '../../profile/models/profile.models';
import { LoginHistoryList } from '../../profile/pages/login-history-list';
import { ActiveSession } from '../models/admin.models';
import { AdminUsersService } from '../services/admin-users.service';

/** Who signed in, when, from which device and where — and who is signed in right now. */
@Component({
  selector: 'app-login-activity',
  imports: [DatePipe, FormsModule, RouterLink, ButtonModule, SelectModule, TabsModule, AgoPipe, EmptyState, LoginHistoryList],
  template: `
    <div class="page">
      <p-tabs value="online">
        <p-tablist>
          <p-tab value="online"><i class="pi pi-circle-fill mr-2 text-[8px] text-green-500"></i>Signed in now</p-tab>
          <p-tab value="history">Login history</p-tab>
        </p-tablist>
        <p-tabpanels class="!bg-transparent !px-0">
          <p-tabpanel value="online">
            <div class="card !p-0">
              @for (s of active(); track s.id) {
                <a class="list-row" [routerLink]="['/admin/users', s.userId]">
                  <i [class]="icon(s.platform, s.operatingSystem) + ' text-xl text-teal-700'"></i>
                  <div class="min-w-0 flex-1">
                    <div class="font-medium">{{ s.userName }}</div>
                    <div class="muted truncate text-xs">{{ s.deviceName ?? ((s.browser ?? '?') + ' / ' + (s.operatingSystem ?? s.platform)) }} · {{ s.loginMethod }} · {{ s.ipAddress }}@if (s.location) { · {{ s.location }} }</div>
                  </div>
                  <div class="shrink-0 text-right text-xs text-muted">since {{ s.createdAt | date: 'dd MMM, h:mm a' }}<br />active {{ s.lastSeenAt | ago }}</div>
                </a>
              } @empty { <app-empty icon="pi pi-users" title="Nobody is signed in" /> }
              @if (activeMore()) { <div class="p-3 text-center"><p-button label="Load more" [text]="true" (onClick)="loadActive(true)" /></div> }
            </div>
          </p-tabpanel>
          <p-tabpanel value="history">
            <div class="mb-3 flex flex-wrap gap-2">
              <p-select [options]="results" optionLabel="label" optionValue="value" [(ngModel)]="succeeded" placeholder="Result" [showClear]="true" (onChange)="loadHistory()" />
              <p-select [options]="platforms" [(ngModel)]="platform" placeholder="Platform" [showClear]="true" (onChange)="loadHistory()" />
            </div>
            <div class="card !p-0">
              <app-login-history-list [items]="history()" [showUser]="true" />
              @if (historyMore()) { <div class="p-3 text-center"><p-button label="Load more" [text]="true" (onClick)="loadHistory(true)" /></div> }
            </div>
          </p-tabpanel>
        </p-tabpanels>
      </p-tabs>
    </div>
  `,
})
export class LoginActivityPage implements OnInit {
  private readonly service = inject(AdminUsersService);
  protected readonly active = signal<ActiveSession[]>([]);
  protected readonly activeMore = signal(false);
  protected readonly history = signal<LoginHistory[]>([]);
  protected readonly historyMore = signal(false);
  protected readonly results = [{ label: 'Succeeded', value: true }, { label: 'Failed', value: false }];
  protected readonly platforms = ['web', 'android', 'ios'];
  protected succeeded: boolean | null = null;
  protected platform: string | null = null;
  protected icon = deviceIcon;
  private activePage = 1;
  private historyPage = 1;

  ngOnInit(): void {
    this.loadActive();
    this.loadHistory();
  }

  protected loadActive(more = false): void {
    this.activePage = more ? this.activePage + 1 : 1;
    this.service.activeSessions({ page: this.activePage, pageSize: 50 }).subscribe((r) => {
      this.active.set(more ? [...this.active(), ...r.items] : r.items);
      this.activeMore.set(r.hasNext);
    });
  }

  protected loadHistory(more = false): void {
    this.historyPage = more ? this.historyPage + 1 : 1;
    this.service.loginHistory({ page: this.historyPage, pageSize: 50, succeeded: this.succeeded, platform: this.platform }).subscribe((r) => {
      this.history.set(more ? [...this.history(), ...r.items] : r.items);
      this.historyMore.set(r.hasNext);
    });
  }
}
