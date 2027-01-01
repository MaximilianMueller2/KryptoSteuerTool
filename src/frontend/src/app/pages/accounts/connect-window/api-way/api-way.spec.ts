import { ConnectionStatus } from '../../../../core/api/models';
import { el, setup, text } from '../../../../testing';
import { apiOf } from '../../account-catalog';
import { ApiWay } from './api-way';

const field = (name: string, label: string, secret = true) => ({ name, label, secret, lines: false });
const fields = [field('apiKey', 'API-Key', false), field('secret', 'Secret'), field('passphrase', 'Passphrase')];
const status = (configured: boolean, o: Partial<ConnectionStatus> = {}): ConnectionStatus => ({ configured, accountType: configured ? 'uta' : null, warnings: configured ? ['Schreibrecht aktiv'] : [], lastSyncAtUtc: null, lastSyncSummary: null, fields, ...o });
const syncResult = {
  import: { rowsRead: 10, new: 8, duplicates: 2, needsReview: 0, errors: [], unknownTypes: [], warnings: [] },
  failedSections: ['Earn'], warnings: ['Hinweis'],
  balanceMismatches: [{ symbol: 'USDT', exchangeBalance: 100, computedHolding: 90, difference: 10 }], balanceCheckSkipped: null,
};
const URL = '/api/accounts/b1/bitget';

async function open(s: ConnectionStatus) {
  const { http, create } = setup(ApiWay);
  const fixture = create();
  const failed: (string | null)[] = [];
  fixture.componentInstance.failed.subscribe((f) => failed.push(f));
  fixture.componentRef.setInput('account', { id: 'b1', name: 'Bitget', type: 'Exchange', platform: 'Bitget', country: 'SC', subAccount: null });
  fixture.componentRef.setInput('name', 'Bitget');
  fixture.componentRef.setInput('access', apiOf('Bitget'));
  await fixture.whenStable();
  http.expectOne(URL).flush(s);
  await fixture.whenStable();
  const click = async (id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  const type = async (id: string, value: string) => {
    const input = el(fixture, id) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  return { http, fixture, click, type, failed };
}

describe('ApiWay', () => {
  it('führt vom Anlegen des Schlüssels zu den Buchungen und behält nichts im Formular', async () => {
    const { http, fixture, click, type } = await open(status(false));
    expect(text(fixture, 'step-title')).toBe('Schlüssel bei Bitget anlegen');
    expect(text(fixture, 'key-steps')).toContain('nur Leserechte');
    expect(text(fixture, 'no-login')).toContain('Passwort braucht die App nie');
    await click('next');
    expect((el(fixture, 'save-key') as HTMLButtonElement).disabled).toBe(true);
    await type('api-key', 'k');
    await type('secret', 's');
    await type('passphrase', 'p');
    await click('save-key');
    const put = http.expectOne((r) => r.method === 'PUT' && r.url === URL);
    expect(put.request.body).toEqual({ apiKey: 'k', secret: 's', passphrase: 'p' });
    put.flush(status(true));
    await fixture.whenStable();
    expect(el(fixture, 'api-key')).toBeNull();
    // Holt die Buchungen gleich mit.
    http.expectOne(`${URL}/sync`).flush(syncResult);
    http.expectOne(URL).flush(status(true));
    await fixture.whenStable();
    expect(text(fixture, 'step-title')).toBe('Bitget ist verbunden');
    expect(text(fixture, 'configured')).toContain('Unified Trading Account');
    expect(text(fixture, 'key-warning')).toContain('Schreibrecht');
    expect(text(fixture, 'sync-result')).toContain('8');
    expect(text(fixture, 'failed-sections')).toContain('Earn');
    expect(text(fixture, 'mismatches')).toContain('USDT');
  });

  it('fragt nur nach den Angaben, die die Börse braucht, und zeigt für mehrzeilige ein großes Feld', async () => {
    const { fixture, click } = await open(status(false, { fields: [fields[0], { ...field('secret', 'Privater Schlüssel'), lines: true }] }));
    await click('next');
    expect(el(fixture, 'passphrase')).toBeNull();
    expect(el(fixture, 'secret')!.tagName).toBe('TEXTAREA');
    expect(text(fixture, 'api-connection')).toContain('Privater Schlüssel');
  });

  it('nennt den Grund, wenn der Abruf scheitert', async () => {
    const { http, fixture, click, failed } = await open(status(true));
    await click('sync');
    http.expectOne(`${URL}/sync`).flush({ detail: 'Bitget lehnt den Key ab.' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(failed.at(-1)).toContain('lehnt');
  });
});
