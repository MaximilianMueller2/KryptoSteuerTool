import { Component, computed, inject, input, output } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { KsApi, errorMessage } from '../../../core/api/ks-api';
import { FilingListItem } from '../../../core/api/models';
import { reportName } from '../../filing/report-name';

/** Gespeicherter Krypto-Report mit Kennzahlen, Unterlagen und Löschen. */
@Component({
  selector: 'ks-filing-card',
  imports: [DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatIconModule],
  templateUrl: './filing-card.html',
  styleUrl: './filing-card.scss',
})
export class FilingCard {
  private readonly api = inject(KsApi);

  readonly filing = input.required<FilingListItem>();
  readonly removed = output<void>();
  readonly failed = output<string>();

  protected readonly name = computed(() => reportName(this.filing()));
  protected readonly zipUrl = computed(() => this.api.filingReportUrl(this.filing().id, 'zip'));

  protected remove(): void {
    if (!confirm(`„${this.name()}“ löschen? Deine importierten Daten bleiben erhalten.`)) return;
    this.api.deleteFiling(this.filing().id).subscribe({ next: () => this.removed.emit(), error: (e: unknown) => this.failed.emit(errorMessage(e)) });
  }
}
