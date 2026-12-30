import { Component, computed, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';
import { ReturnTable } from '../../../core/api/market-api';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import type { ClassId } from '../../../core/navigation/areas';
import { ShownPart, currentParts, currentView, partsOf } from '../../../core/navigation/current-view';
import { ViewPart } from '../../../core/navigation/view-part/view-part';
import { ViewTabs } from '../../../core/navigation/view-tabs/view-tabs';
import { ChartCard } from '../../bitcoin/chart-card/chart-card';
import { MonthlyReturns } from '../../bitcoin/monthly-returns/monthly-returns';
import { ChartAnalysis } from '../../market/chart-analysis/chart-analysis';
import { ActiveSignals } from '../active-signals/active-signals';
import { factorCharts } from '../factor-charts';
import { factorRecords, missingNames } from '../factor-readings';
import { GlanceCards } from '../glance-cards/glance-cards';
import { LaterYears } from '../later-years/later-years';
import { SeasonCard } from '../season-card/season-card';
import { SignalVerdicts } from '../signal-verdicts/signal-verdicts';
import { TrackRecord } from '../track-record/track-record';
import { chartsOf } from '../value-charts';
import { valueGlances, viewsOf } from '../value-readings';
import { valueState } from '../value-state';

/** Alle Indikatoren eines Coins, Aktienmarkts oder Rohstoffs mit dem Zeugnis ihrer Signale. Bewertung, Stimmung und Umfeld gibt es nur für Aktien und Rohstoffe. */
@Component({
  selector: 'ks-value-indicators',
  imports: [ActiveSignals, ChartAnalysis, ChartCard, GlanceCards, LaterYears, MatButtonModule, MatIconModule, MonthlyReturns, RouterLink, SeasonCard, SignalVerdicts, TimeChart, TrackRecord, ViewPart, ViewTabs],
  templateUrl: './value-indicators.html',
  styleUrl: './value-indicators.scss',
})
export class ValueIndicators {
  readonly kind = input.required<ClassId>();
  readonly id = input.required<string>();
  /** Nur diese Ansicht, ohne Reiter: für Seiten, die eigene haben. */
  readonly only = input<string | null>(null);

  private readonly state = valueState(this.kind, this.id);
  protected readonly chartKind = computed(() => (this.kind() === 'commodities' ? 'commodities' as const : 'stocks' as const));
  protected readonly view = this.state.view;
  protected readonly failed = this.state.failed;
  protected readonly records = this.state.records;
  protected readonly retry = this.state.retry;
  protected readonly factors = this.state.factors;
  protected readonly facts = computed(() => factorRecords(this.factors()));
  /** Kurssignale und Fachsignale zusammen. */
  protected readonly everything = computed(() => [...this.records(), ...this.facts()]);
  protected readonly active = computed(() => [...(this.view()?.active ?? []), ...(this.factors()?.active ?? [])]);
  protected readonly missing = computed(() => missingNames(this.factors()));
  protected readonly views = computed(() => viewsOf(this.view()?.monthly ?? false, this.kind()));
  protected readonly topics = computed(() => partsOf(this.views()).slice(1));
  protected readonly current = currentView(() => this.views());
  private readonly chosen = currentParts(() => this.views());
  protected readonly parts = computed<ShownPart[]>(() => (this.only() ? [{ id: this.only()!, label: '', framed: false, fixed: true, open: true, target: false }] : this.chosen()));
  protected readonly glances = computed(() => valueGlances(this.view()!, this.everything(), this.factors()));
  /** Die Bewertung über Jahre steht vor den Kennzahlen aus dem Kurs. */
  private readonly all = computed(() => [...factorCharts(this.factors()), ...chartsOf(this.view()!)]);
  /** Schaubilder je Teil der Ansicht. */
  protected readonly charts = computed(() => {
    const all = this.all().map((c) => ({ ...c, records: this.everything().filter((r) => c.signals.includes(r.indicator)) }));
    return new Map(this.parts().map((p) => [p.id, all.filter((c) => c.view === p.id)]));
  });
  protected readonly returns = computed<ReturnTable>(() => ({ id: this.view()!.id, name: this.view()!.name, provider: '', website: '', months: this.view()!.months }));
}
