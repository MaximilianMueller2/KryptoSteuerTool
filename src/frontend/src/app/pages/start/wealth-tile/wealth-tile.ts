import { Component, computed, input } from '@angular/core';
import { WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { changeTone, signedEur, signedPercent } from '../../../core/charts/change';
import { addDays, formatDay, formatEur, formatPercent } from '../../../core/charts/scales';
import { Sparkline } from '../../../core/charts/sparkline/sparkline';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { classInfo, courseOf, isComparable, isLive, periods, valueOf } from '../../wealth/wealth-classes';
import { Tile } from '../tile/tile';

const YEAR = 365;

/** Nettovermögen auf einen Blick: Summe, Gewinn je Zeitraum, Verlauf, darunter Besitz und Schulden getrennt. */
@Component({ selector: 'ks-wealth-tile', imports: [LiveBadge, Sparkline, Tile], templateUrl: './wealth-tile.html', styleUrl: './wealth-tile.scss' })
export class WealthTile {
  readonly view = input.required<WealthView>();
  readonly history = input<WealthHistoryView | null>(null);

  protected readonly eur = formatEur;
  protected readonly live = computed(() => isLive(this.view()));
  /** Ist gar kein Wert bekannt, wäre „0 €“ falsch. */
  protected readonly known = computed(() => this.view().groups.some((g) => valueOf(g) !== null));
  private readonly course = computed(() => (this.history() ? courseOf(this.history()!, 'all', this.view()) : null));
  /** Das letzte Jahr: Wert und gestrichelt das eingezahlte Geld. So ist zu sehen, ob das Vermögen durch Kurse wuchs oder durch Einzahlungen. */
  protected readonly year = computed(() => {
    const c = this.course();
    if (!c) return null;
    const from = Math.max(0, c.values.length - YEAR);
    const days = c.values.map((value, i) => ({ value, paid: c.paid?.[i] ?? null })).slice(from).filter((d): d is { value: number; paid: number | null } => d.value !== null);
    if (days.length < 2) return null;
    return { values: days.map((d) => d.value), paid: days.every((d) => d.paid !== null) ? days.map((d) => d.paid!) : null, from: formatDay(addDays(c.start, from)) };
  });
  protected readonly changes = computed(() => (this.course() && isComparable(this.history()!, this.view()) ? periods(this.course()!) : []).map((c) => ({
    label: c.label, tone: changeTone(c.eur), eur: signedEur(c.eur), percent: c.percent === null ? '' : signedPercent(c.percent),
  })));
  private readonly possessions = computed(() => this.view().groups.filter((g) => g.class !== 'Debt'));
  private readonly ownedEur = computed(() => this.possessions().reduce((s, g) => s + g.valueEur, 0));
  /** Nur mit Schulden nötig; ohne sie ist der Besitz das Vermögen. */
  protected readonly owned = computed(() => (this.debt() ? formatEur(this.ownedEur()) : null));
  /** Schulden stehen für sich, nie als Teil eines gemeinsamen Balkens. */
  protected readonly debt = computed(() => {
    const g = this.view().groups.find((x) => x.class === 'Debt');
    return g ? formatEur(g.valueEur) : null;
  });
  protected readonly parts = computed(() => this.possessions().map((g) => {
    const share = this.ownedEur() <= 0 ? null : (g.valueEur / this.ownedEur()) * 100;
    return { id: g.class, label: classInfo(g.class).label, value: valueOf(g), share, shareText: share === null ? '' : formatPercent(share, share > 0 && share < 10 ? 1 : 0) };
  }));
}
