import { Component, computed, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { InsiderSummary, NumbersState, ResultDates } from '../../../core/api/equities-api';
import { insiderReading, resultsReading } from '../event-readings';

/** Nächste Quartalszahlen und Käufe der Unternehmensführung, beides aus Pflichtmeldungen. */
@Component({
  selector: 'ks-company-events',
  imports: [MatIconModule],
  templateUrl: './company-events.html',
  styleUrl: './company-events.scss',
})
export class CompanyEvents {
  readonly state = input.required<NumbersState>();
  readonly results = input.required<ResultDates | null>();
  readonly insider = input.required<InsiderSummary | null>();
  readonly today = input.required<string>();

  protected readonly dates = computed(() => resultsReading(this.results(), this.today()));
  protected readonly trades = computed(() => (this.insider() ? insiderReading(this.insider()!) : null));
}
