import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AutoCompleteModule } from 'primeng/autocomplete';
import { ButtonModule } from 'primeng/button';
import { InputNumberModule } from 'primeng/inputnumber';
import { InputTextModule } from 'primeng/inputtext';
import { MessageModule } from 'primeng/message';
import { SelectModule } from 'primeng/select';
import { TextareaModule } from 'primeng/textarea';
import { Subject, debounceTime, switchMap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { P } from '../../../core/auth/permissions';
import { NotifyService, fieldErrors } from '../../../core/notify/notify.service';
import { DuplicateLead, LeadInput, emptyLeadInput, sourceIcon } from '../models/crm.models';
import { StatusChip } from '../components/status-chip';
import { CrmLookupsService } from '../services/crm-lookups.service';
import { LeadsService } from '../services/leads.service';

@Component({
  selector: 'app-lead-form',
  imports: [FormsModule, RouterLink, AutoCompleteModule, ButtonModule, InputNumberModule, InputTextModule, MessageModule, SelectModule, TextareaModule, StatusChip],
  template: `
    <div class="page max-w-4xl">
      <h2 class="page-title mb-4 hidden lg:block">{{ id() ? 'Edit lead' : 'New lead' }}</h2>
      <form (ngSubmit)="save()" class="flex flex-col gap-4 pb-20 lg:pb-0">
        @if (duplicates().length) {
          <div class="rounded-2xl border border-amber-300 bg-amber-50 p-3">
            <p class="mb-2 font-medium text-amber-900"><i class="pi pi-exclamation-triangle mr-1"></i>Possible duplicate</p>
            @for (d of duplicates(); track d.id) {
              <a [routerLink]="['/crm/leads', d.id]" class="flex flex-wrap items-center gap-2 py-1 text-sm">
                <b>{{ d.name }}</b><span class="text-muted">matched on {{ d.matchedOn }}</span><app-status-chip [status]="d.status" />
                @if (d.assignedTo) { <span class="text-muted">· {{ d.assignedTo.fullName }}</span> }
              </a>
            }
          </div>
        }

        <section class="card">
          <h3 class="card-title">Lead</h3>
          <div class="grid-form">
            <div class="field"><label>Name *</label><input pInputText name="name" [(ngModel)]="form.name" placeholder="Customer or page name" />
              @if (errors()['name']) { <small class="field-error">{{ errors()['name'] }}</small> }</div>
            <div class="field"><label>Business / page name</label><input pInputText name="biz" [(ngModel)]="form.businessName" /></div>
            <div class="field"><label>Source *</label>
              <p-select name="source" [options]="lookups.sources()" optionLabel="name" optionValue="id" [(ngModel)]="form.sourceId" placeholder="Where did it come from?" appendTo="body">
                <ng-template #item let-s><span class="flex items-center gap-2"><i [class]="icon(s.icon)" [style.color]="s.color"></i>{{ s.name }}</span></ng-template>
              </p-select>
              @if (errors()['sourceId']) { <small class="field-error">{{ errors()['sourceId'] }}</small> }</div>
            <div class="field"><label>Source detail</label><input pInputText name="sd" [(ngModel)]="form.sourceDetail" placeholder="Campaign, referrer…" /></div>
            <div class="field"><label>Status</label>
              <p-select name="status" [options]="lookups.statuses()" optionLabel="name" optionValue="id" [(ngModel)]="form.statusId" placeholder="Default (New)" [showClear]="true" appendTo="body" /></div>
            @if (canAssign) {
              <div class="field"><label>Assign to</label>
                <p-select name="owner" [options]="lookups.users()" optionLabel="fullName" optionValue="id" [(ngModel)]="form.assignedToId" placeholder="Auto / me" [showClear]="true" appendTo="body">
                  <ng-template #item let-u><span>{{ u.fullName }} <span class="text-xs text-muted">· {{ u.openLeads }} open</span></span></ng-template>
                </p-select></div>
            }
          </div>
        </section>

        <section class="card">
          <h3 class="card-title">Contact</h3>
          <div class="grid-form">
            <div class="field"><label>Mobile</label><input pInputText name="phone" type="tel" [(ngModel)]="form.phone" (blur)="checkDuplicates()" placeholder="01XXXXXXXXX" />
              @if (errors()['phone']) { <small class="field-error">{{ errors()['phone'] }}</small> }</div>
            <div class="field"><label>WhatsApp</label><input pInputText name="wa" type="tel" [(ngModel)]="form.whatsApp" placeholder="Same as mobile if empty" /></div>
            <div class="field"><label>Alternate phone</label><input pInputText name="alt" type="tel" [(ngModel)]="form.alternatePhone" /></div>
            <div class="field"><label>Email</label><input pInputText name="email" type="email" [(ngModel)]="form.email" (blur)="checkDuplicates()" />
              @if (errors()['email']) { <small class="field-error">{{ errors()['email'] }}</small> }</div>
            <div class="field"><label>Page / profile link</label><input pInputText name="page" [(ngModel)]="form.pageUrl" (blur)="checkDuplicates()" placeholder="facebook.com/yourpage" /></div>
            <div class="field"><label>Website</label><input pInputText name="web" [(ngModel)]="form.website" /></div>
            <div class="field"><label>City</label><input pInputText name="city" [(ngModel)]="form.city" /></div>
            <div class="field"><label>Address</label><input pInputText name="addr" [(ngModel)]="form.address" /></div>
          </div>
        </section>

        <section class="card">
          <h3 class="card-title">Page insights & value</h3>
          <div class="grid grid-cols-2 gap-4 lg:grid-cols-3">
            <div class="field"><label>Followers</label><p-inputnumber name="fol" [(ngModel)]="form.followersCount" [min]="0" /></div>
            <div class="field"><label>Likes</label><p-inputnumber name="likes" [(ngModel)]="form.likesCount" [min]="0" /></div>
            <div class="field"><label>Posts</label><p-inputnumber name="posts" [(ngModel)]="form.postsCount" [min]="0" /></div>
            <div class="field"><label>Rating</label><p-inputnumber name="rating" [(ngModel)]="form.rating" [min]="0" [max]="5" [maxFractionDigits]="1" /></div>
            <div class="field"><label>Category</label><input pInputText name="cat" [(ngModel)]="form.category" placeholder="Clothing, restaurant…" /></div>
            <div class="field"><label>Estimated value (BDT)</label><p-inputnumber name="val" [(ngModel)]="form.estimatedValue" [min]="0" /></div>
          </div>
          <div class="field mt-4"><label>Tags</label>
            <p-autocomplete name="tags" [(ngModel)]="form.tags" [multiple]="true" [typeahead]="true" [suggestions]="tagSuggestions()" (completeMethod)="suggestTags($event.query)"
                            [addOnBlur]="true" [addOnTab]="true" [separator]="','" fluid placeholder="Type and press Enter" /></div>
          <div class="field mt-4"><label>Notes</label><textarea pTextarea name="notes" rows="3" [(ngModel)]="form.notes" [autoResize]="true"></textarea></div>
        </section>

        <div class="safe-bottom fixed inset-x-0 bottom-0 z-30 flex gap-2 border-t border-line bg-white p-3 lg:static lg:justify-end lg:border-0 lg:bg-transparent lg:p-0">
          <p-button label="Cancel" severity="secondary" [text]="true" (onClick)="cancel()" />
          <p-button type="submit" class="flex-1 lg:flex-none" styleClass="w-full" [label]="id() ? 'Save changes' : 'Create lead'" icon="pi pi-check" [loading]="saving()" />
        </div>
      </form>
    </div>
  `,
})
export class LeadFormPage implements OnInit {
  readonly id = input<string>();
  private readonly service = inject(LeadsService);
  private readonly notify = inject(NotifyService);
  private readonly router = inject(Router);
  protected readonly lookups = inject(CrmLookupsService);
  protected readonly canAssign = inject(AuthService).hasPermission(P.leadsAssign);
  protected readonly icon = sourceIcon;

  protected form: LeadInput = emptyLeadInput();
  protected readonly saving = signal(false);
  protected readonly errors = signal<Record<string, string>>({});
  protected readonly duplicates = signal<DuplicateLead[]>([]);
  protected readonly tagSuggestions = signal<string[]>([]);
  private readonly dup$ = new Subject<void>();

  constructor() {
    this.dup$
      .pipe(
        debounceTime(300),
        switchMap(() => this.service.duplicates({ phone: this.form.phone, pageUrl: this.form.pageUrl, email: this.form.email, excludeId: this.id() ?? null })),
      )
      .subscribe({ next: (d) => this.duplicates.set(d), error: () => undefined });
  }

  ngOnInit(): void {
    this.lookups.load().subscribe((l) => {
      if (!this.id() && !this.form.sourceId) this.form.sourceId = l.sources.find((s) => s.isActive)?.id ?? '';
    });
    const id = this.id();
    if (id)
      this.service.get(id).subscribe((l) => {
        this.form = {
          name: l.name, businessName: l.businessName, pageUrl: l.pageUrl, website: l.website, phone: l.phone, alternatePhone: l.alternatePhone,
          whatsApp: l.whatsApp, email: l.email, address: l.address, city: l.city, category: l.category, followersCount: l.followersCount,
          likesCount: l.likesCount, postsCount: l.postsCount, rating: l.rating, estimatedValue: l.estimatedValue, notes: l.notes, tags: [...l.tags],
          sourceId: l.source.id, sourceDetail: l.sourceDetail, statusId: l.status.id, assignedToId: l.assignedTo?.id ?? null,
        };
      });
  }

  protected checkDuplicates(): void {
    if (this.form.phone || this.form.pageUrl || this.form.email) this.dup$.next();
  }

  protected suggestTags(query: string): void {
    const q = query.toLowerCase();
    this.tagSuggestions.set(this.lookups.tags().filter((t) => t.toLowerCase().includes(q) && !this.form.tags.includes(t)).slice(0, 10));
  }

  protected save(): void {
    this.saving.set(true);
    this.errors.set({});
    const blank = (v: string | null) => (v && v.trim() ? v.trim() : null);
    const f = this.form;
    const input: LeadInput = {
      ...f, name: f.name.trim(), businessName: blank(f.businessName), pageUrl: blank(f.pageUrl), website: blank(f.website), phone: blank(f.phone),
      alternatePhone: blank(f.alternatePhone), whatsApp: blank(f.whatsApp), email: blank(f.email), address: blank(f.address), city: blank(f.city),
      category: blank(f.category), notes: blank(f.notes), sourceDetail: blank(f.sourceDetail),
    };
    const id = this.id();
    (id ? this.service.update(id, input) : this.service.create(input)).subscribe({
      next: (l) => {
        this.notify.success(id ? 'Lead saved' : 'Lead created');
        this.lookups.load(true).subscribe();
        void this.router.navigate(['/crm/leads', l.id], { replaceUrl: true });
      },
      error: (e) => {
        this.saving.set(false);
        this.errors.set(fieldErrors(e));
        this.notify.error(e);
      },
    });
  }

  protected cancel(): void {
    const id = this.id();
    void this.router.navigateByUrl(id ? `/crm/leads/${id}` : '/crm/leads');
  }
}
