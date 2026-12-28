import { newsItem, newsView, reaction } from '../../../core/news/testing';
import { el, setup, text } from '../../../testing';
import { NewsOutlook } from './news-outlook';

describe('Nachrichten in der Prognose', () => {
  function open(symbol: string, change: Parameters<typeof newsView>[0]) {
    const { http, create } = setup(NewsOutlook);
    const fixture = create();
    fixture.componentRef.setInput('symbol', symbol);
    fixture.componentRef.setInput('name', symbol);
    fixture.detectChanges();
    http.expectOne(`/api/news/${symbol}`).flush(newsView(change));
    fixture.detectChanges();
    return { http, fixture };
  }

  it('vergleicht eine starke Bewegung mit früheren und sagt, was das heißt', () => {
    const { fixture } = open('SOL', { items: [newsItem(), newsItem({ title: 'Ether', topic: 'Funds', coins: ['ETH'] })], balance: { good: 4, bad: 1, open: 3 }, reaction: reaction({ symbol: 'SOL' }) });
    expect(text(fixture, 'news-mood')).toMatch(/eher gut.*4 gut, 1 schlecht, 3 ohne klare Richtung/);
    expect(text(fixture, 'news-move')).toMatch(/SOL in 24 Stunden.*−9,0 %.*118 ähnliche Tage/);
    expect(text(fixture, 'news-after')).toMatch(/nach 1 Tag.*53 %.*üblich 52 %.*nach 7 Tagen.*51 %/);
    expect(text(fixture, 'news-lesson')).toContain('keinen Vorteil');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="news-item"]')).toHaveLength(1);
  });

  it('sagt offen, dass die Prognose Meldungen erst nach einem Jahr einrechnet', () => {
    const { fixture } = open('BTC', { reaction: reaction({ from: 0, after: [], cases: 0 }) });
    expect(el(fixture, 'news-after')).toBeNull();
    expect(el(fixture, 'news-lesson')).toBeNull();
    expect(text(fixture, 'news-how')).toMatch(/Nach einem Jahr prüft die Prognose.*73 von 365 Tagen gesammelt.*an 5 von 9 Tagen/);
  });

  it('zeigt weitere Meldungen auf Wunsch und wechselt mit dem Coin', () => {
    const { http, fixture } = open('BTC', { items: Array.from({ length: 5 }, (_, i) => newsItem({ title: `Nr ${i}` })) });
    const count = () => fixture.nativeElement.querySelectorAll('[data-testid="news-item"]').length;
    expect(count()).toBe(3);
    el(fixture, 'news-more')!.click();
    fixture.detectChanges();
    expect(count()).toBe(5);
    fixture.componentRef.setInput('symbol', 'ETH');
    fixture.detectChanges();
    http.expectOne('/api/news/ETH').flush(newsView({ items: [newsItem()] }));
    fixture.detectChanges();
    expect(count()).toBe(1);
  });
});
