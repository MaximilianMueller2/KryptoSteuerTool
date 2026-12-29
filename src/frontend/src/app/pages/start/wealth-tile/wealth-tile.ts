import { Component, computed, input } from '@angular/core';
import { WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { formatEur, formatPercent } from '../../../core/charts/scales';
import { Sparkline } from '../../../core/charts/sparkline/sparkline';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { classInfo, courseOf, isComparable, isLive, periods, valueOf } from '../../wealth/wealth-classes';
import { Tile } from '../tile/tile';

/** Feste Farbe je Bereich, damit sie sich mit dem Bestand nicht ändert. */
const COLORS: Record<string, string> = { Crypto: 'var(--ks-c1)', Securities: 'var(--ks-c2)', Cash: 'var(--ks-c3)', RealEstate: 'var(--ks-c4)', Metals: 'var(--ks-c5)' };
const YEAR = 365;

/** Vermögen auf einen Blick: Summe, Gewinn je Zeitraum, Verlauf und Aufteilung. */
@Component({ selector: 'ks-wealth-tile', imports: [LiveBadge, Sparkline, Tile], templateUrl: './wealth-tile.html', styleUrl: './wealth-tile.scss' })
export class WealthTile {
  readonly view = input.required<WealthView>();
  readonly history = input<WealthHistoryView | null>(null);

  protected readonly eur = formatEur;
  protected readonly live = computed(() => isLive(this.view()));
  /** Ist gar kein Wert bekannt, wäre „0 €“ falsch. */
  protected readonly known = computed(() => this.view().groups.some((g) => valueOf(g) !== null));
  private readonly course = computed(() => (this.history() ? courseOf(this.history()!, 'all', this.view()) : null));
  protected readonly year = computed(() => (this.course()?.values ?? []).slice(-YEAR).filter((v): v is number => v !== null));
  protected readonly changes = computed(() => (this.course() && isComparable(this.history()!, this.view()) ? periods(this.course()!) : []).map((c) => ({
    label: c.label, up: c.eur >= 0, eur: `${c.eur >= 0 ? '+' : '−'}${formatEur(Math.abs(c.eur))}`, percent: c.percent === null ? '' : `${c.percent >= 0 ? '+' : '−'}${formatPercent(Math.abs(c.percent))}`,
  })));
  /** Schulden sind kein Teil des Besitzes und stehen ohne Anteil daneben. */
  protected readonly parts = computed(() => {
    const groups = this.view().groups;
    const owned = groups.filter((g) => g.class !== 'Debt').reduce((s, g) => s + g.valueEur, 0);
    return groups.map((g) => {
      const share = g.class === 'Debt' || owned <= 0 ? null : (g.valueEur / owned) * 100;
      return { id: g.class, label: classInfo(g.class).label, value: valueOf(g), share, shareText: share === null ? '' : formatPercent(share, share > 0 && share < 10 ? 1 : 0), color: COLORS[g.class] ?? 'var(--mat-sys-outline)' };
    });
  });
}
