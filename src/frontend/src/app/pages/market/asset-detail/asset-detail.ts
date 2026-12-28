import { Component, computed, inject, input, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, distinctUntilChanged, map, of, startWith, switchMap } from 'rxjs';
import { LiveAsset, MarketApi, MarketAsset } from '../../../core/api/market-api';
import { formatNumber } from '../../../core/charts/scales';
import { ChartLine, TimeChart } from '../../../core/charts/time-chart/time-chart';
import { LiveBadge } from '../../../core/live/live-badge/live-badge';
import { daily, indexed } from '../market-readings';
import { ToneScale } from '../tone-scale/tone-scale';
import { PERIODS, currentPrice, ounceNote, signedPercent, standOf } from '../worlds';

const TRENDS = { '-1': 'unter dem langfristigen Schnitt', '0': 'nahe am langfristigen Schnitt', '1': 'über dem langfristigen Schnitt' } as const;

/** Ein Aktienmarkt oder Rohstoff im Einzelnen: Kurs, Veränderung, Trend und Verlauf im Vergleich zum ganzen Markt. */
@Component({
  selector: 'ks-asset-detail',
  imports: [LiveBadge, TimeChart, ToneScale],
  templateUrl: './asset-detail.html',
  styleUrl: './asset-detail.scss',
})
export class AssetDetail {
  readonly asset = input.required<MarketAsset>();
  readonly live = input<LiveAsset | null>(null);
  private readonly api = inject(MarketApi);

  protected readonly price = computed(() => currentPrice(this.asset(), this.live() ?? undefined));
  protected readonly gram = computed(() => { const [a, l] = [this.asset(), this.live()]; return l?.price && l.unit ? ounceNote(l.price, l.unit) : ounceNote(a.price, a.unit, a.currency); });
  protected readonly day = computed(() => { const v = this.live()?.change24h ?? null; return v === null ? null : { text: signedPercent(v)!, css: v >= 0 ? 'up' : 'down' }; });
  protected readonly stand = computed(() => standOf(this.asset()));
  protected readonly trend = computed(() => TRENDS[`${this.asset().tone}`]);
  protected readonly facts = computed(() => {
    const a = this.asset();
    return [...PERIODS.map((p) => ({ name: p.label, v: a[p.id] })), { name: 'Vom Jahreshoch', v: a.high }].map((f) => ({ name: f.name, text: signedPercent(f.v) ?? '–', css: f.v === null ? '' : f.v >= 0 ? 'up' : 'down' }));
  });

  /** Lädt neu, wenn ein anderer Wert gewählt ist oder es einen neuen Schlusskurs gibt. */
  private readonly history = toSignal(toObservable(computed(() => `${this.asset().id}|${this.asset().day}`)).pipe(
    distinctUntilChanged(),
    switchMap((key) => this.api.history(key.split('|')[0]).pipe(map((h) => ({ state: 'ready' as const, h })), catchError(() => of({ state: 'failed' as const, h: null })), startWith({ state: 'loading' as const, h: null }))),
  ), { initialValue: { state: 'loading' as const, h: null } });
  protected readonly state = computed(() => this.history().state);

  protected readonly chart = computed(() => {
    const h = this.history().h;
    if (!h) return null;
    const shown = [{ line: h.asset, color: 'var(--ks-c1)' }, ...(h.compare ? [{ line: h.compare, color: 'var(--ks-price)' }] : [])].map((s) => ({ ...s, values: daily(s.line.values) }));
    // Ein Monatsmittel gilt bis zum Ende seines Monats.
    if (h.monthly && shown[0].values.length) shown[0].values.push(...new Array(27).fill(shown[0].values.at(-1)));
    // Ein Jahr vor dem letzten Kurs des gezeigten Werts, passend zur Veränderung darüber.
    const base = Math.max(0, shown[0].values.length - 1 - 365);
    const lines: ChartLine[] = shown.map((s) => ({ name: s.line.name, color: s.color, values: indexed(s.values, Math.max(base, s.line.values.days[0] ?? 0)) }));
    return { start: h.start, first: Math.min(...h.asset.values.days.slice(0, 1)), lines: lines.filter((l) => l.values.length), compared: !!h.compare };
  });
  protected readonly format = signal((v: number) => formatNumber(v, 1)).asReadonly();
  protected readonly guides = [{ name: 'vor einem Jahr', value: 100 }];
}
