import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { formatEur, formatPercent } from '../../../core/charts/scales';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { classInfo, courseOf, isComparable, isLive, periods, valueOf } from '../wealth-classes';

/** Gesamtwert, Veränderung und Aufteilung nach Bereichen. */
@Component({
  selector: 'ks-wealth-summary',
  imports: [LiveBadge, MatIconModule, RouterLink],
  templateUrl: './wealth-summary.html',
  styleUrl: './wealth-summary.scss',
})
export class WealthSummary {
  readonly view = input.required<WealthView>();
  readonly history = input<WealthHistoryView | null>(null);

  protected readonly eur = formatEur;
  protected readonly live = computed(() => isLive(this.view()));
  /** Ist gar kein Wert bekannt, wäre „0 €“ falsch. */
  protected readonly known = computed(() => this.view().groups.some((g) => valueOf(g) !== null));
  protected readonly changes = computed(() => {
    const history = this.history();
    return (history && isComparable(history, this.view()) ? periods(courseOf(history, 'all', this.view())) : []).map((c) => ({
      label: c.label, up: c.eur >= 0, text: `${c.eur >= 0 ? '+' : '−'}${formatEur(Math.abs(c.eur))}`,
      percent: c.percent === null ? '' : `(${c.percent >= 0 ? '+' : '−'}${formatPercent(Math.abs(c.percent))})`,
    }));
  });
  protected readonly withoutValue = computed(() => this.view().groups.flatMap((g) => g.withoutValue));

  /** Anteile am Besitz; Schulden stehen daneben, ohne Anteil. */
  protected readonly rows = computed(() => {
    const groups = this.view().groups;
    const owned = groups.filter((g) => g.class !== 'Debt').reduce((s, g) => s + g.valueEur, 0);
    return groups.map((g) => {
      const share = g.class === 'Debt' || owned <= 0 ? null : (g.valueEur / owned) * 100;
      return { ...classInfo(g.class), value: valueOf(g), share, shareText: share === null ? '' : formatPercent(share, share > 0 && share < 10 ? 1 : 0) };
    });
  });
}
