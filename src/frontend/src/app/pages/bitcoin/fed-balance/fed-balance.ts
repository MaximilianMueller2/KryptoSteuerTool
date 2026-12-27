import { Component, computed, input, signal } from '@angular/core';
import { BitcoinView } from '../../../core/api/bitcoin-api';
import { formatMonth, formatNumber, formatUsdShort } from '../../../core/charts/scales';
import { Choice, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { align, indexOf, lastIndex } from '../bitcoin-readings';
import { ChartCard } from '../chart-card/chart-card';
import { BalanceMove, balancePhases } from '../fed-readings';

const MOVES: Record<BalanceMove, { name: string; color: string; now: string }> = {
  grow: { name: 'Bilanz wächst (QE)', color: 'var(--ks-high)', now: 'Die US-Notenbank vergrößert ihre Bilanz, sie bringt Geld in den Markt' },
  hold: { name: 'Bilanz gleich', color: 'var(--mat-sys-outline)', now: 'Die US-Notenbank hält ihre Bilanz etwa gleich groß' },
  shrink: { name: 'Bilanz schrumpft (QT)', color: 'var(--ks-low)', now: 'Die US-Notenbank verkleinert ihre Bilanz, sie zieht Geld ab' },
};

/** Bitcoin in den Phasen, in denen die US-Notenbank Anleihen kauft, hält oder abgibt. */
@Component({
  selector: 'ks-fed-balance',
  imports: [ChartCard, TimeChart],
  templateUrl: './fed-balance.html',
  styleUrl: './fed-balance.scss',
})
export class FedBalance {
  readonly view = input.required<BitcoinView>();

  protected readonly axis = formatUsdShort;
  protected readonly days = 12 * 365;
  protected readonly choice = signal<Choice | null>(null);
  protected readonly source = computed(() => this.view().sources.find((s) => s.id === 'fed-balance'));
  private readonly phases = computed(() => balancePhases(this.view()));

  protected readonly bands = computed(() => this.phases().map((p) => ({
    name: MOVES[p.move].name, color: MOVES[p.move].color, from: Math.max(0, indexOf(this.view(), p.from)), to: p.running ? lastIndex(this.view()) : indexOf(this.view(), p.to),
  })));
  protected readonly price = computed(() => [{ name: 'Bitcoin', color: 'var(--ks-price)', values: this.view().closes }]);
  protected readonly balance = computed(() => [{ name: 'Bilanzsumme', color: 'var(--ks-c1)', values: align(this.view(), this.view().fedBalance, true).map((v) => (v === null ? null : v * 1e6)) }]);

  /** Neueste Phase zuerst. */
  protected readonly rows = computed(() => [...this.phases()].reverse().map((p) => ({
    ...p, ...MOVES[p.move], span: `${formatMonth(p.from)} bis ${p.running ? 'heute' : formatMonth(p.to)}`,
    text: p.change === null ? '–' : `${p.change < 0 ? '−' : '+'}${formatNumber(Math.abs(p.change))} %`,
  })));
  protected readonly reading = computed(() => {
    const now = this.rows()[0];
    return now ? `${now.now}, seit ${formatMonth(now.from)}. Bitcoin seitdem: ${now.text}.` : '';
  });
}
