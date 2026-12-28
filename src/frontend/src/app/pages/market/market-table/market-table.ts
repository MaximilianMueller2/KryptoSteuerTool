import { Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { MarketApi, MarketAsset, MarketRow } from '../../../core/api/market-api';
import { formatNumber } from '../../../core/charts/scales';
import { dividendText, dividendWord, rateText, tieWord } from '../story-readings';
import { DETAIL_VIEW, signedPercent } from '../worlds';

type Column = 'name' | 'year' | 'dividend' | 'rate' | 'tie';

const COLUMNS: { id: Column; name: string }[] = [
  { id: 'name', name: 'Markt' }, { id: 'year', name: '1 Jahr' }, { id: 'dividend', name: 'Ausschüttung' }, { id: 'rate', name: 'Zins für 10 Jahre' }, { id: 'tie', name: 'Gleichlauf mit der Welt' },
];

/** Alle Aktienmärkte in einer Tabelle, nach jeder Spalte sortierbar. */
@Component({ selector: 'ks-market-table', imports: [RouterLink], templateUrl: './market-table.html', styleUrl: './market-table.scss' })
export class MarketTable {
  readonly assets = input.required<MarketAsset[]>();

  private readonly loaded = toSignal(inject(MarketApi).table().pipe(map((rows) => ({ rows, failed: false })), catchError(() => of({ rows: [] as MarketRow[], failed: true }))));
  protected readonly failed = computed(() => this.loaded()?.failed ?? false);
  protected readonly loading = computed(() => !this.loaded());
  protected readonly columns = COLUMNS;
  protected readonly view = DETAIL_VIEW;
  protected readonly sort = signal<{ by: Column; down: boolean }>({ by: 'year', down: true });

  protected readonly rows = computed(() => {
    const { by, down } = this.sort();
    const years = new Map(this.assets().map((a) => [a.id, a.year]));
    const key = (r: MarketRow): number | string | null => ({ name: r.name, year: years.get(r.id) ?? null, dividend: r.dividend?.yield ?? null, rate: r.rate, tie: r.tie })[by];
    return [...(this.loaded()?.rows ?? [])].sort((a, b) => {
      const [x, y] = [key(a), key(b)];
      // Was fehlt, steht immer am Ende.
      if (x === null || y === null) return x === y ? 0 : x === null ? 1 : -1;
      return (typeof x === 'string' ? x.localeCompare(y as string, 'de') : x - (y as number)) * (down ? -1 : 1);
    }).map((r) => {
      const year = years.get(r.id) ?? null;
      return {
        id: r.id, name: r.name, year: signedPercent(year) ?? '–', css: year === null ? '' : year >= 0 ? 'up' : 'down',
        dividend: r.dividend ? dividendText(r.dividend) : '–', dividendWord: dividendWord(r.dividend),
        rate: r.rate === null ? '–' : `${formatNumber(r.rate, 1)} %`, rateWord: r.rateChange === null ? null : rateText(r.rateChange),
        tie: r.tie === null ? '–' : formatNumber(Math.max(0, r.tie) * 100), tieWord: r.tie === null ? null : tieWord(r.tie),
      };
    });
  });

  protected order(by: Column): void {
    this.sort.update((s) => ({ by, down: s.by === by ? !s.down : by !== 'name' }));
  }

  protected sorted(id: Column): 'ascending' | 'descending' | null {
    const s = this.sort();
    return s.by === id ? (s.down ? 'descending' : 'ascending') : null;
  }
}
