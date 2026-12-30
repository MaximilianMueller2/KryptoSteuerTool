import { newsItem, newsView } from '../../../core/news/testing';
import { el, setup, text } from '../../../testing';
import { NewsTile } from './news-tile';

describe('Zeile „Meldungen“', () => {
  it('fasst die Meldungen in einer Zeile zusammen und zeigt sie erst im Fenster', async () => {
    const { http, create } = setup(NewsTile);
    const fixture = create();
    fixture.detectChanges();
    const items = [newsItem({ title: 'Meinung', isNews: false }), newsItem({ title: 'Solana ETF', topic: 'Funds', coins: ['SOL'], move: { symbol: 'SOL', percent: -2 } }), ...Array.from({ length: 15 }, (_, i) => newsItem({ title: `Fed ${i}` }))];
    http.expectOne('/api/news/BTC').flush(newsView({ items, balance: { good: 5, bad: 1, open: 2 } }));
    fixture.detectChanges();
    expect(text(fixture, 'mood')).toBe('8 Meldungen in 48 Stunden · für Kurse eher gut');
    el(fixture, 'news-open')!.click();
    await vi.waitFor(() => expect(document.querySelectorAll('[data-testid="news-item"]')).toHaveLength(12), { timeout: 5000 });
    expect(document.querySelector('[data-testid="news-item"]')!.textContent!.replace(/\s+/g, ' ')).toMatch(/Solana ETF.*vor 2 Std.*Große Käufer.*Watcher Guru.*SOL −2,0 %.*seit der Meldung.*eher gut für Kurse/);
    expect(document.querySelector('[data-testid="news-all"]')!.getAttribute('href')).toBe('/markt?ansicht=meldungen');
    document.querySelector<HTMLElement>('[data-testid="news-close"]')!.click();
  });

  it('fragt nach, solange geladen wird, und sagt, warum nichts da ist', () => {
    vi.useFakeTimers();
    try {
      const { http, create } = setup(NewsTile);
      const fixture = create();
      fixture.detectChanges();
      http.expectOne('/api/news/BTC').flush(newsView({ refreshing: true }));
      fixture.detectChanges();
      expect(text(fixture, 'start-news')).toContain('werden geladen');
      vi.advanceTimersByTime(2000);
      http.expectOne('/api/news/BTC').flush(newsView({ error: 'Telegram antwortet gerade nicht.' }));
      fixture.detectChanges();
      expect(text(fixture, 'no-news')).toBe('Telegram antwortet gerade nicht.');
      vi.advanceTimersByTime(60_000);
      http.expectNone('/api/news/BTC');
      vi.advanceTimersByTime(5 * 60_000);
      http.expectOne('/api/news/BTC');
    } finally {
      vi.useRealTimers();
    }
  });
});
