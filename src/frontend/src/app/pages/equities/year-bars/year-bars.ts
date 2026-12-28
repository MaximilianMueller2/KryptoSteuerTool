import { Component, computed, input } from '@angular/core';
import { CompanyNumbers } from '../../../core/api/equities-api';
import { yearSeries } from '../equity-readings';

/** Umsatz, Gewinn und freier Geldzufluss je Geschäftsjahr, jedes mit eigener Skala. */
@Component({
  selector: 'ks-year-bars',
  templateUrl: './year-bars.html',
  styleUrl: './year-bars.scss',
})
export class YearBars {
  readonly numbers = input.required<CompanyNumbers>();
  protected readonly series = computed(() => yearSeries(this.numbers()));
  protected readonly labels = computed(() => this.series().reduce<string[]>((all, s) => (s.bars.length > all.length ? s.bars.map((b) => b.label) : all), []));
  protected readonly value = (title: string, label: string) => this.series().find((s) => s.title === title)?.bars.find((b) => b.label === label)?.value ?? 'nicht gemeldet';
}
