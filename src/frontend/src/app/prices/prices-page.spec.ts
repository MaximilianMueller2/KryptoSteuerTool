import { PricesPage } from './prices-page';
import { el, flushOverview, setup, text } from '../testing';

describe('PricesPage', () => {
  it('weist auf fehlende Kurse hin, lädt die EZB-Kurse und zeigt das Ergebnis', async () => {
    const { http, create } = setup(PricesPage);
    const fixture = create();
    flushOverview(http, { transactions: 10, missingPrices: 1 });
    await fixture.whenStable();
    expect(el(fixture, 'missing')).not.toBeNull();

    (el(fixture, 'fetch') as HTMLButtonElement).click();
    http.expectOne((r) => r.method === 'POST' && r.url === '/api/prices/ecb/fetch').flush({ rates: 6500, assets: ['USDT', 'USDC'], pricesStored: 13000, warning: null });
    flushOverview(http, { transactions: 10, missingPrices: 0, prices: 13000, ecbRatesUntil: '2026-11-27T00:00:00Z' });
    await fixture.whenStable();

    expect(text(fixture, 'result')).toContain('6500');
    expect(text(fixture, 'result')).toContain('USDT, USDC');
    expect(text(fixture, 'complete')).toContain('27.11.2026');
  });

  it('lädt eine Datei hoch', async () => {
    const { http, create } = setup(PricesPage);
    const fixture = create();
    flushOverview(http);
    await fixture.whenStable();

    const input = el(fixture, 'file') as HTMLInputElement;
    Object.defineProperty(input, 'files', { value: [new File(['Date,USD\n'], 'eurofxref-hist.csv')] });
    input.dispatchEvent(new Event('change'));
    const req = http.expectOne('/api/prices/ecb');
    expect((req.request.body as FormData).get('file')).toBeInstanceOf(File);
    req.flush({ rates: 1, assets: ['USDT'], pricesStored: 1, warning: null });
    flushOverview(http);
    await fixture.whenStable();

    expect(text(fixture, 'result')).toContain('USDT');
  });

  it('meldet Abruffehler', async () => {
    const { http, create } = setup(PricesPage);
    const fixture = create();
    flushOverview(http);
    await fixture.whenStable();

    (el(fixture, 'fetch') as HTMLButtonElement).click();
    http.expectOne('/api/prices/ecb/fetch').flush({ detail: 'Abruf der EZB-Kurse fehlgeschlagen: x' }, { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('fehlgeschlagen');
  });

  it('trägt einen Kurs von Hand ein (UTC) und meldet unbekannte Assets', async () => {
    const { http, create } = setup(PricesPage);
    const fixture = create();
    flushOverview(http);
    await fixture.whenStable();

    const fill = (id: string, value: string) => {
      const input = el(fixture, id) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    fill('symbol', 'SOL');
    fill('at', '2025-02-01T10:30');
    fill('eur', '120.5');
    fill('source', 'CoinGecko');
    await fixture.whenStable();

    (el(fixture, 'save-manual') as HTMLButtonElement).click();
    const put = http.expectOne((r) => r.method === 'PUT' && r.url === '/api/prices');
    expect(put.request.body).toEqual({ symbol: 'SOL', at: '2025-02-01T10:30:00.000Z', eurPrice: 120.5, source: 'CoinGecko' });
    put.flush({ assetId: 'a', at: '2025-02-01T10:30:00Z', eurPrice: 120.5, source: 'CoinGecko' });
    flushOverview(http);
    await fixture.whenStable();
    expect(el(fixture, 'manual-saved')).not.toBeNull();

    (el(fixture, 'save-manual') as HTMLButtonElement).click();
    http.expectOne('/api/prices').flush({ detail: "Asset 'SOL' ist unbekannt." }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(text(fixture, 'error')).toContain('unbekannt');
  });
});
