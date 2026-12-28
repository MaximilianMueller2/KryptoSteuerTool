import { Signal, computed, effect, inject, signal, untracked } from '@angular/core';
import { NewsApi, NewsView } from '../api/news-api';
import { poll } from '../live/poll';
import { LastSeen } from '../live/remembered';

const FOLLOW_MS = 2_000;
/** So oft holt der Server neue Beiträge. */
const FRESH_MS = 5 * 60_000;

/** Meldungen samt Kursbewegung von `symbol`: sofort der letzte Stand, danach laufend der neue. */
export function newsFeed(symbol: Signal<string>): { view: Signal<NewsView | null>; reload: () => void } {
  const api = inject(NewsApi);
  const { values } = inject(LastSeen);
  const state = signal<Record<string, NewsView>>({});
  const view = computed(() => state()[symbol()] ?? (values.get('news:' + symbol()) as NewsView | undefined) ?? null);
  let askedAt = 0;
  const take = (key: string, v: NewsView) => {
    values.set('news:' + key, v);
    state.update((s) => ({ ...s, [key]: v }));
  };
  const load = (key: string) => {
    askedAt = Date.now();
    api.view(key).subscribe({ next: (v) => take(key, v), error: () => undefined });
  };
  effect(() => {
    const key = symbol();
    untracked(() => load(key));
  });
  let polled = '';
  poll(FOLLOW_MS, () => {
    if (!view()?.refreshing && Date.now() - askedAt < FRESH_MS) return null;
    askedAt = Date.now();
    return api.view((polled = symbol()));
  }, (v) => take(polled, v));
  return { view, reload: () => load(symbol()) };
}
