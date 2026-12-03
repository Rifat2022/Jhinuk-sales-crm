import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectButtonModule } from 'primeng/selectbutton';
import { SelectModule } from 'primeng/select';
import { TabsModule } from 'primeng/tabs';
import { TagModule } from 'primeng/tag';
import { TextareaModule } from 'primeng/textarea';
import { NotifyService } from '../../../core/notify/notify.service';
import { EmptyState } from '../../../shared/empty-state';
import { ApifyImportInput, ApifyPreset, ImportJob } from '../models/crm.models';
import { CrmAdminService } from '../services/crm-admin.service';
import { CrmLookupsService } from '../services/crm-lookups.service';

const PRESET_SOURCE: Record<string, string> = {
  'facebook-pages': 'facebook', 'instagram-profiles': 'instagram', 'google-maps': 'google', 'tiktok-profiles': 'tiktok',
};

/** Pull leads from Apify scrapers (Facebook pages, Instagram, Google Maps, TikTok) or an Excel/CSV file. */
@Component({
  selector: 'app-import',
  imports: [
    DatePipe, NgTemplateOutlet, FormsModule, RouterLink, AutoCompleteModule, ButtonModule, InputTextModule, MessageModule, SelectButtonModule, SelectModule, TabsModule,
    TagModule, TextareaModule, EmptyState,
  ],
  template: `
    <div class="page">
      <div class="grid gap-4 lg:grid-cols-5">
        <div class="lg:col-span-3">
          <p-tabs value="apify">
            <p-tablist>
              <p-tab value="apify"><i class="pi pi-cloud-download mr-2"></i>Apify</p-tab>
              <p-tab value="file"><i class="pi pi-file-excel mr-2"></i>Excel / CSV</p-tab>
            </p-tablist>
            <p-tabpanels class="!bg-transparent !px-0">
              <p-tabpanel value="apify">
                <div class="card flex flex-col gap-4">
                  <div class="field"><label>What to import</label>
                    <p-select [options]="presets()" optionLabel="label" optionValue="preset" [(ngModel)]="apify.preset" (onChange)="presetChanged()" /></div>
                  <div class="field"><label>How</label>
                    <p-selectbutton [options]="modes" optionLabel="label" optionValue="value" [(ngModel)]="apify.mode" [allowEmpty]="false" /></div>
                  @switch (apify.mode) {
                    @case ('run') {
                      <div class="field"><label>Actor</label><input pInputText [(ngModel)]="apify.actorId" placeholder="username/actor-name" />
                        <small class="text-xs text-muted">Runs on your Apify account; the results are imported automatically when the run finishes.</small></div>
                      <div class="field"><label>Actor input (JSON)</label>
                        <textarea pTextarea rows="7" class="font-mono text-xs" [(ngModel)]="apify.actorInput"></textarea></div>
                    }
                    @case ('dataset') {
                      <div class="field"><label>Dataset ID</label><input pInputText [(ngModel)]="apify.datasetId" placeholder="e.g. aBcD1234efGH" /></div>
                    }
                    @case ('run-result') {
                      <div class="field"><label>Run ID</label><input pInputText [(ngModel)]="apify.runId" /></div>
                    }
                  }
                  <ng-container *ngTemplateOutlet="common" />
                  <p-button label="Start import" icon="pi pi-play" (onClick)="startApify()" [loading]="busy()" />
                  <p class="text-xs text-muted">Set the Apify API token in Admin → Settings → Apify first.</p>
                </div>
              </p-tabpanel>
              <p-tabpanel value="file">
                <div class="card flex flex-col gap-4">
                  <label class="flex cursor-pointer flex-col items-center gap-2 rounded-2xl border-2 border-dashed border-line p-8 text-center hover:border-teal-400">
                    <i class="pi pi-upload text-3xl text-teal-600"></i>
                    <span class="font-medium">{{ file?.name ?? 'Choose .xlsx or .csv file' }}</span>
                    <span class="text-xs text-muted">Columns like Name, Phone, Email, Page, Followers, City, Notes are matched automatically.</span>
                    <input type="file" class="hidden" accept=".xlsx,.csv" (change)="pickFile($event)" />
                  </label>
                  <ng-container *ngTemplateOutlet="common" />
                  <p-button label="Upload & import" icon="pi pi-upload" (onClick)="uploadFile()" [loading]="busy()" [disabled]="!file" />
                </div>
              </p-tabpanel>
            </p-tabpanels>
          </p-tabs>

          <ng-template #common>
            <div class="grid-form">
              <div class="field"><label>Lead source</label>
                <p-select [options]="lookups.sources()" optionLabel="name" optionValue="id" [(ngModel)]="sourceId" appendTo="body" /></div>
              <div class="field"><label>Assign to</label>
                <p-select [options]="lookups.users()" optionLabel="fullName" optionValue="id" [(ngModel)]="assignToId" placeholder="Auto (round-robin) / unassigned" [showClear]="true" appendTo="body" /></div>
              <div class="field sm:col-span-2"><label>Tags</label>
                <p-autocomplete [(ngModel)]="tags" [multiple]="true" [typeahead]="false" [addOnBlur]="true" [separator]="','" fluid placeholder="e.g. dhaka, clothing" /></div>
            </div>
          </ng-template>
        </div>

        <div class="lg:col-span-2">
          <h3 class="mb-2 mt-1 px-1 font-semibold">Recent imports</h3>
          <div class="card !p-0">
            @for (j of jobs(); track j.id) {
              <div class="list-row items-start">
                <i class="pi mt-1 text-lg" [class.pi-cloud-download]="j.kind === 'Apify'" [class.pi-file-excel]="j.kind === 'File'" [style.color]="j.source.color"></i>
                <div class="min-w-0 flex-1">
                  <div class="flex flex-wrap items-center gap-2 text-sm font-medium">{{ j.fileName ?? j.preset }}
                    <p-tag [value]="j.status" [severity]="sev(j)" /></div>
                  <div class="text-xs text-muted">{{ j.source.name }} · {{ j.createdAt | date: 'd MMM, h:mm a' }} · {{ j.startedBy?.fullName }}</div>
                  @if (j.status === 'Completed' || j.total) {
                    <div class="mt-1 flex flex-wrap gap-2 text-xs">
                      <span class="chip bg-green-50 text-green-700">{{ j.created }} new</span>
                      <span class="chip bg-amber-50 text-amber-700">{{ j.duplicates }} duplicates</span>
                      @if (j.failed) { <span class="chip bg-red-50 text-red-700">{{ j.failed }} failed</span> }
                    </div>
                  }
                  @if (j.error) { <p class="mt-1 text-xs text-red-600">{{ j.error }}</p> }
                </div>
                <div class="flex shrink-0 flex-col gap-1">
                  @if (j.status === 'Running' || j.status === 'Pending') { <p-button icon="pi pi-refresh" [rounded]="true" [text]="true" (onClick)="sync(j)" ariaLabel="Check now" /> }
                  @if (j.created) { <p-button icon="pi pi-eye" [rounded]="true" [text]="true" [routerLink]="['/crm/leads']" [queryParams]="{ importJobId: j.id }" ariaLabel="View leads" /> }
                </div>
              </div>
            } @empty { <app-empty icon="pi pi-cloud-download" title="No imports yet" /> }
          </div>
        </div>
      </div>
    </div>
  `,
})
export class ImportPage implements OnInit, OnDestroy {
  private readonly service = inject(CrmAdminService);
  private readonly notify = inject(NotifyService);
  protected readonly lookups = inject(CrmLookupsService);
  protected readonly presets = signal<ApifyPreset[]>([]);
  protected readonly jobs = signal<ImportJob[]>([]);
  protected readonly busy = signal(false);
  protected readonly modes = [
    { label: 'Run actor', value: 'run' }, { label: 'Dataset', value: 'dataset' }, { label: 'Finished run', value: 'run-result' },
  ];
  protected apify: Pick<ApifyImportInput, 'mode' | 'preset' | 'actorId' | 'actorInput' | 'datasetId' | 'runId'> = {
    mode: 'run', preset: 'facebook-pages', actorId: null, actorInput: null, datasetId: null, runId: null,
  };
  protected sourceId = '';
  protected assignToId: string | null = null;
  protected tags: string[] = [];
  protected file: File | null = null;
  private timer: ReturnType<typeof setInterval> | null = null;

  ngOnInit(): void {
    this.lookups.load().subscribe(() => this.presetChanged());
    this.service.apifyPresets().subscribe((p) => {
      this.presets.set(p);
      this.presetChanged();
    });
    this.loadJobs();
    // Keep running imports fresh while the page is open.
    this.timer = setInterval(() => this.jobs().some((j) => j.status === 'Running' || j.status === 'Pending') && this.loadJobs(), 15000);
  }

  ngOnDestroy(): void {
    if (this.timer) clearInterval(this.timer);
  }

  protected presetChanged(): void {
    const p = this.presets().find((x) => x.preset === this.apify.preset);
    if (p) {
      this.apify.actorId = p.defaultActor;
      this.apify.actorInput = p.sampleInput;
    }
    const code = PRESET_SOURCE[this.apify.preset];
    const source = this.lookups.sources().find((s) => s.code === code) ?? this.lookups.sources()[0];
    if (source) this.sourceId = source.id;
  }

  protected startApify(): void {
    this.busy.set(true);
    this.service.startApify({ ...this.apify, sourceId: this.sourceId, assignToId: this.assignToId, tags: this.tags }).subscribe({
      next: (j) => this.started(j),
      error: (e) => this.failed(e),
    });
  }

  protected pickFile(e: Event): void {
    this.file = (e.target as HTMLInputElement).files?.[0] ?? null;
  }

  protected uploadFile(): void {
    if (!this.file) return;
    this.busy.set(true);
    this.service.importFile(this.file, this.sourceId, this.assignToId, this.tags).subscribe({
      next: (j) => {
        this.file = null;
        this.started(j);
      },
      error: (e) => this.failed(e),
    });
  }

  protected sync(j: ImportJob): void {
    this.service.sync(j.id).subscribe({ next: () => this.loadJobs(), error: (e) => this.notify.error(e) });
  }

  protected sev(j: ImportJob): 'success' | 'danger' | 'info' | 'warn' {
    return j.status === 'Completed' ? 'success' : j.status === 'Failed' ? 'danger' : j.status === 'Running' ? 'info' : 'warn';
  }

  private started(j: ImportJob): void {
    this.busy.set(false);
    if (j.status === 'Failed') this.notify.error(j.error ?? 'Import failed', 'Import failed');
    else this.notify.success(j.status === 'Completed' ? `${j.created} leads imported, ${j.duplicates} duplicates skipped` : 'Import started');
    this.lookups.load(true).subscribe();
    this.loadJobs();
  }

  private failed(e: unknown): void {
    this.busy.set(false);
    this.notify.error(e);
  }

  private loadJobs(): void {
    this.service.imports().subscribe((r) => this.jobs.set(r.items));
  }
}
