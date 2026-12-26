import { ExchangeSyncResult } from '../../../core/api/models';
import { el, setup, text } from '../../../testing';
import { SyncResult } from './sync-result';

const base: ExchangeSyncResult = {
  import: { rowsRead: 10, new: 8, duplicates: 2, needsReview: 0, errors: [], unknownTypes: [], warnings: [] },
  failedSections: [], warnings: [], balanceMismatches: [], balanceCheckSkipped: null,
} as unknown as ExchangeSyncResult;

async function render(overrides: Partial<ExchangeSyncResult>) {
  const { create } = setup(SyncResult);
  const fixture = create();
  fixture.componentRef.setInput('result', { ...base, ...overrides });
  await fixture.whenStable();
  return fixture;
}

const mismatch = (symbol: string, exchangeBalance: number, computedHolding: number) => ({
  symbol, exchangeBalance, computedHolding, difference: exchangeBalance - computedHolding,
});

describe('SyncResult', () => {
  it('vergleicht je Coin in einer Tabelle, sagt in Worten was fehlt und nutzt kein Delta-Zeichen', async () => {
    const fixture = await render({ balanceMismatches: [mismatch('USDT', 100, 90), mismatch('BTC', 0.5, 0.75)] });
    const table = el(fixture, 'mismatches') as HTMLTableElement;

    expect(table.tagName).toBe('TABLE');
    const rows = [...table.querySelectorAll('tbody tr')].map((r) => r.textContent!.replace(/\s+/g, ' ').trim());
    expect(rows[0]).toContain('BTC');
    expect(rows[0]).toContain('0,25 BTC zu viel');
    expect(rows[1]).toContain('10 USDT fehlen');
    expect(text(fixture, 'sync-result')).not.toContain('Δ');
    expect(text(fixture, 'limited-reason')).toContain('ältere');
  });

  it('klappt lange Listen ein und zeigt sie auf Wunsch ganz', async () => {
    const fixture = await render({ balanceMismatches: Array.from({ length: 9 }, (_, i) => mismatch(`C${i}`, 1, 0)) });
    const count = () => el(fixture, 'mismatches')!.querySelectorAll('tbody tr').length;

    expect(count()).toBe(5);
    (el(fixture, 'show-all') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(count()).toBe(9);
    expect(el(fixture, 'show-all')).toBeNull();
  });

  it('bestätigt gleiche Bestände', async () => {
    expect(text(await render({}), 'balanced')).toContain('stimmt');
  });

  it('meldet einen übersprungenen Vergleich', async () => {
    const skipped = await render({ balanceCheckSkipped: 'Kein Vergleich möglich.' });
    expect(el(skipped, 'balanced')).toBeNull();
    expect(text(skipped, 'sync-result')).toContain('Kein Vergleich möglich.');
  });
});
