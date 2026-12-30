import { Component, inject, input, output, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { Alert } from '../../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../../core/api/ks-api';
import { ReviewItem } from '../../../../../core/api/models';
import { germanDay } from '../../../../../core/dates';
import { CoinTrailView } from '../coin-trail/coin-trail';
import { OpeningForm } from '../opening-form/opening-form';

/** Coins ohne Kauf in den Daten: Kurs des ersten bekannten Tags übernehmen oder den Kauf selbst angeben. */
@Component({
  selector: 'ks-opening-question',
  imports: [Alert, CoinTrailView, DecimalPipe, MatButtonModule, MatIconModule, OpeningForm],
  templateUrl: './opening-question.html',
  styleUrl: './opening-question.scss',
})
export class OpeningQuestion {
  private readonly api = inject(KsApi);

  readonly item = input.required<ReviewItem>();
  readonly saved = output<void>();

  protected readonly day = germanDay;
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected take(): void {
    const { accountId, assetId, atUtc } = this.item();
    this.busy.set(true);
    this.error.set(null);
    this.api.decideOpening(accountId!, assetId!, atUtc!, {}).subscribe({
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
