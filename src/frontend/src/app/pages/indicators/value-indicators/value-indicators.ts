import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ReturnTable } from '../../../core/api/market-api';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import type { ClassId } from '../../../core/navigation/areas';
import { currentView } from '../../../core/navigation/current-view';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { MonthlyReturns } from '../../bitcoin/monthly-returns/monthly-returns';
import { ActiveSignals } from '../active-signals/active-signals';
import { GlanceCards } from '../glance-cards/glance-cards';
import { SignalVerdicts } from '../signal-verdicts/signal-verdicts';
import { TrackRecord } from '../track-record/track-record';
import { chartsOf } from '../value-charts';
import { valueGlances, viewsOf } from '../value-readings';
import { valueState } from '../value-state';

/** Alle Trend-Indikatoren eines Coins, Aktienmarkts oder Rohstoffs mit dem Zeugnis ihrer Signale. */
@Component({
  selector: 'ks-value-indicators',
  imports: [ActiveSignals, ChartCard, GlanceCards, MatButtonModule, MatIconModule, MonthlyReturns, RouterLink, SignalVerdicts, TimeChart, TrackRecord, ViewTabs],
  templateUrl: './value-indicators.html',
  styleUrl: './value-indicators.scss',
})
export class ValueIndicators {
  readonly kind = input.required<ClassId>();
  readonly id = input.required<string>();
  /** Nur diese Ansicht, ohne Reiter: für Seiten, die eigene haben. */
  readonly only = input<string | null>(null);

  private readonly state = valueState(this.kind, this.id);
  protected readonly view = this.state.view;
  protected readonly failed = this.state.failed;
  protected readonly records = this.state.records;
  protected readonly retry = this.state.retry;
  protected readonly views = computed(() => viewsOf(this.view()?.monthly ?? false));
  protected readonly topics = computed(() => this.views().slice(1));
  private readonly chosen = currentView(() => this.views());
  protected readonly current = computed(() => this.only() ?? this.chosen());
  protected readonly glances = computed(() => valueGlances(this.view()!, this.records()));
  private readonly all = computed(() => chartsOf(this.view()!));
  protected readonly charts = computed(() => this.all().filter((c) => c.view === this.current()).map((c) => ({ ...c, records: this.records().filter((r) => (c.signals as string[]).includes(r.indicator)) })));
  protected readonly returns = computed<ReturnTable>(() => ({ id: this.view()!.id, name: this.view()!.name, provider: '', website: '', months: this.view()!.months }));
}
