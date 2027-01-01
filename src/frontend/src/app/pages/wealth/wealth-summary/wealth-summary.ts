import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { changeTone, signedEur, signedPercent } from '../../../core/charts/change';
import { formatEur, formatPercent } from '../../../core/charts/scales';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { classInfo, courseOf, isComparable, isKnown, isLive, periods, valueOf } from '../wealth-classes';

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
  protected readonly known = computed(() => isKnown(this.view()));
  protected readonly changes = computed(() => {
    const history = this.history();
    return (history && isComparable(history, this.view()) ? periods(courseOf(history, 'all', this.view())) : []).map((c) => ({
      label: c.label, tone: changeTone(c.eur), text: signedEur(c.eur), percent: c.percent === null ? '' : signedPercent(c.percent),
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
