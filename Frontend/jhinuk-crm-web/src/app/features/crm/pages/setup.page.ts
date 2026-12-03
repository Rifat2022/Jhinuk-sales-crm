import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from 'primeng/button';
import { CheckboxModule } from 'primeng/checkbox';
import { ColorPickerModule } from 'primeng/colorpicker';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { NotifyService } from '../../../core/notify/notify.service';
import { CrmDialog } from '../components/crm-dialog';
import { LeadSource, LeadSourceInput, LeadStatus, LeadStatusInput, sourceIcon } from '../models/crm.models';
import { CrmAdminService } from '../services/crm-admin.service';
import { CrmLookupsService } from '../services/crm-lookups.service';

/** Pipeline stages (prospect, high priority, junk, client…) and lead sources (Facebook, Instagram…). */
@Component({
  selector: 'app-crm-setup',
  imports: [FormsModule, ButtonModule, CheckboxModule, ColorPickerModule, InputNumberModule, InputTextModule, TabsModule, TagModule, CrmDialog],
  template: `
    <div class="page max-w-4xl">
      <p-tabs value="statuses">
        <p-tablist>
          <p-tab value="statuses">Statuses</p-tab>
          <p-tab value="sources">Sources</p-tab>
        </p-tablist>
        <p-tabpanels class="!bg-transparent !px-0">
          <p-tabpanel value="statuses">
            <div class="mb-3 flex justify-end"><p-button label="Add status" icon="pi pi-plus" (onClick)="editStatus(null)" /></div>
            <div class="card !p-0">
              @for (s of statuses(); track s.id) {
                <button class="list-row w-full text-left" (click)="editStatus(s)">
                  <span class="h-4 w-4 shrink-0 rounded-full" [style.background]="s.color"></span>
                  <div class="min-w-0 flex-1">
                    <div class="flex flex-wrap items-center gap-2 font-medium">{{ s.name }} @if (s.nameBn) { <span class="text-sm text-muted">{{ s.nameBn }}</span> }
                      @if (s.isDefault) { <p-tag value="Default" severity="info" /> } @if (s.isWon) { <p-tag value="Won" severity="success" /> }
                      @if (s.isClosed && !s.isWon) { <p-tag value="Closed" severity="secondary" /> } @if (!s.isActive) { <p-tag value="Hidden" severity="warn" /> }</div>
                    <div class="text-xs text-muted">{{ s.leadCount }} leads · order {{ s.sortOrder }}</div>
                  </div>
                  <i class="pi pi-pencil text-slate-400"></i>
                </button>
              }
            </div>
          </p-tabpanel>
          <p-tabpanel value="sources">
            <div class="mb-3 flex justify-end"><p-button label="Add source" icon="pi pi-plus" (onClick)="editSource(null)" /></div>
            <div class="card !p-0">
              @for (s of sources(); track s.id) {
                <button class="list-row w-full text-left" (click)="editSource(s)">
                  <span class="flex h-9 w-9 items-center justify-center rounded-xl text-white" [style.background]="s.color"><i [class]="icon(s.icon)"></i></span>
                  <div class="min-w-0 flex-1">
                    <div class="flex items-center gap-2 font-medium">{{ s.name }} @if (!s.isActive) { <p-tag value="Hidden" severity="warn" /> }</div>
                    <div class="text-xs text-muted">{{ s.leadCount }} leads</div>
                  </div>
                  <i class="pi pi-pencil text-slate-400"></i>
                </button>
              }
            </div>
          </p-tabpanel>
        </p-tabpanels>
      </p-tabs>
    </div>

    <app-crm-dialog [(visible)]="statusOpen" [header]="statusId ? 'Edit status' : 'New status'">
      <div class="flex flex-col gap-4">
        <div class="grid-form">
          <div class="field"><label>Name</label><input pInputText [(ngModel)]="status.name" /></div>
          <div class="field"><label>Name (Bangla)</label><input pInputText [(ngModel)]="status.nameBn" /></div>
          <div class="field"><label>Colour</label><div class="flex items-center gap-2"><p-colorpicker [(ngModel)]="status.color" format="hex" appendTo="body" /><input pInputText [(ngModel)]="status.color" class="flex-1" /></div></div>
          <div class="field"><label>Order</label><p-inputnumber [(ngModel)]="status.sortOrder" [showButtons]="true" /></div>
        </div>
        <div class="flex flex-wrap gap-4 text-sm">
          <label class="flex items-center gap-2"><p-checkbox [binary]="true" [(ngModel)]="status.isDefault" />Default for new leads</label>
          <label class="flex items-center gap-2"><p-checkbox [binary]="true" [(ngModel)]="status.isWon" />Won (became client)</label>
          <label class="flex items-center gap-2"><p-checkbox [binary]="true" [(ngModel)]="status.isClosed" />Closed (no more follow-ups)</label>
          <label class="flex items-center gap-2"><p-checkbox [binary]="true" [(ngModel)]="status.isActive" />Active</label>
        </div>
      </div>
      <div footer class="flex w-full justify-between gap-2">
        @if (statusId) { <p-button label="Delete" severity="danger" [text]="true" icon="pi pi-trash" (onClick)="deleteStatus()" /> } @else { <span></span> }
        <p-button label="Save" icon="pi pi-check" (onClick)="saveStatus()" />
      </div>
    </app-crm-dialog>

    <app-crm-dialog [(visible)]="sourceOpen" [header]="sourceId ? 'Edit source' : 'New source'">
      <div class="grid-form">
        <div class="field"><label>Name</label><input pInputText [(ngModel)]="source.name" /></div>
        <div class="field"><label>Icon</label><input pInputText [(ngModel)]="source.icon" placeholder="pi pi-facebook" />
          <small class="text-xs text-muted">PrimeIcons class, e.g. pi pi-instagram</small></div>
        <div class="field"><label>Colour</label><div class="flex items-center gap-2"><p-colorpicker [(ngModel)]="source.color" format="hex" appendTo="body" /><input pInputText [(ngModel)]="source.color" class="flex-1" /></div></div>
        <div class="field"><label>Order</label><p-inputnumber [(ngModel)]="source.sortOrder" [showButtons]="true" /></div>
        <label class="flex items-center gap-2 text-sm"><p-checkbox [binary]="true" [(ngModel)]="source.isActive" />Active</label>
      </div>
      <div footer class="flex w-full justify-between gap-2">
        @if (sourceId) { <p-button label="Delete" severity="danger" [text]="true" icon="pi pi-trash" (onClick)="deleteSource()" /> } @else { <span></span> }
        <p-button label="Save" icon="pi pi-check" (onClick)="saveSource()" />
      </div>
    </app-crm-dialog>
  `,
})
export class SetupPage implements OnInit {
  private readonly service = inject(CrmAdminService);
  private readonly notify = inject(NotifyService);
  private readonly lookups = inject(CrmLookupsService);
  protected readonly icon = sourceIcon;
  protected readonly statuses = signal<LeadStatus[]>([]);
  protected readonly sources = signal<LeadSource[]>([]);
  protected statusOpen = false;
  protected sourceOpen = false;
  protected statusId: string | null = null;
  protected sourceId: string | null = null;
  protected status: LeadStatusInput = this.blankStatus();
  protected source: LeadSourceInput = this.blankSource();

  ngOnInit(): void {
    this.load();
  }

  protected editStatus(s: LeadStatus | null): void {
    this.statusId = s?.id ?? null;
    this.status = s
      ? { name: s.name, nameBn: s.nameBn, color: s.color, sortOrder: s.sortOrder, isDefault: s.isDefault, isWon: s.isWon, isClosed: s.isClosed, isActive: s.isActive }
      : this.blankStatus();
    this.statusOpen = true;
  }

  protected editSource(s: LeadSource | null): void {
    this.sourceId = s?.id ?? null;
    this.source = s ? { name: s.name, icon: s.icon, color: s.color, sortOrder: s.sortOrder, isActive: s.isActive } : this.blankSource();
    this.sourceOpen = true;
  }

  protected saveStatus(): void {
    this.service.saveStatus(this.statusId, { ...this.status, color: this.hex(this.status.color) }).subscribe({
      next: () => this.saved(() => (this.statusOpen = false)),
      error: (e) => this.notify.error(e),
    });
  }

  protected saveSource(): void {
    this.service.saveSource(this.sourceId, { ...this.source, color: this.hex(this.source.color) }).subscribe({
      next: () => this.saved(() => (this.sourceOpen = false)),
      error: (e) => this.notify.error(e),
    });
  }

  protected deleteStatus(): void {
    const id = this.statusId;
    if (id) this.notify.confirm('Delete this status?', () => this.service.deleteStatus(id).subscribe({
      next: () => this.saved(() => (this.statusOpen = false)), error: (e) => this.notify.error(e),
    }), { danger: true });
  }

  protected deleteSource(): void {
    const id = this.sourceId;
    if (id) this.notify.confirm('Delete this source?', () => this.service.deleteSource(id).subscribe({
      next: () => this.saved(() => (this.sourceOpen = false)), error: (e) => this.notify.error(e),
    }), { danger: true });
  }

  private saved(close: () => void): void {
    close();
    this.notify.success('Saved');
    this.load();
    this.lookups.load(true).subscribe();
  }

  private load(): void {
    this.service.statuses().subscribe((s) => this.statuses.set(s));
    this.service.sources().subscribe((s) => this.sources.set(s));
  }

  private hex(c: string): string {
    return c.startsWith('#') ? c : `#${c}`;
  }

  private blankStatus(): LeadStatusInput {
    return { name: '', nameBn: null, color: '#0d9488', sortOrder: 100, isDefault: false, isWon: false, isClosed: false, isActive: true };
  }

  private blankSource(): LeadSourceInput {
    return { name: '', icon: 'pi pi-globe', color: '#64748b', sortOrder: 100, isActive: true };
  }
}
