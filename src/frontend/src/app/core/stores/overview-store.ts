import { Injectable, computed, inject, signal } from '@angular/core';
import { KsApi } from '../api/ks-api';
import { Overview } from '../api/models';

/** Gemeinsamer Stand für Startseite und Navigation (offene Punkte); Seiten rufen nach Änderungen `refresh()` auf. */
@Injectable({ providedIn: 'root' })
export class OverviewStore {
  private readonly api = inject(KsApi);

  readonly overview = signal<Overview | null>(null);
  readonly unreachable = signal(false);
  readonly openFindings = computed(() => this.overview()?.openFindings ?? 0);

  refresh(): void {
    this.api.overview().subscribe({
      next: (o) => {
        this.overview.set(o);
        this.unreachable.set(false);
      },
      error: () => this.unreachable.set(true),
    });
  }
}
