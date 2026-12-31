import { NewsItem, NewsView, Reaction } from '../api/news-api';

export const newsItem = (change: Partial<NewsItem> = {}): NewsItem => ({
  title: 'Fed cuts interest rates.', text: 'JUST IN: Fed cuts interest rates.', name: 'Watcher Guru', handle: 'WatcherGuru', platform: 'Telegram', url: 'https://t.me/WatcherGuru/' + (change.title ?? '1'),
  atUtc: new Date(Date.now() - 2 * 3_600_000).toISOString(), also: [], isNews: true, topic: 'Rates', tone: 'Good', coins: [], move: { symbol: 'BTC', percent: 1.24 }, more: [], ...change,
});
export const reaction = (change: Partial<Reaction> = {}): Reaction => ({
  symbol: 'BTC', percent: -9, usual: 3, from: 2.5, cases: 118, after: [{ days: 1, up: 0.53, usual: 0.52 }, { days: 7, up: 0.51, usual: 0.54 }, { days: 30, up: 0.55, usual: 0.56 }], ...change,
});
export const newsView = (change: Partial<NewsView> = {}): NewsView => ({
  items: [], balance: { good: 0, bad: 0, open: 0 }, record: { since: '2026-12-25', days: 73, cases: 9, hits: 5, needed: 365 }, reaction: null, checkedAtUtc: '2026-12-28T10:00:00Z', error: null, refreshing: false, ...change,
});
