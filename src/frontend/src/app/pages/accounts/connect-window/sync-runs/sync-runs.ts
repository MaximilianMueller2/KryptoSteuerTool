import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { KsApi } from '../../../../core/api/ks-api';
import { SyncRunView } from '../../../../core/api/models';
import { ConnectionStore } from '../../../../core/stores/connection-store';

/** Protokoll der letzten Abrufe eines Kontos, eingeklappt; lädt erst beim Öffnen. */
@Component({ selector: 'ks-sync-runs', imports: [DatePipe, MatIconModule], templateUrl: './sync-runs.html', styleUrl: './sync-runs.scss' })
export class SyncRuns {
  readonly accountId = input.required<string>();
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);

  protected readonly opened = signal(false);
  protected readonly runs = signal<SyncRunView[] | null>(null);
  protected readonly failed = signal(false);
  protected readonly rows = computed(() => this.runs()?.map((r) => ({ ...r, text: textOf(r) })) ?? []);

  constructor() {
    effect(() => {
      const id = this.accountId();
      this.connections.finished();
      if (this.opened()) untracked(() => this.api.syncRuns(id).subscribe({ next: (r) => { this.runs.set(r); this.failed.set(false); }, error: () => this.failed.set(true) }));
    });
  }
}

function textOf(r: SyncRunView): string {
  if (r.problem) return r.problem;
  const found = r.new === 0 ? 'nichts Neues' : r.new === 1 ? '1 neue Buchung' : `${r.new} neue Buchungen`;
  return r.errors ? `${found}, ${r.errors} nicht lesbar` : found;
}
