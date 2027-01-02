import { Component, DestroyRef, OnInit, computed, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MarketApi, ReturnTable } from '../../../core/api/market-api';
import { formatNumber } from '../../../core/charts/scales';
import { signOf } from '../../../core/german';
import { MonthStat, YearFilter, monthStats, yearRows, yearStats } from '../returns';
import { ChartCard } from '../chart-card/chart-card';

/** So viele Jahre stehen zuerst da; Durchschnitt und Anteil im Plus zählen immer alle. */
const YEARS = 8;
const RETRY_MS = 5000;
/** So oft wird nachgefragt, während der Server fehlende Reihen lädt. */
const RETRIES = 24;
const MONTHS = ['Jan', 'Feb', 'Mär', 'Apr', 'Mai', 'Jun', 'Jul', 'Aug', 'Sep', 'Okt', 'Nov', 'Dez'];
const LONG = ['Januar', 'Februar', 'März', 'April', 'Mai', 'Juni', 'Juli', 'August', 'September', 'Oktober', 'November', 'Dezember'];

const signed = (v: number): string => `${signOf(v * 100)}${formatNumber(Math.abs(v) * 100, Math.abs(v) < 1 ? 1 : 0)}`;

/** Monatsrenditen als Tabelle: Jahre in Zeilen, Monate in Spalten, wahlweise nur bestimmte Jahre des US-Wahlzyklus. */
@Component({
  selector: 'ks-monthly-returns',
  imports: [ChartCard, MatButtonModule, MatButtonToggleModule],
  templateUrl: './monthly-returns.html',
  styleUrl: './monthly-returns.scss',
})
export class MonthlyReturns implements OnInit {
  private readonly api = inject(MarketApi);
  private readonly destroyRef = inject(DestroyRef);

  /** Tabelle eines einzelnen Werts; ohne sie lädt die Karte ihre eigenen und lässt wählen. */
  readonly table = input<ReturnTable | null>(null);

  protected readonly months = MONTHS;
  protected readonly filters: { id: YearFilter; name: string }[] = [
    { id: 'all', name: 'Alle Jahre' }, { id: 'midterm', name: 'Jahre mit US-Kongresswahl (2026, 2022, …)' }, { id: 'preElection', name: 'Jahre vor der US-Präsidentenwahl (2027, 2023, …)' },
    { id: 'election', name: 'Jahre mit US-Präsidentenwahl (2028, 2024, …)' }, { id: 'postElection', name: 'Jahre nach der US-Präsidentenwahl (2025, 2021, …)' },
  ];
  protected readonly tables = signal<ReturnTable[]>([]);
  protected readonly loading = signal(true);
  protected readonly chosen = signal('btc');
  protected readonly filter = signal<YearFilter>('all');
  protected readonly look = signal<'sign' | 'heat'>('heat');

  private readonly chosenTable = computed(() => this.tables().find((t) => t.id === this.chosen()) ?? this.tables()[0]);
  protected readonly source = computed(() => (this.chosenTable()?.provider ? this.chosenTable() : undefined));
  private readonly data = computed(() => yearRows(this.chosenTable()?.months ?? [], this.filter()));
  private readonly stats = computed(() => monthStats(this.data()));
  /** Ab dieser Veränderung ist die Farbe voll: die doppelte übliche Schwankung eines Monats. */
  private readonly full = computed(() => {
    const all = (this.chosenTable()?.months ?? []).map((m) => Math.abs(m.change)).sort((a, b) => a - b);
    return (all[Math.floor(all.length * 0.8)] ?? 0.1) || 0.1;
  });

  protected readonly rows = computed(() => this.data().map((r) => ({
    year: r.year, total: { text: signed(r.total), up: r.total >= 0, running: r.running },
    cells: r.months.map((m) => (m ? { text: signed(m.change), up: m.change >= 0, running: m.running, strength: this.look() === 'heat' ? Math.round(12 + 58 * Math.min(1, Math.abs(m.change) / this.full())) : 38 } : null)),
  })));
  protected readonly all = signal(false);
  protected readonly shown = computed(() => (this.all() ? this.rows() : this.rows().slice(0, YEARS)));
  protected readonly footer = computed(() => {
    const all = [...this.stats(), yearStats(this.data())];
    const row = (name: string, text: (s: MonthStat) => string) => ({ name, cells: all.map((s) => (s ? { text: text(s), up: s.mean >= 0 } : null)) });
    return [row('Schnitt', (s) => signed(s.mean)), row('Streuung', (s) => (s.deviation === null ? '–' : formatNumber(s.deviation * 100, s.deviation < 1 ? 1 : 0))), row('Im Plus', (s) => `${s.up}/${s.count}`)];
  });
  /** Der laufende Monat und was er sonst brachte. */
  protected readonly reading = computed(() => {
    const [table, now] = [this.chosenTable(), this.chosenTable()?.months.at(-1)];
    const stat = now && this.stats()[now.month - 1];
    if (!table || !now || !stat) return '';
    const years = this.filter() === 'all' ? 'Jahren' : 'Jahren dieser Art';
    return `${table.name} im ${LONG[now.month - 1]}: im Schnitt ${signed(stat.mean)} %, im Plus in ${stat.up} von ${stat.count} ${years}.${now.running ? ` In diesem Monat bisher ${signed(now.change)} %.` : ''}`;
  });

  constructor() {
    effect(() => {
      const own = this.table();
      if (own) this.tables.set([own]);
    });
  }

  ngOnInit(): void {
    if (this.table()) this.loading.set(false);
    else this.load(RETRIES);
  }

  private load(left: number): void {
    const again = (refreshing: boolean) => {
      this.loading.set(refreshing && left > 0);
      if (!refreshing || left === 0) return;
      const timer = setTimeout(() => this.load(left - 1), RETRY_MS);
      this.destroyRef.onDestroy(() => clearTimeout(timer));
    };
    this.api.returns().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (v) => {
        this.tables.set(v.tables);
        again(v.refreshing);
      },
      error: () => this.loading.set(false),
    });
  }
}
