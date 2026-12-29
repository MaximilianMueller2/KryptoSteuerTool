import { TestBed } from '@angular/core/testing';
import { ScalableStatus } from '../../../../core/api/models';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { el, setup, text } from '../../../../testing';
import { AccountsPage } from '../../accounts-page';
import { commandFor } from './scalable-connection';

const depot = { id: 's1', name: 'Depot', type: 'Broker', platform: 'Scalable', country: 'DE', subAccount: null, identifier: 'D 1' };
const status = (o: Partial<ScalableStatus> = {}): ScalableStatus => ({ configured: true, lastSyncAtUtc: '2026-12-29T10:00:00Z', standingAtUtc: '2026-12-29T10:00:00Z', error: null, newerCount: 0, newestOn: null, ...o });
const linked = (error: string | null = null) => ({ running: false, accounts: [{ accountId: 's1', account: 'Depot', provider: 'scalable', bookings: false, live: false, providerName: 'Scalable Capital', running: false, lastSyncAtUtc: '2026-12-29T10:00:00Z', error, newTransactions: 0 }] });

async function page(connections?: ReturnType<typeof linked>) {
  const { http, create } = setup(AccountsPage);
  if (connections) {
    TestBed.inject(ConnectionStore).reload();
    http.expectOne('/api/connections').flush(connections);
  }
  const fixture = create();
  http.expectOne('/api/accounts').flush([depot]);
  await fixture.whenStable();
  return { http, fixture };
}

describe('ScalableConnection', () => {
  it('erklärt den Weg über das offizielle Programm und fragt nie nach einem Passwort', async () => {
    const { http, fixture } = await page();
    http.expectNone('/api/accounts/s1/scalable');
    (el(fixture, 'connection-badge') as HTMLElement).click();
    await fixture.whenStable();
    expect(text(fixture, 'scalable-safe')).toContain('Handeln ist damit nicht möglich');
    expect(text(fixture, 'scalable-command')).toContain('scalable-abruf.ps1 -Automatisch');
    expect(el(fixture, 'scalable-script')!.getAttribute('href')).toBe('scalable-abruf.ps1');
    expect(el(fixture, 'scalable-connection')!.querySelector('input')).toBeNull();
  });

  it('nennt die Adresse der App nur, wenn das Skript sie nicht selbst findet', () => {
    expect(commandFor('http://localhost:4200', false)).toBe('powershell -ExecutionPolicy Bypass -File .\\scalable-abruf.ps1');
    expect(commandFor('http://nas:8080', true)).toBe('powershell -ExecutionPolicy Bypass -File .\\scalable-abruf.ps1 -Automatisch -App http://nas:8080');
  });

  it('zeigt Stand, Depot und fehlende Käufe, aber nie „Live“', async () => {
    const { http, fixture } = await page(linked());
    http.match('/api/accounts/s1/scalable').forEach((r) => r.flush(status({ newerCount: 2, newestOn: '2026-12-28' })));
    http.expectOne('/api/connections/balances').flush({
      pricesAtUtc: null, eurPrices: {},
      accounts: [{ accountId: 's1', atUtc: '2026-12-29T10:00:00Z', error: null, totalEur: 125.4, withoutPrice: [], items: [{ asset: 'EUR', amount: 125.4, eurPrice: 1, eurValue: 125.4 }], papers: [{ isin: 'IE00B4L5Y983', name: 'Welt-ETF', quantity: 2 }] }],
    });
    await fixture.whenStable();
    expect(text(fixture, 'connection-badge')).toContain('Verbunden');
    expect(text(fixture, 'scalable-newer')).toContain('2 Käufe oder Verkäufe');
    expect(text(fixture, 'live-balance')).toContain('Guthaben');
    expect(text(fixture, 'balance-total')).toBe('125,40 €');
    expect(text(fixture, 'balance-papers')).toContain('1 Wertpapier');
    expect(el(fixture, 'balance-items')).toBeNull();
  });

  it('nennt eine Störung und behält die Verbindung', async () => {
    const { http, fixture } = await page(linked('Die Anmeldung bei Scalable ist abgelaufen.'));
    http.match('/api/accounts/s1/scalable').forEach((r) => r.flush(status({ error: 'x' })));
    await fixture.whenStable();
    expect(text(fixture, 'connection-error')).toContain('abgelaufen');
    expect(text(fixture, 'scalable-connected')).toContain('29.12.2026');
  });
});
