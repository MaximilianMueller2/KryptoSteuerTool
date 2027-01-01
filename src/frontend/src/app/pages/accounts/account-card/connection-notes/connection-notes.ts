import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { map } from 'rxjs';
import { KsApi } from '../../../../core/api/ks-api';
import { Account, ApiProviderKey, BalanceMismatch, Connection } from '../../../../core/api/models';
import { ConnectionStore } from '../../../../core/stores/connection-store';

interface Notes { newerCount: number; newestOn: string | null; differences: BalanceMismatch[]; warnings: string[] }

/** Was an einer Verbindung gerade zu tun ist, offen auf der Karte: neue Käufe ohne Datei, abweichender Bestand, Warnungen zum Schlüssel. Ist nichts, steht hier nichts. */
@Component({
  selector: 'ks-connection-notes',
  imports: [DatePipe, DecimalPipe, MatIconModule],
  templateUrl: './connection-notes.html',
})
export class ConnectionNotes {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);

  readonly account = input.required<Account>();
  readonly connection = input.required<Connection>();

  protected readonly notes = signal<Notes | null>(null);
  /** Banken melden jede Bewegung, Scalable nur Käufe und Verkäufe. */
  protected readonly newerText = computed(() => {
    const n = this.notes()?.newerCount ?? 0;
    if (this.connection().provider === 'scalable') return n === 1 ? '1 Kauf oder Verkauf' : `${n} Käufe oder Verkäufe`;
    return n === 1 ? '1 Bewegung' : `${n} Bewegungen`;
  });
  private readonly key = computed(() => `${this.account().id} ${this.connection().provider} ${this.connection().lastSyncAtUtc}`);

  constructor() {
    effect((onCleanup) => {
      this.key();
      this.connections.finished();
      const request = untracked(() => this.load()).subscribe({ next: (n) => this.notes.set(n), error: () => undefined });
      onCleanup(() => request.unsubscribe());
    });
  }

  private load() {
    const id = this.account().id;
    const none: Notes = { newerCount: 0, newestOn: null, differences: [], warnings: [] };
    switch (this.connection().provider) {
      // Bei einem reinen Bankkonto gibt es keine Datei, die fehlen könnte.
      case 'bank': return this.api.bankStatus(id).pipe(map((s): Notes => (this.account().type === 'Bank' ? none : { ...none, newerCount: s.newerCount, newestOn: s.newestOn })));
      case 'scalable': return this.api.scalableStatus(id).pipe(map((s): Notes => ({ ...none, newerCount: s.newerCount, newestOn: s.newestOn })));
      case 'wallet': return this.api.walletStatus(id).pipe(map((s): Notes => ({ ...none, differences: s.differences })));
      default: return this.api.connectionStatus(id, this.connection().provider as ApiProviderKey).pipe(map((s): Notes => ({ ...none, warnings: s.warnings })));
    }
  }
}
