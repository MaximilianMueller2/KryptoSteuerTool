import { Component, computed, input, model } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { ChartKind, ChartPattern, ChartStudy, ChartView } from '../../../core/api/chart-api';
import { formatDay } from '../../../core/charts/scales';
import { PATTERNS, STUDIED, VERDICTS, hitRate, lastClosed, studyRow, trendReading, zoneRecord } from '../chart-readings';
import { PatternList } from '../pattern-list/pattern-list';
import { TurnSigns } from '../turn-signs/turn-signs';

/** Kerzensignale so vieler letzter Kerzen stehen in der Liste. */
const RECENT = 10;

/** Alles hinter dem Überblick: Anzeichen für Boden und Top, jedes Muster, Kerzensignale und die Rückrechnung. */
@Component({
  selector: 'ks-chart-details',
  imports: [MatIconModule, PatternList, TurnSigns],
  templateUrl: './chart-details.html',
  styleUrl: './chart-details.scss',
})
export class ChartDetails {
  readonly view = input.required<ChartView>();
  readonly study = input.required<ChartStudy | null>();
  readonly kind = input<ChartKind>('coins');
  readonly selected = model<ChartPattern | null>(null);

  protected readonly trend = computed(() => trendReading(this.view().trend, this.view().unit));
  /** Jüngste noch gültige Zone je Seite. */
  protected readonly bottomZone = computed(() => this.zone(false));
  protected readonly topZone = computed(() => this.zone(true));
  protected readonly bottomRecord = computed(() => zoneRecord(this.study(), this.view().timeframe, false));
  protected readonly topRecord = computed(() => zoneRecord(this.study(), this.view().timeframe, true));

  protected readonly signals = computed(() => {
    const v = this.view();
    const last = lastClosed(v);
    return v.signals.filter((s) => last - s.at < RECENT).reverse().map((s) => {
      const record = studyRow(this.study(), v.timeframe, s.id, s.up);
      const ago = last - s.at;
      return { name: PATTERNS[s.id].name, about: PATTERNS[s.id].about, up: s.up, when: ago === 0 ? 'letzte Kerze' : ago === 1 ? 'vor 1 Kerze' : `vor ${ago} Kerzen`, rate: hitRate(record), verdict: record ? VERDICTS[record.verdict].name : '' };
    });
  });

  /** Alle Muster dieser Zeitebene, beste zuerst. */
  protected readonly records = computed(() => (this.study()?.rows ?? []).filter((r) => r.timeframe === this.view().timeframe && r.cases >= 30)
    .map((r) => ({
      id: `${r.id}-${r.up}`, name: PATTERNS[r.id].name, up: r.up, cases: r.cases, edge: r.right / r.cases - r.usual, rate: hitRate(r), verdict: VERDICTS[r.verdict].name,
      result: `${r.average >= 0 ? '+' : '−'}${Math.abs(Math.round(r.average * 100))}\u00a0€`,
    })).sort((a, b) => b.edge - a.edge));
  /** Auch wenn kein Muster oft genug vorkam, steht hier, warum es keine Trefferquoten gibt. */
  protected readonly thin = computed(() => !!this.study() && this.records().length === 0);
  protected readonly studied = computed(() => (this.study() ? STUDIED[this.kind()](this.study()!.coins.length) : ''));
  protected readonly studyUntil = computed(() => (this.study() ? formatDay(this.study()!.until) : ''));

  private zone(isTop: boolean) {
    const v = this.view();
    return [...v.zones].reverse().find((z) => z.isTop === isTop && z.broken === null && lastClosed(v) - z.to <= 30) ?? null;
  }
}
