import { Component, computed, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { GrowthView } from '../../../core/api/finance-api';
import { formatEurShort } from '../../../core/charts/scales';
import { ChartArea, ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { parseAmount } from '../../wealth/amount';
import { euros, monthOf } from '../budget/budget-view';
import { daily } from '../planning/planning-view';
import { about, chanceText, lossChance, valueAfter } from './growth-view';

const YEARS = [5, 10, 20, 30];
/** Steht da, wenn nichts bekannt ist, und heißt dann auch „Beispiel“. */
const EXAMPLE = 100;

/** Was aus regelmäßigem Anlegen werden kann, gemessen an der langen Geschichte weltweiter Aktien. Gerechnet wird beim Tippen, gespeichert nichts. */
@Component({ selector: 'ks-growth', imports: [FormsModule, MatFormFieldModule, MatIconModule, MatInputModule, TimeChart], templateUrl: './growth.html', styleUrl: './growth.scss' })
export class Growth {
  readonly view = input.required<GrowthView>();
  /** Laut Bankumsätzen regelmäßig angelegt; gilt, wenn keine Käufe bekannt sind. */
  readonly saving = input(0);

  protected readonly monthOf = monthOf;
  protected readonly euros = euros;
  protected readonly axis = formatEurShort;
  protected readonly choices = YEARS;

  // Eigene Eingaben; neue Daten setzen sie nie zurück.
  protected readonly ownStart = signal<string | null>(null);
  protected readonly ownMonthly = signal<string | null>(null);
  protected readonly years = signal(20);

  protected readonly start = computed(() => this.ownStart() ?? plain(this.view().securities));
  protected readonly monthly = computed(() => this.ownMonthly() ?? plain(this.view().invested ?? (this.saving() || EXAMPLE)));
  protected readonly example = computed(() => this.ownMonthly() === null && this.view().invested === null && !this.saving());
  private readonly amounts = computed(() => ({ start: amountOf(this.start()), monthly: amountOf(this.monthly()) }));
  protected readonly bad = computed(() => this.amounts().start === null || this.amounts().monthly === null);

  protected readonly result = computed(() => {
    const [{ start, monthly }, run, months] = [this.amounts(), this.view().run, this.years() * 12];
    if (start === null || monthly === null || start + monthly === 0) return null;
    const of = (luck: -1 | 0 | 1) => valueAfter(run, start, monthly, months, luck);
    return {
      low: euros(about(of(-1))), usual: euros(about(of(0))), high: euros(about(of(1))), paid: euros(start + monthly * months), loss: chanceText(lossChance(run, months)),
      today: run.inflation === null ? null : euros(about(of(0) / (1 + run.inflation / 100) ** this.years())),
    };
  });

  private readonly path = computed(() => {
    const [{ start, monthly }, run, now] = [this.amounts(), this.view().run, new Date()];
    if (start === null || monthly === null) return null;
    const first = now.toISOString().slice(0, 10);
    const months = Array.from({ length: this.years() * 12 }, (_, i) => ({
      day: new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth() + i + 2, 0)).toISOString().slice(0, 10), due: start + monthly * (i + 1),
      expected: valueAfter(run, start, monthly, i + 1, 0), low: valueAfter(run, start, monthly, i + 1, -1), high: valueAfter(run, start, monthly, i + 1, 1),
    }));
    return { today: first, cash: start, months, checks: null };
  });
  protected readonly from = computed(() => this.path()?.today ?? '');
  protected readonly lines = computed<ChartLine[]>(() => {
    const p = this.path();
    return p ? [{ name: 'Üblicher Verlauf', color: 'var(--ks-c1)', values: daily(p, p.months, (m) => m.expected) }, { name: 'Ohne Gewinn', color: 'var(--ks-c2)', values: daily(p, p.months, (m) => m.due) }] : [];
  });
  protected readonly areas = computed<ChartArea[]>(() => {
    const p = this.path();
    return p ? [{ name: 'In 8 von 10 Fällen', color: 'var(--ks-c1)', lower: daily(p, p.months, (m) => m.low), upper: daily(p, p.months, (m) => m.high) }] : [];
  });

  protected percent(v: number, digits = 0): string {
    return `${v.toLocaleString('de-DE', { minimumFractionDigits: digits, maximumFractionDigits: digits })} %`;
  }
}

const plain = (v: number | null): string => Math.round(v ?? 0).toLocaleString('de-DE');
/** Leer heißt nichts, also 0; Unlesbares bleibt `null`. */
const amountOf = (text: string): number | null => (/^[\s0]*$/.test(text) ? 0 : parseAmount(text));
