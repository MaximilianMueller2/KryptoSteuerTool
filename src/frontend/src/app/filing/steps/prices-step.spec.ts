import { TestBed } from '@angular/core/testing';
import { PricesStep } from './prices-step';
import { FilingDraft } from '../filing-draft';
import { el, flushOverview, setup, text } from '../../testing';

const missing = { id: 'MissingPrice:x', kind: 'MissingPrice', message: 'EUR-Kurs für USDT fehlt für 7 Futures-Buchungen', transactionId: null, assetId: null, accountId: null, taxYear: 2025, actions: [] };

describe('PricesStep', () => {
  it('prüft beim Aktivieren die fehlenden Kurse des Jahres und lädt die EZB-Kurse', async () => {
    const { http, create } = setup(PricesStep, [FilingDraft]);
    TestBed.inject(FilingDraft).year.set(2025);
    const fixture = create();
    fixture.componentRef.setInput('active', true);
    await fixture.whenStable();

    http.expectOne((r) => r.url === '/api/review' && r.params.get('year') === '2025').flush({ open: [missing], decisions: [] });
    await fixture.whenStable();
    expect(text(fixture, 'missing')).toContain('USDT');

    (el(fixture, 'fetch') as HTMLButtonElement).click();
    http.expectOne('/api/prices/ecb/fetch').flush({ rates: 6500, assets: ['USDT'], pricesStored: 6500, warning: null });
    http.expectOne((r) => r.url === '/api/review').flush({ open: [], decisions: [] });
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'complete')).not.toBeNull();
    expect(text(fixture, 'result')).toContain('6500');
  });

  it('meldet Abruffehler', async () => {
    const { http, create } = setup(PricesStep, [FilingDraft]);
    const fixture = create();
    fixture.componentRef.setInput('active', true);
    await fixture.whenStable();
    http.expectOne((r) => r.url === '/api/review').flush({ open: [], decisions: [] });

    (el(fixture, 'fetch') as HTMLButtonElement).click();
    http.expectOne('/api/prices/ecb/fetch').flush({ detail: 'Abruf der EZB-Kurse fehlgeschlagen: x' }, { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();

    expect(text(fixture, 'error')).toContain('fehlgeschlagen');
  });

  it('trägt einen Kurs von Hand ein (UTC)', async () => {
    const { http, create } = setup(PricesStep, [FilingDraft]);
    const fixture = create();
    fixture.componentRef.setInput('active', true);
    await fixture.whenStable();
    http.expectOne((r) => r.url === '/api/review').flush({ open: [missing], decisions: [] });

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
    put.flush({});
    http.expectOne((r) => r.url === '/api/review').flush({ open: [], decisions: [] });
    flushOverview(http);
    await fixture.whenStable();

    expect(el(fixture, 'complete')).not.toBeNull();
    expect(text(fixture, 'manual-saved')).toContain('SOL');
  });
});
