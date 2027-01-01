import { Component, computed, input, output } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { CoverKind, ProtectionView } from '../../../core/api/finance-api';
import { euros } from '../budget/budget-view';
import { coverRow } from './protection-view';

export interface CoverAnswer { kind: CoverKind; has: boolean | null }

/** Versicherungen: was bezahlt wird und was unbekannt ist. Ohne Urteil, wer welche braucht. */
@Component({ selector: 'ks-protection', imports: [MatIconModule], templateUrl: './protection.html', styleUrl: './protection.scss' })
export class Protection {
  readonly view = input.required<ProtectionView>();
  readonly busy = input(false);
  readonly answered = output<CoverAnswer>();

  protected readonly euros = euros;
  protected readonly rows = computed(() => this.view().covers.map(coverRow));
  protected readonly smallSum = computed(() => this.view().small.reduce((s, c) => s + c.perYear, 0));
}
