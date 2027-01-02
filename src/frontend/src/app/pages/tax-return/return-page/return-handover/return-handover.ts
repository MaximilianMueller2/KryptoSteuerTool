import { Component, computed, input, output } from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { ProfileDetail, Receipt, TaxReturnView } from '../../../../core/api/models';
import { ElsterLines, Transfer } from '../elster-lines/elster-lines';
import { IdentityCheck } from '../identity-check/identity-check';
import { ReturnProgress } from '../return-progress/return-progress';
import { TaxNotice } from '../tax-notice/tax-notice';

/** Abgabe: Daten prüfen, Werte nach Mein ELSTER übertragen, Belege bereithalten. Danach: Stand und Steuerbescheid. */
@Component({
  selector: 'ks-return-handover',
  imports: [DatePipe, NgTemplateOutlet, RouterLink, MatButtonModule, MatIconModule, ElsterLines, IdentityCheck, ReturnProgress, TaxNotice],
  templateUrl: './return-handover.html',
  styleUrl: './return-handover.scss',
})
export class ReturnHandover {
  readonly view = input.required<TaxReturnView>();
  readonly person = input<ProfileDetail | null>(null);
  readonly receipts = input<Receipt[]>([]);
  /** Fragen mit Beträgen, zu denen kein Beleg aufgehoben ist. */
  readonly unproven = input<{ id: string; short: string }[]>([]);
  readonly hasCrypto = input(false);
  readonly busy = input(false);
  readonly documents = output<void>();
  /** Die App soll selbst absenden; nur möglich, wenn sie dafür zugelassen ist. */
  readonly sent = output<void>();
  readonly submitted = output<boolean>();
  readonly removed = output<void>();
  readonly restarted = output<void>();
  readonly ask = output<string>();
  readonly transferred = output<Transfer>();
  readonly updated = output<TaxReturnView>();
  readonly receiptsChange = output<Receipt[]>();

  protected readonly kept = computed(() => this.receipts().filter((r) => r.question !== 'notice').length);
}
