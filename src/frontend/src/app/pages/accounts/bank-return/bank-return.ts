import { Component, DOCUMENT, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { BankReturn } from '../../../core/api/models';
import { ConnectionStore } from '../../../core/stores/connection-store';
import { BankSteps } from '../bank-steps/bank-steps';
import { Leave } from '../bank-steps/leave';

/** Hier landet der Browser nach der Anmeldung bei der Bank. Die App schließt die Verbindung selbst ab, niemand muss etwas kopieren. */
@Component({
  selector: 'ks-bank-return',
  imports: [RouterLink, MatButtonModule, MatIconModule, MatProgressBarModule, BankSteps],
  templateUrl: './bank-return.html',
  styleUrl: './bank-return.scss',
})
export class BankReturnPage {
  private readonly api = inject(KsApi);
  private readonly connections = inject(ConnectionStore);
  private readonly leave = inject(Leave);

  protected readonly result = signal<BankReturn | null>(null);
  /** Der erste Kontostand ist noch unterwegs. */
  protected readonly fetching = signal(false);
  protected readonly failed = signal<string | null>(null);
  protected readonly busy = signal(false);

  constructor() {
    const address = inject(DOCUMENT).location.search;
    // Der Code gilt nur einmal: Er soll weder im Verlauf stehen noch beim Neuladen ein zweites Mal losgehen.
    void inject(Router).navigate([], { queryParams: {}, replaceUrl: true });
    if (!address.includes('state=')) {
      this.failed.set('Hier kommst du nach der Anmeldung bei deiner Bank an. Starte sie beim Konto.');
      return;
    }
    this.api.returnFromBank(address).subscribe({
      next: (r) => {
        this.result.set(r);
        if (r.outcome === 'Connected') this.fetch(r.accountId);
      },
      error: (e: unknown) => this.failed.set(errorMessage(e)),
    });
  }

  /** Der erste Abruf. War vor Kurzem schon einer, gilt der letzte Stand, bis acht Stunden um sind. */
  private fetch(accountId: string): void {
    this.fetching.set(true);
    const done = () => {
      this.fetching.set(false);
      this.connections.reload();
    };
    this.api.bankStatus(accountId).subscribe({
      // Klappt der erste Abruf nicht, steht der Grund beim Konto; verbunden ist es trotzdem.
      next: (s) => (s.nextFetchAtUtc ? done() : this.api.syncAccount(accountId, 'bank').subscribe({ next: done, error: done })),
      error: done,
    });
  }

  /** Die Bank steht schon fest; ohne ihren Namen käme bei „Sparkasse“ wieder die Auswahl. */
  protected again(r: BankReturn): void {
    this.busy.set(true);
    this.api.startBank(r.accountId, undefined, r.bank).subscribe({
      next: (s) => (s.url ? this.leave.to(s.url) : this.busy.set(false)),
      error: (e: unknown) => {
        this.busy.set(false);
        this.result.set(null);
        this.failed.set(errorMessage(e));
      },
    });
  }
}
