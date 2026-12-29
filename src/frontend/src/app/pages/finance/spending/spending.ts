import { Component, computed, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { SpendingView } from '../../../core/api/finance-api';
import { BarPeriod, PeriodBars } from '../../../core/charts/period-bars/period-bars';
import { formatDay, formatEur, formatEurShort } from '../../../core/charts/scales';
import { isCovered, windowOf } from '../../wealth/cash-flow/flow-topics';
import { Assignment, CategoryList } from '../category-list/category-list';
import { isWhole, summaryOf, totalOf } from '../spending-view';

const long = new Intl.DateTimeFormat('de-DE', { month: 'long', year: 'numeric', timeZone: 'UTC' });
const short = new Intl.DateTimeFormat('de-DE', { month: 'short', timeZone: 'UTC' });
const dateOf = (key: string) => new Date(`${key}-01T00:00:00Z`);

/** Ausgaben je Monat und Kategorie. */
@Component({ selector: 'ks-spending', imports: [CategoryList, MatButtonModule, MatIconModule, PeriodBars], templateUrl: './spending.html', styleUrl: './spending.scss' })
export class Spending {
  readonly view = input.required<SpendingView>();
  readonly busy = input(false);
  readonly assigned = output<Assignment>();

  protected readonly series = [{ name: 'Ausgaben', color: 'var(--ks-c2)' }];
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  protected readonly ownEnd = signal<string | null>(null);
  protected readonly ownMonth = signal<string | null>(null);

  protected readonly window = computed(() => windowOf(this.view().months.map((m) => ({ key: m.month.slice(0, 7), values: [totalOf(m)] })), this.ownEnd()));
  protected readonly picked = computed(() => this.window().shown.find((p) => p.key === this.ownMonth())?.key ?? null);
  protected readonly bars = computed<BarPeriod[]>(() => this.window().shown.map((p, i) => ({
    ...p, label: short.format(dateOf(p.key)).slice(0, 3), sub: i === 0 || p.key.endsWith('-01') ? `’${p.key.slice(2, 4)}` : ' ', text: `${long.format(dateOf(p.key))}: ${formatEur(p.values[0])} ausgegeben`,
  })));
  protected readonly axis = computed(() => (Math.max(0, ...this.window().shown.map((p) => p.values[0])) >= 1e5 ? formatEurShort : (v: number) => `${v.toLocaleString('de-DE', { maximumFractionDigits: 2 }).replace('-', '−')} €`));

  private readonly chosen = computed(() => {
    const keys = this.picked() ? [this.picked()] : this.window().shown.map((p) => p.key);
    return this.view().months.filter((m) => keys.includes(m.month.slice(0, 7)));
  });
  protected readonly summary = computed(() => summaryOf(this.view(), this.chosen(), formatEur));
  protected readonly figures = computed(() => {
    const [months, s] = [this.chosen(), this.summary()];
    const [first, last] = [months[0], months[months.length - 1]];
    const name = (m: typeof first) => long.format(dateOf(m.month.slice(0, 7)));
    return {
      title: months.length === 1 ? `${name(first)}${isWhole(first, this.view()) || first === this.view().months[0] ? '' : ' (bisher)'}` : `${first.month.slice(0, 4) === last.month.slice(0, 4) ? name(first).split(' ')[0] : name(first)} – ${name(last)}`,
      spent: formatEur(s.spent), average: s.average === null ? null : formatEur(s.average), usual: s.usual === null ? null : formatEur(s.usual), saved: s.saved && formatEur(s.saved.spent),
    };
  });
  /** Was in den gezeigten Monaten fehlt; ohne Hinweis sähe Unbekanntes aus wie nichts. */
  protected readonly gap = computed(() => {
    const { bankSince, knownUntil } = this.view();
    if (bankSince === null) return 'Bisher nur deine Kartenzahlungen. Miete, Lastschriften und Überweisungen fehlen, bis dein Bankkonto verbunden ist.';
    if (!isCovered(this.window().shown[0].key, bankSince)) return `Umsätze deiner Bank kennt die App ab dem ${formatDay(bankSince)}. Davor stehen hier nur Kartenzahlungen.`;
    return this.picked() && this.picked()! >= knownUntil.slice(0, 7) ? `Vollständig bis ${formatDay(knownUntil)}.` : null;
  });

  protected pick(key: string): void {
    this.ownMonth.set(this.picked() === key ? null : key);
  }
}
