import { Component, inject, input, output, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { Alert } from '../../../../../core/alert/alert';
import { KsApi, errorMessage } from '../../../../../core/api/ks-api';
import { Opening } from '../../../../../core/api/models';
import { germanDay } from '../../../../../core/dates';
import { OpeningForm } from '../opening-form/opening-form';

const BASIS: Record<Opening['basis'], string> = {
  Automatic: 'von der App ermittelt', Estimated: 'Kurs vom ersten bekannten Tag', Stated: 'deine Angabe',
};

/** Angesetzte Anfangsbestände mit ihrer Grundlage; eigene Angaben lassen sich zurücknehmen, automatische ändern. */
@Component({
  selector: 'ks-opening-list',
  imports: [Alert, DecimalPipe, MatButtonModule, OpeningForm],
  templateUrl: './opening-list.html',
  styleUrl: './opening-list.scss',
})
export class OpeningList {
  private readonly api = inject(KsApi);

  readonly openings = input.required<Opening[]>();
  readonly changed = output<void>();

  protected readonly day = germanDay;
  protected readonly editing = signal<Opening | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected basis(o: Opening): string {
    return BASIS[o.basis];
  }

  protected revoke(o: Opening): void {
    this.busy.set(true);
    this.error.set(null);
    this.api.revokeOpening(o.accountId, o.assetId, o.heldAtUtc).subscribe({
      next: () => {
        this.busy.set(false);
        this.changed.emit();
      },
      error: (e: unknown) => {
        this.busy.set(false);
        this.error.set(errorMessage(e));
      },
    });
  }
}
