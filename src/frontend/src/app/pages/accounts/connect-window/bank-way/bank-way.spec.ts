import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { BankStatus } from '../../../../core/api/models';
import { el, setup, text } from '../../../../testing';
import { BankWay, RETURN_URL } from './bank-way';
import { Leave } from './leave';

const tr = { id: 't1', name: 'Trade Republic', type: 'Broker', platform: 'TradeRepublic', country: 'DE', subAccount: null, identifier: 'Depot 123' };
const status = (o: Partial<BankStatus> = {}): BankStatus => ({ configured: false, waiting: false, validUntil: null, lastSyncAtUtc: null, error: null, newerCount: 0, newestOn: null, ...o });
const inDays = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString();
const APP = '7b0f4a52-6b1e-4a6e-9f0c-1f2e3d4c5b6a';

const giro = { ...tr, name: 'Giro', type: 'Bank', platform: 'Sparkasse', identifier: null };

/** Das Fenster mit dem Weg „Bank“; zwei Schritte lagen schon davor. */
async function open(s: BankStatus, account: object = tr, name = 'Trade Republic') {
  const { http, create } = setup(BankWay);
  const fixture = create();
  const failed: (string | null)[] = [];
  fixture.componentInstance.failed.subscribe((f) => failed.push(f));
  fixture.componentRef.setInput('account', account);
  fixture.componentRef.setInput('name', name);
  fixture.componentRef.setInput('before', 2);
  fixture.componentRef.setInput('backable', true);
  await fixture.whenStable();
  answer(http, s);
  await fixture.whenStable();
  const click = async (id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  return { http, fixture, click, failed };
}

const answer = (http: HttpTestingController, s: BankStatus) => http.match('/api/accounts/t1/bank').forEach((r) => r.flush(s));

async function choose(fixture: Awaited<ReturnType<typeof open>>['fixture'], name: string): Promise<void> {
  const picker = el(fixture, 'bank-file') as HTMLInputElement;
  Object.defineProperty(picker, 'files', { value: [{ name, text: () => Promise.resolve('PEM') }], configurable: true });
  Object.defineProperty(picker, 'value', { value: '', writable: true, configurable: true });
  picker.dispatchEvent(new Event('change'));
  await new Promise((r) => setTimeout(r));
  await fixture.whenStable();
}

describe('BankWay', () => {
  it('führt beim ersten Konto Schritt für Schritt bis zum ersten Abruf', async () => {
    const { http, fixture, click, failed } = await open(status());
    expect(text(fixture, 'step-title')).toBe('Beim Bankdienst anmelden');
    expect(text(fixture, 'step-note')).toBe('Schritt 3 von 7');
    expect(text(fixture, 'bank-safe')).toContain('PIN');
    await click('next');
    expect(text(fixture, 'bank-setup')).toContain(RETURN_URL);
    await click('next');
    expect(text(fixture, 'step-title')).toBe('Trade Republic freigeben');
    await click('next');

    await choose(fixture, 'urlaub.pem');
    expect(failed.at(-1)).toContain('Diese Datei passt nicht');
    await choose(fixture, `${APP} (1).pem`);
    expect(text(fixture, 'step-note')).toBe('Schritt 7 von 7');
    await click('bank-start');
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
    expect(text(fixture, 'step-title')).toBe('Trade Republic ist verbunden');
    expect(text(fixture, 'bank-connected')).toContain('gültig bis');
  });

  it('geht Schritte zurück und vom ersten wieder zur Wahl des Wegs', async () => {
    const { fixture, click } = await open(status({ keyKnown: true }));
    let back = 0;
    fixture.componentInstance.back.subscribe(() => back++);
    expect(text(fixture, 'step-title')).toBe('Trade Republic freigeben');
    await click('next');
    await click('back');
    expect(text(fixture, 'step-title')).toBe('Trade Republic freigeben');
    expect(back).toBe(0);
    await click('back');
    expect(back).toBe(1);
  });

  it('bietet nach einer schon verwendeten Adresse eine neue Anmeldung an, statt wieder zur alten zu führen', async () => {
    const { http, fixture, click } = await open(status({ configured: true, validUntil: inDays(5) }));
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

  it('fragt bei einem Bankkonto nach der genauen Bank und behält so lange den Schlüssel', async () => {
    const { http, fixture, click } = await open(status(), giro, 'Sparkasse');
    for (let i = 0; i < 3; i++) await click('next');
    await choose(fixture, `${APP}.pem`);
    await click('bank-start');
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

  it('überspringt die Einrichtung, wenn der Schlüssel schon da ist, und geht direkt zur Bank', async () => {
    const { http, fixture, click } = await open(status({ keyKnown: true, ownReturn: true }));
    const to = vi.spyOn(TestBed.inject(Leave), 'to').mockImplementation(() => undefined);
    expect(text(fixture, 'step-note')).toBe('Schritt 3 von 4');
    expect(text(fixture, 'bank-steps')).toContain('Link accounts');
    expect(el(fixture, 'bank-link')!.getAttribute('href')).toBe('https://enablebanking.com/cp/applications');
    await click('next');
    expect(text(fixture, 'bank-warns')).toContain('dein eigener Rechner');
    expect(el(fixture, 'bank-address')).toBeNull();
    await click('bank-start');
    const start = http.expectOne('/api/accounts/t1/bank/start');
    expect(start.request.body).toEqual({});
    start.flush({ url: 'https://auth.example/start', banks: [], returns: true });
    await fixture.whenStable();
    expect(to).toHaveBeenCalledWith('https://auth.example/start');
    expect(el(fixture, 'bank-confirm')).toBeNull();
  });

  it('sagt nach einer Anmeldung ohne Freigabe genau, was fehlt, und nennt danach die Bank wieder selbst', async () => {
    const { http, fixture, click } = await open(status({ keyKnown: true, unlinked: true, bank: 'Trade Republic' }));
    expect(text(fixture, 'bank-unlinked')).toContain('Es fehlt nur noch die Freigabe');
    expect(el(fixture, 'bank-address')).toBeNull();
    await click('next');
    await click('bank-start');
    expect(http.expectOne('/api/accounts/t1/bank/start').request.body).toEqual({ bank: 'Trade Republic' });
  });

  it('nennt den nächsten Abruf und bietet keinen von Hand an', async () => {
    const { fixture } = await open(status({ configured: true, validUntil: inDays(60), nextFetchAtUtc: '2026-12-30T19:05:00' }), giro);
    expect(text(fixture, 'bank-limit')).toMatch(/Nächster Abruf ab 30\.12\., 19:05.Uhr/);
    expect(text(fixture, 'bank-limit')).toContain('alle acht Stunden');
    expect(text(fixture, 'bank-connection')).not.toContain('Jetzt abrufen');
  });

  it('verspricht keinen Abruf, wenn die Freigabe abgelaufen ist, und sagt sonst, wenn er fällig ist', async () => {
    for (const [days, due] of [[-1, false], [60, true]] as const) {
      TestBed.resetTestingModule();
      const { fixture } = await open(status({ configured: true, validUntil: inDays(days), nextFetchAtUtc: null }), giro);
      expect(text(fixture, 'bank-limit').includes('ist fällig')).toBe(due);
    }
  });

  it('fragt nach dem Erneuern erst wieder ab, wenn acht Stunden um sind', async () => {
    const { http, fixture, click } = await open(status({ configured: true, waiting: true, validUntil: inDays(3) }), giro);
    const address = el(fixture, 'bank-address') as HTMLInputElement;
    address.value = RETURN_URL + '?code=1&state=2';
    address.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    await click('bank-finish');
    http.expectOne('/api/accounts/t1/bank/confirm').flush(status({ configured: true, validUntil: inDays(89), nextFetchAtUtc: inDays(0.2) }));
    http.expectNone('/api/accounts/t1/bank/sync');
  });

  it('bricht nur die neue Anmeldung ab und lässt die bestehende Verbindung in Ruhe', async () => {
    const { http, click } = await open(status({ configured: true, waiting: true, validUntil: inDays(5) }));
    await click('bank-cancel');
    expect(http.expectOne('/api/accounts/t1/bank/login').request.method).toBe('DELETE');
  });

  it('liest den Stand nach jedem Abruf neu', async () => {
    const { http, fixture } = await open(status({ configured: true, validUntil: inDays(60) }), giro);
    TestBed.inject(ConnectionStore).arrived();
    await fixture.whenStable();
    answer(http, status({ configured: true, validUntil: inDays(60), bank: 'Sparkasse Süd' }));
    await fixture.whenStable();
    expect(text(fixture, 'step-title')).toBe('Verbindung zu Sparkasse Süd');
  });
});
