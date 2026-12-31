import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { SavingAgreement, SavingView } from '../../../core/api/finance-api';
import { Dial } from '../../../core/charts/dial/dial';
import { noticeable } from '../budget/budget-view';
import { parseAmount } from '../../wealth/amount';
import { ZONES, agreedText, choicesOf, euros, monthOf, percentOf, positionOf, readingOf, wordOf } from './saving-view';

/** Barometer der Sparrate: von Rot (weit verfehlt) bis Grün (Ziel gehalten). */
@Component({
  selector: 'ks-saving-rate',
  imports: [Dial, FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule, MatIconModule, MatInputModule],
  templateUrl: './saving-rate.html',
  styleUrl: './saving-rate.scss',
})
export class SavingRate {
  readonly view = input.required<SavingView>();
  /** Gewählte Monate, etwa „2026-05“. */
  readonly keys = input.required<string[]>();
  /** In diesen Monaten zur Seite gelegt. */
  readonly saved = input(0);
  readonly busy = input(false);
  readonly agreed = output<SavingAgreement>();

  protected readonly euros = euros;
  protected readonly percentOf = percentOf;
  protected readonly zones = ZONES;
  protected readonly choices = computed(() => choicesOf(this.view().usual));
  /** Was der Nutzer von sich aus regelmäßig zurücklegt. */
  protected readonly found = computed(() => Math.round((this.view().standing ?? []).reduce((s, x) => s + x.kept, 0)));
  protected readonly agreement = computed(() => agreedText(this.view()));

  protected readonly reading = computed(() => {
    const r = readingOf(this.view(), this.keys());
    if (!r) return null;
    const word = r.level && wordOf(r.level, r.running);
    return { ...r, word, position: r.target ? positionOf(r.left, r.target) : 0, ticks: r.agreed ? [{ at: 0, text: '0 %' }, { at: ZONES[2].to, text: percentOf(r.agreed) }, { at: 1, text: percentOf(r.agreed * 1.5) }] : [] };
  });
  /** Was im laufenden Monat noch geht. */
  protected readonly now = computed(() => {
    const now = this.view().now;
    if (!now || !this.reading()?.running) return null;
    return { ...now, perDay: now.room !== null && now.room > 0 ? now.room / now.daysLeft : null, last: +now.until.slice(8), previous: monthOf(new Date(Date.UTC(+now.end.month.slice(0, 4), +now.end.month.slice(5, 7) - 2, 1)).toISOString().slice(0, 10)).split(' ')[0] };
  });
  /** Übrig, aber noch nicht zur Seite gelegt; im laufenden Monat weiß das niemand. */
  protected readonly lying = computed(() => {
    const r = this.reading();
    return r && !r.running && r.left - this.saved() >= noticeable(r.income / r.months) ? r.left - this.saved() : null;
  });

  // Eigene Eingabe; neue Daten setzen sie nie zurück.
  protected readonly editing = signal(false);
  protected readonly unit = signal<'percent' | 'eur'>('percent');
  protected readonly text = signal('');
  protected readonly value = computed(() => {
    const v = parseAmount(this.text());
    return v && v > 0 && (this.unit() === 'eur' || (v >= 1 && v <= 90)) ? v : null;
  });

  protected edit(): void {
    const { percent, eur } = this.view();
    this.unit.set(eur !== null ? 'eur' : 'percent');
    this.text.set((eur ?? percent)?.toLocaleString('de-DE', { useGrouping: false }) ?? '');
    this.editing.set(true);
  }

  protected save(): void {
    if (this.value()) this.agree(this.unit() === 'eur' ? { percent: null, eur: this.value() } : { percent: this.value(), eur: null });
  }

  protected agree(a: SavingAgreement): void {
    if (this.busy()) return;
    this.agreed.emit(a);
    this.editing.set(false);
  }
}
