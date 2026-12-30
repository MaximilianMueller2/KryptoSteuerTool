import { Component, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Alert } from '../../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../../core/api/ks-api';
import { ReviewItem } from '../../../../../core/api/models';
import { CoinTrailView } from '../coin-trail/coin-trail';
import { OpeningForm } from '../opening-form/opening-form';

/** Verkaufte Coins ohne erkennbare Herkunft: eigene Angabe oder bewusst die ungünstigste Annahme (0 € Kaufpreis). */
@Component({
  selector: 'ks-missing-coins',
  imports: [Alert, CoinTrailView, MatButtonModule, MatIconModule, OpeningForm],
  templateUrl: './missing-coins.html',
  styleUrl: './missing-coins.scss',
})
export class MissingCoins {
  private readonly api = inject(KsApi);

  readonly item = input.required<ReviewItem>();
  readonly saved = output<void>();

  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected zero(): void {
    const { accountId, assetId, atUtc } = this.item();
    this.busy.set(true);
    this.error.set(null);
    this.api.decideOpening(accountId!, assetId!, atUtc!, { costEur: 0 }).subscribe({
      next: () => {
        this.busy.set(false);
        this.saved.emit();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
