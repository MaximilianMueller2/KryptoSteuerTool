import { MissingPrice, parsePrice } from './missing-price';
import { el, setup, text } from '../../../../../testing';

describe('parsePrice', () => {
  it.each([
    ['120,5', 120.5], ['120.55', 120.55], ['0,00001234', 0.00001234], ['1.234,567', 1234.567], ['1.234', 1234], ['95000', 95000], ['0.123', 0.123], ['12 €', 12],
  ])('liest %s', (input, expected) => expect(parsePrice(input)).toBe(expected));

  it.each([[''], ['abc'], ['-5'], ['1,2,3']])('nimmt „%s“ nicht an', (input) => expect(parsePrice(input)).toBeNull());
});

describe('MissingPrice', () => {
  it('fragt nur nach Kurs und Quelle; Coin und Zeitpunkt kommen aus der Buchung', async () => {
    const { http, create } = setup(MissingPrice);
    const fixture = create();
    fixture.componentRef.setInput('item', {
      id: 'x', kind: 'MissingPrice', message: 'm', transactionId: 't', assetId: 'a', accountId: 'k', taxYear: 2025, actions: [], symbol: 'SOL', quantity: 2, atUtc: '2025-06-05T09:00:00+00:00', account: 'Bitget',
    });
    let saved = 0;
    fixture.componentInstance.saved.subscribe(() => saved++);
    await fixture.whenStable();
    expect((el(fixture, 'save-price') as HTMLButtonElement).disabled).toBe(true);

    for (const [id, value] of [['eur', '1.120'], ['source', 'CoinGecko']]) {
      const input = el(fixture, id) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    await fixture.whenStable();
    // Zeigt, wie die Eingabe verstanden wurde: 1.120 sind tausendeinhundertzwanzig.
    expect(text(fixture, 'read-as')).toContain('1.120,00');

    (el(fixture, 'save-price') as HTMLButtonElement).click();
    const put = http.expectOne((r) => r.method === 'PUT' && r.url === '/api/prices');
    expect(put.request.body).toEqual({ symbol: 'SOL', at: '2025-06-05T09:00:00.000Z', eurPrice: 1120, source: 'CoinGecko' });
    put.flush({});
    expect(saved).toBe(1);
  });
});
