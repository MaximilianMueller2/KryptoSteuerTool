import { Component, computed, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { CashFlowView } from '../../../core/api/wealth-api';
import { BarPeriod, PeriodBars } from '../../../core/charts/period-bars/period-bars';
import { formatDay, formatEur, formatEurShort } from '../../../core/charts/scales';
import { FlowTopicId, isCovered, periodsOf, topicsOf, windowOf } from './flow-topics';

const monthName = new Intl.DateTimeFormat('de-DE', { month: 'long', year: 'numeric', timeZone: 'UTC' });
const monthShort = new Intl.DateTimeFormat('de-DE', { month: 'short', timeZone: 'UTC' });
const nameOf = (key: string): string => (key.length === 4 ? key : monthName.format(new Date(`${key}-01T00:00:00Z`)));
/** „Januar – Dezember 2026“: Das Jahr steht nur zweimal da, wenn es zwei sind. */
const rangeOf = (first: string, last: string): string => `${first.length > 4 && first.slice(0, 4) === last.slice(0, 4) ? nameOf(first).split(' ')[0] : nameOf(first)} – ${nameOf(last)}`;

/** Geldfluss je Monat oder Jahr: Einnahmen und Ausgaben, Erträge, Einzahlungen, Kosten. Reine Anzeige. */
@Component({
  selector: 'ks-cash-flow',
  imports: [RouterLink, MatButtonModule, MatButtonToggleModule, MatIconModule, PeriodBars],
  templateUrl: './cash-flow.html',
  styleUrl: './cash-flow.scss',
})
export class CashFlow {
  readonly flow = input.required<CashFlowView>();

  protected readonly topics = computed(() => topicsOf(this.flow().months));
  // Eigene Wahl; neue Daten setzen sie nie zurück.
  protected readonly ownTopic = signal<FlowTopicId | null>(null);
  protected readonly ownBy = signal<'month' | 'year'>('month');
  protected readonly ownEnd = signal<string | null>(null);
  protected readonly ownPeriod = signal<string | null>(null);

  protected readonly topic = computed(() => this.topics().find((t) => t.id === this.ownTopic()) ?? this.topics()[0]);
  protected readonly years = computed(() => new Set(this.flow().months.map((m) => m.month.slice(0, 4))).size > 1);
  private readonly all = computed(() => periodsOf(this.flow().months, this.topic(), this.ownBy()));
  protected readonly window = computed(() => windowOf(this.all(), this.ownEnd()));
  protected readonly picked = computed(() => this.window().shown.find((p) => p.key === this.ownPeriod())?.key ?? null);

  protected readonly axis = computed(() => (Math.max(0, ...this.window().shown.flatMap((p) => p.values.map(Math.abs))) >= 1e5 ? formatEurShort : (v: number) => `${v.toLocaleString('de-DE', { maximumFractionDigits: 2 }).replace('-', '−')} €`));
  protected readonly bars = computed<BarPeriod[]>(() => this.window().shown.map((p, i) => ({
    ...p, label: p.key.length === 4 ? p.key : monthShort.format(new Date(`${p.key}-01T00:00:00Z`)).slice(0, 3),
    sub: p.key.length === 4 ? undefined : i === 0 || p.key.endsWith('-01') ? `’${p.key.slice(2, 4)}` : ' ',
    text: `${nameOf(p.key)}: ${this.topic().series.map((s, k) => `${s.name} ${formatEur(Math.abs(p.values[k]))}`).join(', ')}`,
  })));

  /** Zahlen zum gewählten Zeitraum, sonst zu allem im Bild. */
  protected readonly figures = computed(() => {
    const { shown } = this.window();
    const periods = this.picked() === null ? shown : shown.filter((p) => p.key === this.picked());
    const sums = this.topic().series.map((_, i) => periods.reduce((s, p) => s + p.values[i], 0));
    const total = sums.reduce((s, v) => s + v, 0);
    // Ohne alle Einnahmen wäre „übrig“ falsch.
    const whole = this.topic().id !== 'budget' || periods.every((p) => isCovered(p.key, this.flow().bankSince));
    const first = shown[0].key, last = shown[shown.length - 1].key;
    return {
      title: this.picked() !== null || first === last ? nameOf(this.picked() ?? first) : rangeOf(first, last),
      parts: this.topic().series.map((s, i) => ({ ...s, text: this.show(s.out ? -sums[i] : sums[i]) })),
      total: whole && this.topic().series.length > 1 ? { word: this.topic().sum, text: `${total > 0 && this.topic().series.some((s) => s.out) ? '+' : ''}${this.show(total)}` } : null,
      average: whole && periods.length > 1 ? `${this.show(total / periods.length)} im ${this.ownBy() === 'year' ? 'Jahr' : 'Monat'}` : null,
    };
  });
  protected readonly table = computed(() => [...this.window().shown].reverse().map((p) => ({ name: nameOf(p.key), values: this.topic().series.map((s, i) => this.show(s.out ? -p.values[i] : p.values[i])) })));

  /** Was bei Einnahmen und Ausgaben fehlt; ohne Hinweis sähe Unbekanntes aus wie nichts. */
  protected readonly gap = computed(() => {
    if (this.topic().id !== 'budget') return null;
    const { bankSince, hasCards } = this.flow();
    if (bankSince === null) return { text: 'Bisher nur Kartenzahlungen aus deinem Export von Trade Republic. Einnahmen und alle übrigen Ausgaben kennt die App erst, wenn dein Bankkonto verbunden ist.', connect: true };
    return !isCovered(this.window().shown[0].key, bankSince) ? { text: `Umsätze deiner Bank kennt die App ab dem ${formatDay(bankSince)}.${hasCards ? ' Davor zählen nur Kartenzahlungen bei Trade Republic.' : ''}`, connect: false } : null;
  });

  protected pick(key: string): void {
    this.ownPeriod.set(this.picked() === key ? null : key);
  }

  protected by(value: 'month' | 'year'): void {
    this.ownBy.set(value);
    this.ownEnd.set(null);
    this.ownPeriod.set(null);
  }

  private show(v: number): string {
    return formatEur(Math.abs(v) < 0.005 ? 0 : v);
  }
}
