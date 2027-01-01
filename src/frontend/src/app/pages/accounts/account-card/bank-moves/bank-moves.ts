import { Component, effect, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { KsApi } from '../../../../core/api/ks-api';
import { BankMove } from '../../../../core/api/models';
import { ConnectionStore } from '../../../../core/stores/connection-store';

/** Letzte Umsätze eines Bankkontos, erst beim Aufklappen geladen. */
@Component({
  selector: 'ks-bank-moves',
  imports: [DatePipe, DecimalPipe],
  templateUrl: './bank-moves.html',
  styleUrl: './bank-moves.scss',
})
export class BankMoves {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);

  readonly accountId = input.required<string>();
  protected readonly open = signal(false);
  protected readonly moves = signal<BankMove[] | null>(null);

  constructor() {
    effect((onCleanup) => {
      this.connections.finished();
      if (!this.open()) return;
      const request = this.api.bankMoves(this.accountId()).subscribe({ next: (m) => this.moves.set(m), error: () => undefined });
      onCleanup(() => request.unsubscribe());
    });
  }
}
