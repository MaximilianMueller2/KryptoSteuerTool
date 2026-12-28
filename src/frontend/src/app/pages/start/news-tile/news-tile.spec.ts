import { newsItem, newsView } from '../../../core/news/testing';
import { el, setup, text } from '../../../testing';
import { NewsTile } from './news-tile';

describe('Kachel „Was gerade passiert“', () => {
  it('zeigt höchstens vier Nachrichten mit Kursbewegung und hebt eigene Coins hervor', () => {
    const { http, create } = setup(NewsTile);
    const fixture = create();
    fixture.componentRef.setInput('held', ['SOL']);
    fixture.detectChanges();
    const items = [newsItem({ title: 'Meinung', isNews: false }), newsItem({ title: 'Solana ETF', topic: 'Funds', coins: ['SOL'], move: { symbol: 'SOL', percent: -2 } }), ...Array.from({ length: 5 }, (_, i) => newsItem({ title: `Fed ${i}` }))];
    http.expectOne('/api/news/BTC').flush(newsView({ items, balance: { good: 5, bad: 1, open: 2 } }));
    fixture.detectChanges();
    const shown = [...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="news-item"]')].map((n) => n.textContent!.replace(/\s+/g, ' '));
    expect(shown).toHaveLength(4);
    expect(shown[0]).toMatch(/Solana ETF.*vor 2 Std.*Große Käufer.*hast du: SOL.*Watcher Guru.*SOL −2,0 %.*seit der Meldung.*eher gut für Kurse/);
    expect(text(fixture, 'mood')).toContain('eher gut (5 gut, 1 schlecht');
    expect(el(fixture, 'tile-link')?.getAttribute('href')).toBe('/markt?ansicht=meldungen');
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
