import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { addDays, daysBetween } from '../scales';
import { Span } from '../span';

const PRESETS = [
  { days: 30, label: '1 M', name: 'Letzter Monat' },
  { days: 182, label: '6 M', name: 'Letzte sechs Monate' },
  { days: 365, label: '1 J', name: 'Letztes Jahr' },
  { days: 4 * 365, label: '4 J', name: 'Letzte vier Jahre' },
  { days: 10 * 365, label: '10 J', name: 'Letzte zehn Jahre' },
];

/** Wahl der Zeitspanne: feste Zeiträume bis heute oder zwei eigene Daten. */
@Component({
  selector: 'ks-span-picker',
  imports: [MatButtonModule, MatButtonToggleModule, MatIconModule],
  templateUrl: './span-picker.html',
  styleUrl: './span-picker.scss',
})
export class SpanPicker {
  readonly start = input.required<string>();
  readonly bounds = input.required<Span>();
  readonly now = input.required<number>();
  readonly span = input.required<Span>();
  /** Gewählter Zeitraum in Tagen, `null` für alles, `undefined` für einen eigenen Ausschnitt. */
  readonly preset = input.required<number | null | undefined>();
  readonly presetChange = output<number | null>();
  readonly spanChange = output<Span>();

  protected readonly open = signal(false);
  protected readonly presets = computed(() => PRESETS.filter((p) => p.days < this.now() - this.bounds().from));
  protected readonly day = (index: number): string => addDays(this.start(), index);

  /** Leere oder halb getippte Daten ändern nichts. */
  protected pick(end: 'from' | 'to', value: string): void {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return;
    const index = daysBetween(this.start(), value);
    if (index < this.bounds().from || index > this.bounds().to) return;
    this.spanChange.emit({ ...this.span(), [end]: index });
  }
}
