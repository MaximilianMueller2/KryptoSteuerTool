import { el, setup, text } from '../../../testing';
import { bitcoinView } from '../testing';
import { BitcoinPage } from './bitcoin-page';

describe('BitcoinPage', () => {
  const open = async (stored = bitcoinView(), fresh = bitcoinView()) => {
    const { http, create } = setup(BitcoinPage);
    const fixture = create();
    fixture.detectChanges();
    http.expectOne('/api/bitcoin').flush(stored);
    http.expectOne('/api/bitcoin/refresh').flush(fresh);
    await fixture.whenStable();
    return { http, fixture };
  };

  it('zeigt Kurs, Barometer, Spirale und alle Schaubilder', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/bitcoin/liquidations').flush({
      price: 100000, fromUtc: '', toUtc: '', leverages: [], levels: [{ from: 95000, to: 95500, longUsd: 5e6, shortUsd: 0 }, { from: 104000, to: 104500, longUsd: 0, shortUsd: 9e6 }],
    });
    await fixture.whenStable();

    expect(text(fixture, 'btc-price')).toBe('100.000 $');
    expect(text(fixture, 'btc-price-eur')).toBe('85.000 €');
    expect(text(fixture, 'btc-gauge')).toContain('34 von 100 · Ruhig');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="spiral-dot"]').length).toBe(2);
    expect(el(fixture, 'spiral-window')).not.toBeNull();
    expect(text(fixture, 'liquidations')).toContain('104.250 $');
    const titles = [...fixture.nativeElement.querySelectorAll('h2')].map((h: Element) => h.textContent);
    expect(titles).toEqual(['Vierjahreszyklus als Spirale', 'Zyklen im Vergleich', 'Rainbow Chart', 'Gleitende Durchschnitte', 'Bullenmarkt-Band (Bull Market Support Band)',
      '2-Year MA Multiplier', 'Pi Cycle Top', 'Fear & Greed', 'Zinspolitik der USA', 'Liquidationsbereiche (Schätzung)']);
    expect(fixture.nativeElement.textContent).toContain('Heute 22 von 100: Extreme Angst.');
  });

  it('nennt gestörte Quellen und behält den gespeicherten Stand', async () => {
    const broken = bitcoinView();
    broken.sources = [{ id: 'fear-greed', provider: 'alternative.me', website: 'https://alternative.me/', checkedAtUtc: null, error: 'Nicht erreichbar' }];
    const { fixture } = await open(bitcoinView(), broken);
    expect(text(fixture, 'btc-broken')).toContain('Gerade nicht erreichbar: alternative.me.');
    expect(el(fixture, 'btc-price')).not.toBeNull();
  });

  it('erklärt fehlende Daten beim ersten Start ohne Internet', async () => {
    const none = bitcoinView({ start: null, closes: [] });
    const { fixture } = await open(none, none);
    expect(text(fixture, 'btc-empty')).toContain('noch keine Kursdaten');
  });
});
