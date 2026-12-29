import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { BalanceView, MoneyKind } from '../../../core/api/finance-api';
import { euros } from '../budget/budget-view';

export const KINDS: Record<MoneyKind, { label: string; color: string }> = {
  Cash: { label: 'Geld auf Konten', color: 'var(--ks-c3)' }, Bonds: { label: 'Anleihen', color: 'var(--ks-c4)' }, Stocks: { label: 'Aktien und Fonds', color: 'var(--ks-c1)' }, Gold: { label: 'Gold und Edelmetalle', color: 'var(--ks-c5)' },
  Crypto: { label: 'Krypto', color: 'var(--ks-c2)' },
};

/** Vermögensbilanz: was da ist, was geschuldet wird und was davon wirklich dir gehört. */
@Component({ selector: 'ks-balance-sheet', imports: [MatIconModule, RouterLink], templateUrl: './balance-sheet.html', styleUrl: './balance-sheet.scss' })
export class BalanceSheet {
  readonly view = input.required<BalanceView>();
  protected readonly euros = euros;

  /** Beide Balken im selben Maßstab. */
  protected readonly sides = computed(() => {
    const v = this.view();
    const own = [
      { id: 'cash', label: 'Sofort verfügbar', note: 'Geld auf Konten und Geldmarktfonds', value: v.cash, color: 'var(--ks-c3)' }, { id: 'invested', label: 'Angelegt', note: 'in wenigen Tagen verkäuflich, der Wert schwankt', value: v.invested, color: 'var(--ks-c1)' },
      { id: 'tied', label: 'Gebunden', note: 'Immobilien und sonstiger Besitz', value: v.tied, color: 'var(--ks-c4)' },
    ].filter((x) => x.value >= 0.5);
    const whole = Math.max(v.cash + v.invested + v.tied, v.debts, 1);
    return { own: own.map((x) => ({ ...x, width: (x.value / whole) * 100 })), debts: (v.debts / whole) * 100 };
  });
  protected readonly kinds = computed(() => {
    const v = this.view();
    const all = v.cash + v.invested;
    return v.kinds.map((k) => ({ ...KINDS[k.kind], value: k.value, percent: Math.round((k.value / all) * 100) }));
  });
}
