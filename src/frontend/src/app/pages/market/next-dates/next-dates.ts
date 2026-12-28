import { Component, computed, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatIconModule } from '@angular/material/icon';
import { catchError, map, of } from 'rxjs';
import { MarketApi } from '../../../core/api/market-api';
import { formatDay } from '../../../core/charts/scales';
import { berlinDay, dateRows } from '../date-readings';

/** Feste Termine, die die gewählten Werte bewegen können. Aufgeklappt stehen Bedeutung, spätere Tage und Quelle. */
@Component({ selector: 'ks-next-dates', imports: [MatIconModule], templateUrl: './next-dates.html', styleUrl: './next-dates.scss' })
export class NextDates {
  readonly assets = input.required<string[]>();
  readonly title = input.required<string>();

  private readonly loaded = toSignal(inject(MarketApi).calendar().pipe(map((view) => ({ view, failed: false })), catchError(() => of({ view: null, failed: true }))));
  protected readonly failed = computed(() => this.loaded()?.failed ?? false);
  protected readonly rows = computed(() => dateRows(this.loaded()?.view?.kinds ?? [], this.assets(), berlinDay(new Date())));
  protected readonly ended = computed(() => this.loaded()?.view?.ended.filter((k) => k.assets.some((a) => this.assets().includes(a))).map((k) => k.name).join(', ') ?? '');
  protected readonly asOf = computed(() => { const v = this.loaded()?.view; return v ? formatDay(v.asOf) : ''; });
}
