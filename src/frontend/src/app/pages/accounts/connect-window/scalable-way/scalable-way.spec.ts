import { TestBed } from '@angular/core/testing';
import { ScalableStatus } from '../../../../core/api/models';
import { ConnectionStore } from '../../../../core/stores/connection-store';
import { el, setup, text } from '../../../../testing';
import { ScalableWay } from './scalable-way';
import { SCRIPT_FILE, scriptFor } from './script-file';

const depot = { id: '11111111-2222-3333-4444-555555555555', name: 'Depot', type: 'Broker', platform: 'Scalable', country: 'DE', subAccount: null, identifier: 'D 1' };
const status = (o: Partial<ScalableStatus> = {}): ScalableStatus => ({ configured: true, lastSyncAtUtc: '2026-12-29T10:00:00Z', standingAtUtc: '2026-12-29T10:00:00Z', error: null, newerCount: 0, newestOn: null, ...o });
const linked = { running: false, accounts: [{ accountId: depot.id, account: 'Depot', provider: 'scalable', bookings: false, live: false, providerName: 'Scalable Capital', running: false, lastSyncAtUtc: '2026-12-29T10:00:00Z', error: null, newTransactions: 0 }] };
const URL_OF = `/api/accounts/${depot.id}/scalable`;

async function open(agent: string, connected = false) {
  vi.spyOn(window.navigator, 'userAgent', 'get').mockReturnValue(agent);
  const { http, create } = setup(ScalableWay);
  if (connected) {
    TestBed.inject(ConnectionStore).reload();
    http.expectOne('/api/connections').flush(linked);
  }
  const fixture = create();
  fixture.componentRef.setInput('account', depot);
  fixture.componentRef.setInput('name', 'Scalable Capital');
  await fixture.whenStable();
  return { http, fixture };
}

describe('ScalableWay', () => {
  afterEach(() => vi.restoreAllMocks());

  it('braucht nur eine Datei zum Doppelklicken und zeigt den Erfolg von selbst', async () => {
    const { http, fixture } = await open('Mozilla/5.0 (Windows NT 10.0; Win64; x64)');
    expect(text(fixture, 'scalable-safe')).toContain('Handeln ist damit nicht möglich');
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    (window.URL as unknown as { createObjectURL: () => string }).createObjectURL ??= () => 'blob:x';
    vi.spyOn(window.URL, 'createObjectURL').mockReturnValue('blob:x');
    (el(fixture, 'scalable-script') as HTMLElement).click();
    await fixture.whenStable();
    expect(click).toHaveBeenCalled();
    expect(text(fixture, 'scalable-run')).toContain(SCRIPT_FILE);
    expect(text(fixture, 'scalable-run')).not.toMatch(/PowerShell|Terminal|Befehl/);
    expect(el(fixture, 'scalable-connection')!.querySelector('input')).toBeNull();

    TestBed.inject(ConnectionStore).reload();
    http.expectOne('/api/connections').flush(linked);
    await fixture.whenStable();
    http.match(URL_OF).forEach((r) => r.flush(status()));
    await fixture.whenStable();
    expect(text(fixture, 'step-title')).toBe('Scalable ist verbunden');
    expect(text(fixture, 'scalable-connected')).toContain('29.12.2026');
  });

  it('sagt auf dem Handy, wo es geht, und bietet die Datei mit den Buchungen an', async () => {
    const { fixture } = await open('Mozilla/5.0 (iPhone; CPU iPhone OS 19_0 like Mac OS X)');
    expect(text(fixture, 'step-title')).toContain('Windows-Rechner');
    let file = 0;
    fixture.componentInstance.toFile.subscribe(() => file++);
    (el(fixture, 'to-file') as HTMLElement).click();
    expect(file).toBe(1);
  });

  it('führt zum erneuten Anmelden zur selben Datei', async () => {
    const { http, fixture } = await open('Windows', true);
    http.match(URL_OF).forEach((r) => r.flush(status({ error: 'abgelaufen' })));
    await fixture.whenStable();
    (el(fixture, 'scalable-again') as HTMLElement).click();
    await fixture.whenStable();
    expect(el(fixture, 'scalable-script')).not.toBeNull();
  });

  it('schreibt Adresse und Konto in die Datei und nutzt Zeilenenden wie unter Windows', () => {
    const local = scriptFor('http://localhost:4200', depot.id);
    expect(local).toContain('set "APP=http://127.0.0.1:4200"');
    expect(local).toContain(`-KontoId ${depot.id}`);
    expect(local.replaceAll('\r\n', '')).not.toContain('\n');
    expect(scriptFor('http://nas:8080', depot.id)).toContain('set "APP=http://nas:8080"');
  });
});
