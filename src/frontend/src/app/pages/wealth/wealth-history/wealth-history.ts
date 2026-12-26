import { Component, computed, input, linkedSignal } from '@angular/core';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { WealthClass, WealthDay } from '../../../core/api/wealth-api';
import { formatDay, formatEur, formatEurShort } from '../../../core/charts/scales';
import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { WEALTH_CLASSES, daily } from '../wealth-classes';

/** Verlauf des Vermögens, wahlweise für einen Bereich. Die App hält ab dem ersten Öffnen jeden Tag einen Stand fest. */
@Component({
  selector: 'ks-wealth-history',
  imports: [MatButtonToggleModule, TimeChart],
  templateUrl: './wealth-history.html',
  styleUrl: './wealth-history.scss',
})
export class WealthHistory {
  readonly history = input.required<WealthDay[]>();

  protected readonly format = formatEur;
  protected readonly axis = formatEurShort;
  protected readonly choices = computed(() => WEALTH_CLASSES.filter((c) => this.history().some((h) => h.byClass[c.id] !== undefined)));
  /** Fällt der gewählte Bereich weg, gilt wieder alles. */
  protected readonly picked = linkedSignal<WealthDay[], WealthClass | 'all'>({
    source: this.history,
    computation: (_, previous) => (previous && this.choices().some((c) => c.id === previous.value) ? previous.value : 'all'),
  });
  protected readonly since = computed(() => (this.history().length > 0 ? formatDay(this.history()[0].day) : ''));
  protected readonly series = computed(() => (this.history().length > 1 ? daily(this.history(), this.picked()) : null));
  protected readonly lines = computed(() => {
    const picked = this.picked();
    const name = picked === 'all' ? 'Vermögen' : WEALTH_CLASSES.find((c) => c.id === picked)!.label;
    return [{ name, color: 'var(--ks-c1)', values: this.series()?.values ?? [] }];
  });
}
