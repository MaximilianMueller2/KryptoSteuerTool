import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AccountsPage } from '../../accounts-page';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { BankStatus } from '../../../../core/api/models';
import { el, setup, text } from '../../../../testing';
import { RETURN_URL } from './bank-connection';
import { Leave } from '../../bank-steps/leave';

const tr = { id: 't1', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE', subAccount: null, identifier: 'Depot 123' };
const status = (o: Partial<BankStatus> = {}): BankStatus => ({ configured: false, waiting: false, validUntil: null, lastSyncAtUtc: null, error: null, newerCount: 0, newestOn: null, ...o });
const inDays = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString();
const APP = '7b0f4a52-6b1e-4a6e-9f0c-1f2e3d4c5b6a';

const giro = { ...tr, name: 'Giro', type: 'Bank', platform: 'Sparkasse', identifier: null };

async function page(connected: boolean, account: object = tr) {
  const { http, create } = setup(AccountsPage);
  if (connected) {
    TestBed.inject(ConnectionStore).reload();
    http.expectOne('/api/connections').flush({
      running: false,
      accounts: [{ accountId: 't1', account: 'Trade Republic', provider: 'bank', bookings: false, live: false, providerName: 'Trade Republic', running: false, lastSyncAtUtc: '2026-12-27T10:00:00Z', error: null, newTransactions: 0 }],
    });
  }
  const fixture = create();
  http.expectOne('/api/accounts').flush([account]);
  await fixture.whenStable();
  const click = async (id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  return { http, fixture, click };
}

/** Karte und Hinweis auf veraltete Daten fragen beide. */
const answer = (http: HttpTestingController, s: BankStatus) => http.match('/api/accounts/t1/bank').forEach((r) => r.flush(s));

async function choose(fixture: Awaited<ReturnType<typeof page>>['fixture'], name: string): Promise<void> {
  const picker = el(fixture, 'bank-file') as HTMLInputElement;
  Object.defineProperty(picker, 'files', { value: [{ name, text: () => Promise.resolve('PEM') }], configurable: true });
  Object.defineProperty(picker, 'value', { value: '', writable: true, configurable: true });
  picker.dispatchEvent(new Event('change'));
  await new Promise((r) => setTimeout(r));
  await fixture.whenStable();
}

describe('BankConnection', () => {
  it('führt vom Schlüssel über die Anmeldung bei der Bank bis zum ersten Abruf', async () => {
    const { http, fixture, click } = await page(false);
    http.expectNone('/api/accounts/t1/bank');
    expect(text(fixture, 'connection-badge')).toContain('Verbinden');
    await click('connection-badge');
    http.expectOne('/api/accounts/t1/bank').flush(status());
    await fixture.whenStable();
    expect(text(fixture, 'bank-safe')).toContain('PIN');
    expect(text(fixture, 'bank-setup')).toContain(RETURN_URL);

    await choose(fixture, 'urlaub.pem');
    http.expectNone('/api/accounts/t1/bank/start');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Diese Datei passt nicht');

    await choose(fixture, `${APP} (1).pem`);
    const start = http.expectOne('/api/accounts/t1/bank/start');
    expect(start.request.body).toEqual({ applicationId: APP, privateKey: 'PEM' });
    start.flush({ url: 'https://auth.example/start' });
    await fixture.whenStable();
    expect(el(fixture, 'bank-login')!.getAttribute('href')).toBe('https://auth.example/start');
    expect(text(fixture, 'bank-confirm')).toContain('Fehlerseite');

    const address = el(fixture, 'bank-address') as HTMLInputElement;
    address.value = ` ${RETURN_URL}?code=1&state=2 `;
    address.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    await click('bank-finish');
    const confirm = http.expectOne('/api/accounts/t1/bank/confirm');
    expect(confirm.request.body).toEqual({ address: `${RETURN_URL}?code=1&state=2` });
    confirm.flush(status({ configured: true, validUntil: inDays(89) }));
    http.expectOne('/api/accounts/t1/bank/sync').flush({});
    await fixture.whenStable();
    expect(text(fixture, 'bank-connected')).toContain('gültig bis');
    expect(el(fixture, 'bank-setup')).toBeNull();
  });

  it('bietet nach einer schon verwendeten Adresse eine neue Anmeldung an, statt wieder zur alten zu führen', async () => {
    const { http, fixture, click } = await page(true);
    answer(http, status({ configured: true, validUntil: inDays(5) }));
    await fixture.whenStable();
    await click('bank-renew');
    http.expectOne('/api/accounts/t1/bank/start').flush({ url: 'https://auth.example/alt' });
    await fixture.whenStable();
    const address = el(fixture, 'bank-address') as HTMLInputElement;
    address.value = `${RETURN_URL}?code=1&state=2`;
    address.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    await click('bank-finish');
    http.expectOne('/api/accounts/t1/bank/confirm').flush({ detail: 'Diese Adresse wurde schon verwendet.' }, { status: 400, statusText: 'Bad Request' });
    answer(http, status({ configured: true, waiting: true, validUntil: inDays(5) }));
    await fixture.whenStable();
    expect(el(fixture, 'bank-login')).toBeNull();
    await click('bank-restart');
    http.expectOne('/api/accounts/t1/bank/start').flush({ url: 'https://auth.example/neu' });
    await fixture.whenStable();
    expect(el(fixture, 'bank-login')!.getAttribute('href')).toBe('https://auth.example/neu');
    expect((el(fixture, 'bank-address') as HTMLInputElement).value).toBe('');
  });

  it('sagt, wenn im Export Bewegungen fehlen, und zeigt das Guthaben mit seinem Datum', async () => {
    const { http, fixture } = await page(true);
    answer(http, status({ configured: true, validUntil: inDays(60), newerCount: 3, newestOn: '2026-12-24' }));
    http.expectOne('/api/connections/balances').flush({
      pricesAtUtc: null, eurPrices: {},
      accounts: [{ accountId: 't1', atUtc: '2026-12-27T10:00:00Z', error: null, totalEur: 250.5, withoutPrice: [], onlyCash: true, items: [{ asset: 'EUR', amount: 250.5, eurPrice: 1, eurValue: 250.5 }] }],
    });
    await fixture.whenStable();

    expect(text(fixture, 'bank-newer')).toContain('3 Bewegungen');
    expect(text(fixture, 'bank-newer')).toContain('24.12.2026');
    expect(text(fixture, 'balance-total')).toBe('250,50 €');
    expect(text(fixture, 'live-balance')).toContain('Guthaben');
    expect(text(fixture, 'live-balance')).toContain('27.12.');
    expect(text(fixture, 'connection-badge')).toContain('Verbunden');
  });

  it('bietet kurz vor Ablauf das Erneuern an und macht nach einem Neuladen dort weiter', async () => {
    const { http, fixture, click } = await page(true);
    answer(http, status({ configured: true, validUntil: inDays(5), waiting: false }));
    await fixture.whenStable();
    await click('bank-renew');
    const start = http.expectOne('/api/accounts/t1/bank/start');
    expect(start.request.body).toEqual({});
    start.flush({ url: 'https://auth.example/neu' });
    await fixture.whenStable();
    expect(el(fixture, 'bank-login')).not.toBeNull();
  });

  it('fragt bei einem Bankkonto nach der genauen Bank und behält so lange den Schlüssel', async () => {
    const { http, fixture } = await page(false, giro);
    answer(http, status());
    await fixture.whenStable();
    expect(el(fixture, 'card-guide')).toBeNull();
    expect((el(fixture, 'account') as HTMLElement).textContent).not.toContain('Trade Republic');

    await choose(fixture, `${APP}.pem`);
    http.expectOne('/api/accounts/t1/bank/start').flush({ url: null, banks: ['Sparkasse Nord', 'Sparkasse Süd'] });
    await fixture.whenStable();
    const pick = fixture.debugElement.query((d) => d.name === 'ks-value-pick');
    expect(pick.componentInstance.values()).toHaveLength(2);
    pick.triggerEventHandler('picked', 'Sparkasse Süd');
    const start = http.expectOne('/api/accounts/t1/bank/start');
    expect(start.request.body).toEqual({ applicationId: APP, privateKey: 'PEM', bank: 'Sparkasse Süd' });
    start.flush({ url: 'https://auth.example/start', banks: [] });
    await fixture.whenStable();
    expect(el(fixture, 'bank-login')).not.toBeNull();
    expect(el(fixture, 'bank-choose')).toBeNull();
  });

  it('überspringt die Schlüsseldatei, wenn schon ein Konto verbunden ist', async () => {
    const { http, fixture, click } = await page(false, giro);
    answer(http, status({ keyKnown: true }));
    await fixture.whenStable();
    expect(el(fixture, 'bank-setup')).toBeNull();
    await click('bank-start');
    expect(http.expectOne('/api/accounts/t1/bank/start').request.body).toEqual({});
  });

  it('nennt den nächsten Abruf und bietet keinen von Hand an', async () => {
    const { http, fixture } = await page(true, giro);
    answer(http, status({ configured: true, validUntil: inDays(60), nextFetchAtUtc: '2026-12-30T19:05:00' }));
    await fixture.whenStable();
    expect(text(fixture, 'bank-limit')).toMatch(/Nächster Abruf ab 30\.12\., 19:05.Uhr/);
    expect(text(fixture, 'bank-limit')).toContain('alle acht Stunden');
    expect((el(fixture, 'bank-connection') as HTMLElement).textContent).not.toContain('Jetzt abrufen');
  });

  it('verspricht keinen Abruf, wenn die Freigabe abgelaufen ist, und sagt sonst, wenn er fällig ist', async () => {
    for (const [days, due] of [[-1, false], [60, true]] as const) {
      TestBed.resetTestingModule();
      const { http, fixture } = await page(true, giro);
      answer(http, status({ configured: true, validUntil: inDays(days), nextFetchAtUtc: null }));
      await fixture.whenStable();
      expect(text(fixture, 'bank-limit').includes('ist fällig')).toBe(due);
    }
  });

  it('fragt nach dem Erneuern erst wieder ab, wenn acht Stunden um sind', async () => {
    const { http, fixture, click } = await page(true, giro);
    answer(http, status({ configured: true, waiting: true, validUntil: inDays(3) }));
    await fixture.whenStable();
    const address = el(fixture, 'bank-address') as HTMLInputElement;
    address.value = RETURN_URL + '?code=1&state=2';
    address.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    await click('bank-finish');
    http.expectOne('/api/accounts/t1/bank/confirm').flush(status({ configured: true, validUntil: inDays(89), nextFetchAtUtc: inDays(0.2) }));
    http.expectNone('/api/accounts/t1/bank/sync');
  });

  it('zeigt die letzten Umsätze erst auf Wunsch', async () => {
    const { http, fixture } = await page(true, giro);
    answer(http, status({ configured: true, validUntil: inDays(60), bank: 'Sparkasse Süd' }));
    await fixture.whenStable();
    http.expectNone('/api/accounts/t1/bank/moves');
    const list = el(fixture, 'bank-moves') as HTMLDetailsElement;
    list.open = true;
    list.dispatchEvent(new Event('toggle'));
    http.expectOne('/api/accounts/t1/bank/moves').flush([{ day: '2026-12-24', amount: -12.3, currency: 'EUR', name: 'Laden', purpose: 'Einkauf', kind: null }]);
    await fixture.whenStable();
    expect(text(fixture, 'bank-moves')).toMatch(/24\.12\..*Laden.*Einkauf.*-12,30.€/);
  });

  it('geht nach einem Klick direkt zur Bank, wenn der Browser von selbst zurückfindet', async () => {
    const { http, fixture, click } = await page(false);
    await click('connection-badge');
    const to = vi.spyOn(TestBed.inject(Leave), 'to').mockImplementation(() => undefined);
    answer(http, status({ keyKnown: true, ownReturn: true }));
    await fixture.whenStable();
    expect(text(fixture, 'bank-steps')).toContain('Link accounts');
    expect(text(fixture, 'bank-steps')).toContain('Trade Republic');
    expect(text(fixture, 'bank-warns')).toContain('dein eigener Rechner');
    expect(el(fixture, 'bank-address')).toBeNull();
    await click('bank-start');
    http.expectOne('/api/accounts/t1/bank/start').flush({ url: 'https://auth.example/start', banks: [], returns: true });
    await fixture.whenStable();
    expect(to).toHaveBeenCalledWith('https://auth.example/start');
    expect(el(fixture, 'bank-confirm')).toBeNull();
  });

  it('sagt nach einer Anmeldung ohne Freigabe genau, was fehlt, statt nach einer Adresse zu fragen', async () => {
    const { http, fixture, click } = await page(false);
    await click('connection-badge');
    answer(http, status({ keyKnown: true, unlinked: true, bank: 'Trade Republic' }));
    await fixture.whenStable();
    expect(text(fixture, 'bank-unlinked')).toContain('Es fehlt nur noch die Freigabe');
    expect(el(fixture, 'bank-link')!.getAttribute('href')).toBe('https://enablebanking.com/cp/applications');
    expect(el(fixture, 'bank-address')).toBeNull();
  });

  it('bricht nur die neue Anmeldung ab und lässt die bestehende Verbindung in Ruhe', async () => {
    const { http, fixture, click } = await page(true);
    answer(http, status({ configured: true, waiting: true, validUntil: inDays(5) }));
    await fixture.whenStable();
    await click('bank-cancel');
    expect(http.expectOne('/api/accounts/t1/bank/login').request.method).toBe('DELETE');
  });
});
