import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, of, shareReplay, tap } from 'rxjs';
import { ApiService } from '../../../core/api/api.service';
import { CrmLookups } from '../models/crm.models';

/** Statuses, sources, assignable users and tags, loaded once and shared by every CRM screen. */
@Injectable({ providedIn: 'root' })
export class CrmLookupsService {
  private readonly api = inject(ApiService);
  private readonly data = signal<CrmLookups | null>(null);
  private inFlight: Observable<CrmLookups> | null = null;

  readonly lookups = this.data.asReadonly();
  readonly statuses = computed(() => (this.data()?.statuses ?? []).filter((s) => s.isActive));
  readonly sources = computed(() => (this.data()?.sources ?? []).filter((s) => s.isActive));
  readonly users = computed(() => this.data()?.users ?? []);
  readonly tags = computed(() => this.data()?.tags ?? []);

  load(force = false): Observable<CrmLookups> {
    const current = this.data();
    if (current && !force) return of(current);
    this.inFlight ??= this.api.get<CrmLookups>('crm/setup/lookups').pipe(
      tap({ next: (d) => this.data.set(d), finalize: () => (this.inFlight = null) }),
      shareReplay(1),
    );
    return this.inFlight;
  }

  ensure(): void {
    this.load().subscribe({ error: () => undefined });
  }
}
