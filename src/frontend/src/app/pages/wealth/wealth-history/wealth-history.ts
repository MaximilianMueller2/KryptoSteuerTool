import { Component, computed, input, linkedSignal, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { WealthClass, WealthHistoryView, WealthView } from '../../../core/api/wealth-api';
import { addDays, formatDay, formatEur, formatEurShort, formatPercent } from '../../../core/charts/scales';
import { Span } from '../../../core/charts/span';
import { ChartArea, ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { WEALTH_CLASSES, changeIn, classInfo, courseOf, returnIn } from '../wealth-classes';

/** Verlauf des Vermögens seit der ersten Buchung: Wert, eingezahltes Geld und der Gewinn im gewählten Zeitraum. */
@Component({
  selector: 'ks-wealth-history',
  imports: [MatButtonModule, MatButtonToggleModule, MatProgressBarModule, TimeChart],
  templateUrl: './wealth-history.html',
  styleUrl: './wealth-history.scss',
})
export class WealthHistory {
  readonly view = input.required<WealthView>();
  readonly history = input.required<WealthHistoryView | null>();
  readonly state = input.required<'loading' | 'ready' | 'failed'>();
  readonly retry = output<void>();

  protected readonly format = formatEur;
  /** Erst ab 100.000 € abgekürzt, sonst stünden „5.000 €“ und „10 Tsd. €“ auf derselben Achse. */
  protected readonly axis = computed(() => (Math.max(0, ...(this.course()?.values ?? []).map((v) => Math.abs(v ?? 0))) >= 1e5 ? formatEurShort : (v: number) => `${Math.round(v).toLocaleString('de-DE')} €`));
  protected readonly choices = computed(() => WEALTH_CLASSES.filter((c) => this.history()?.classes.some((h) => h.class === c.id)));
  /** Fällt der gewählte Bereich weg, gilt wieder alles. */
  protected readonly picked = linkedSignal<WealthHistoryView | null, WealthClass | 'all'>({
    source: this.history,
    computation: (_, previous) => (previous && this.choices().some((c) => c.id === previous.value) ? previous.value : 'all'),
  });
  /** Gezeigter Ausschnitt des Schaubilds. */
  protected readonly span = signal<Span | null>(null);

  protected readonly course = computed(() => {
    const course = this.history() ? courseOf(this.history()!, this.picked(), this.view()) : null;
    return course && course.values.length > 1 ? course : null;
  });

  protected readonly securities = computed(() => this.history()!.classes.some((c) => c.class === 'Securities' && c.gain));
  /** Bereiche ohne Buchungen, die erst später dazukommen, erklären einen Sprung in der Linie. */
  protected readonly later = computed(() => {
    const h = this.history();
    return (h?.classes ?? []).filter((c) => c.values[0] === null && (this.picked() === 'all' || this.picked() === c.class)).map((c) => {
      const from = c.values.findIndex((v) => v !== null);
      return `${classInfo(c.class).label} ab ${from === c.values.length - 1 ? 'heute' : `dem ${formatDay(addDays(h!.start, from))}`}`;
    });
  });

  protected readonly result = computed(() => {
    const course = this.course();
    if (!course) return null;
    const last = course.values.length - 1;
    const from = Math.min(this.span()?.from ?? 0, last - 1);
    const to = Math.min(this.span()?.to ?? last, last);
    const change = changeIn(course, from <= 0 ? null : from, to);
    const main = change.gain ?? change.value;
    const rate = returnIn(course, from <= 0 ? null : from, to);
    const percent = (v: number) => `${v < 0 ? '−' : '+'}${formatPercent(Math.abs(v))}`;
    const signed = (v: number) => `${v < 0 ? '−' : '+'}${formatEur(Math.abs(v))}`;
    return {
      up: main >= 0,
      // Über mehrere Jahre passt die Rendite des ganzen Zeitraums nicht zu Gewinn und Einzahlung daneben, weil spätes Geld kaum zählt; sie steht deshalb erklärt im Aufklapper.
      rate: rate && (rate.yearly === null ? `Rendite ${percent(rate.percent)}` : `Rendite im Schnitt ${percent(rate.yearly)} im Jahr`),
      whole: rate && rate.yearly !== null ? percent(rate.percent) : null,
      text: signed(main),
      word: change.gain === null ? 'Veränderung' : main < 0 ? 'Verlust' : 'Gewinn',
      paid: change.gain === null || Math.abs(change.paid) < 0.5 ? null : `${formatEur(Math.abs(change.paid))} ${change.paid < 0 ? 'ausgezahlt' : 'eingezahlt'}`,
      from: formatDay(addDays(course.start, Math.max(0, from))),
      to: to === last ? 'heute' : formatDay(addDays(course.start, to)),
    };
  });

  protected readonly lines = computed<ChartLine[]>(() => {
    const course = this.course();
    if (!course) return [];
    const value = { name: 'Wert', color: 'var(--ks-c1)', values: course.values, width: 2.5 };
    return course.paid ? [value, { name: 'Eingezahlt', color: 'var(--mat-sys-on-surface-variant)', values: course.paid, width: 1.5 }] : [value];
  });
  /** Die Fläche zwischen Wert und eingezahltem Geld ist der Gewinn. */
  protected readonly areas = computed<ChartArea[]>(() => {
    const course = this.course();
    return course?.paid ? [{ name: 'Gewinn oder Verlust', color: 'color-mix(in srgb, var(--ks-c1) 40%, transparent)', lower: course.paid, upper: course.values }] : [];
  });
  protected readonly note = computed(() => {
    const paid = this.course()?.paid;
    return paid ? (i: number) => {
      const change = changeIn(this.course()!, null, i);
      return `${change.gain! < 0 ? 'Verlust' : 'Gewinn'} bis dahin: ${formatEur(Math.abs(change.gain!))}`;
    } : null;
  });
}
