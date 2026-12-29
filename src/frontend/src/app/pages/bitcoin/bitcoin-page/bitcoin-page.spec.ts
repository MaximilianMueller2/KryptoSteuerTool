import { el, setup, showView, text } from '../../../testing';
import { bitcoinView } from '../testing';
import { boardOf, valueView } from '../../indicators/testing';
import { BitcoinPage } from './bitcoin-page';

describe('BitcoinPage', () => {
  const open = async (fresh = bitcoinView()) => {
    const { http, create } = setup(BitcoinPage);
    const fixture = create();
    fixture.detectChanges();
    http.expectOne('/api/bitcoin/refresh').flush(fresh);
    await fixture.whenStable();
    return { http, fixture };
  };

  it('zeigt Kurs und Barometer immer und die Schaubilder nach Ansichten', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/market/indicators/crypto').flush(boardOf());
    http.expectOne('/api/market/indicators/crypto/btc').flush(valueView({ id: 'btc', name: 'Bitcoin' }));
    fixture.detectChanges();
    expect(text(fixture, 'active-signals')).toContain('Mayer Multiple unter 0,8');
    expect(text(fixture, 'glance-momentum')).toContain('74 · überkauft');
    expect(text(fixture, 'glance-bilanz')).toContain('1 von 4');
    expect(text(fixture, 'btc-price')).toBe('100.000 $');
    expect(text(fixture, 'btc-price-eur')).toBe('85.000 €');
    expect(text(fixture, 'btc-gauge')).toContain('34 von 100 · Cool');
    expect(text(fixture, 'glance-trend')).toContain('200-Day MA');
    expect(el(fixture, 'glance-hebel')?.getAttribute('href')).toContain('ansicht=hebel');
    await showView(fixture, 'zyklus');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="spiral-dot"]').length).toBe(2);
    expect(el(fixture, 'spiral-window')).not.toBeNull();
    expect(text(fixture, 'spiral-now')).toBe('100.000 $');
    expect(text(fixture, 'cycle-years')).toContain('Bear Year');
    const titles = () => [...fixture.nativeElement.querySelectorAll('h2:not(.part)')].map((h: Element) => h.textContent);
    expect(titles()).toEqual(['4-Year Cycle Spiral', 'Cycle Comparison', 'Monthly Returns']);
    http.expectNone('/api/bitcoin/liquidations');

    await showView(fixture, 'bewertung');
    expect(titles()).toEqual(['Rainbow Chart', 'Bitcoin Balanced Price', '2-Year MA Multiplier']);
    await showView(fixture, 'trend');
    expect(titles()).toEqual(['Moving Averages', 'Bull Market Support Band', 'Pi Cycle Top']);
    await showView(fixture, 'stimmung');
    expect(titles()).toEqual(['Fear & Greed Index', 'Fed Funds Rate', 'ROI After Fed Rate Moves', 'Fed Balance Sheet']);
    expect(fixture.nativeElement.textContent).toContain('Heute 22 von 100: Extreme Fear.');
    await showView(fixture, 'muster');
    expect(titles()).toEqual(['Chart Patterns & Market Structure']);
    await showView(fixture, 'hebel');
    expect(titles()).toEqual(['Liquidation Heatmap (Schätzung)']);
    http.expectOne('/api/bitcoin/liquidations').flush({
      price: 100000, fromUtc: '', toUtc: '', leverages: [], levels: [{ from: 95000, to: 95500, longUsd: 5e6, shortUsd: 0 }, { from: 104000, to: 104500, longUsd: 0, shortUsd: 9e6 }],
    });
    await fixture.whenStable();
    expect(text(fixture, 'liquidations')).toContain('4–5 %');
    // Kurs und Kennzahlen bleiben in jeder Ansicht stehen.
    expect(text(fixture, 'btc-price')).toBe('100.000 $');

    // Schwung und Zeugnis kommen aus derselben Rechnung wie bei allen anderen Coins, ohne zweite Leiste.
    await showView(fixture, 'bilanz');
    http.match('/api/market/indicators/crypto').forEach((r) => r.flush(boardOf()));
    http.match('/api/market/indicators/crypto/btc').forEach((r) => r.flush(valueView({ id: 'btc', name: 'Bitcoin' })));
    fixture.detectChanges();
    expect(text(fixture, 'track-record')).toContain('1 von 4 Signalen');
    await showView(fixture, 'momentum');
    expect(fixture.nativeElement.querySelectorAll('ks-view-tabs').length).toBe(1);
  });

  it('zeigt sofort den letzten Stand und ergänzt neue Daten, sobald sie da sind', () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    try {
      const { http, create } = setup(BitcoinPage);
      const fixture = create();
      fixture.detectChanges();
      http.expectOne('/api/bitcoin/refresh').flush({ ...bitcoinView(), refreshing: true });
      fixture.detectChanges();
      expect(text(fixture, 'btc-gauge')).toContain('34 von 100');
      vi.advanceTimersByTime(2000);
      http.expectOne('/api/bitcoin').flush({ ...bitcoinView(), refreshing: false });
      vi.advanceTimersByTime(4000);
      http.expectNone('/api/bitcoin');
    } finally {
      vi.useRealTimers();
    }
  });

  it('holt laufend den Kurs und zeigt ihn oben und in der Spirale', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    try {
      const { http, create } = setup(BitcoinPage);
      const fixture = create();
      fixture.detectChanges();
      http.expectOne('/api/bitcoin/refresh').flush(bitcoinView());
      await showView(fixture, 'zyklus');
      vi.advanceTimersByTime(2000);
      const first = http.expectOne('/api/bitcoin/price');
      vi.advanceTimersByTime(10_000);
      http.expectNone('/api/bitcoin/price');
      first.flush({ usd: 101234, eur: 90000, change24h: 2, atUtc: '2026-12-26T12:00:02Z' });
      fixture.detectChanges();
      expect(text(fixture, 'btc-price')).toBe('101.234 $');
      expect(text(fixture, 'spiral-now')).toBe('101.234 $');
      vi.advanceTimersByTime(2000);
      http.expectOne('/api/bitcoin/price').error(new ProgressEvent('error'));
      fixture.destroy();
      vi.advanceTimersByTime(10_000);
      http.expectNone('/api/bitcoin/price');
    } finally {
      vi.useRealTimers();
    }
  });

  it('legt die Zyklen eines Indikators übereinander', async () => {
    const { fixture } = await open(bitcoinView({ halvings: ['2025-01-01', '2026-01-01'] }));
    await showView(fixture, 'bewertung');
    const button = el(fixture, 'mode-cycles')!.querySelector('button')!;
    button.click();
    await fixture.whenStable();
    expect(text(fixture, 'overlay-reading')).toContain('Tag 359 seit dem Halving am 01.01.2026');
  });

  it('nennt gestörte Quellen und behält den gespeicherten Stand', async () => {
    const broken = bitcoinView();
    broken.sources = [{ id: 'fear-greed', provider: 'alternative.me', website: 'https://alternative.me/', checkedAtUtc: null, error: 'Nicht erreichbar' }];
    const { fixture } = await open(broken);
    expect(text(fixture, 'broken-sources')).toContain('letzten gespeicherten Stand');
    expect(text(fixture, 'broken-sources')).toContain('Eine Quelle antwortet nicht');
    expect(text(fixture, 'broken-sources')).toContain('alternative.me');
    expect(el(fixture, 'btc-price')).not.toBeNull();
  });

  it('erklärt fehlende Daten beim ersten Start ohne Internet', async () => {
    const none = bitcoinView({ start: null, closes: [] });
    const { fixture } = await open(none);
    expect(text(fixture, 'btc-empty')).toContain('noch keine Kursdaten');
  });
});
