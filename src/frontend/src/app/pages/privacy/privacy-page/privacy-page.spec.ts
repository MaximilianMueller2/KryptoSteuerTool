import { PrivacyView } from '../../../core/api/privacy-api';
import { FolderMemory } from '../../../core/inbox/folder-memory';
import { el, setup, text } from '../../../testing';
import { PrivacyPage } from './privacy-page';
import { connectionsOf } from './privacy-view';

const view: PrivacyView = {
  stored: [{ group: 'Accounts', count: 2, encrypted: false }, { group: 'Bookings', count: 1234, encrypted: false }, { group: 'Tax', count: 1, encrypted: true }, { group: 'Bank', count: 0, encrypted: true }],
  accesses: [{ accountId: 'a', account: 'Meine Bank', provider: 'bank', sinceUtc: '2026-12-01T00:00:00Z', lastUsedUtc: null }, { accountId: 'a', account: 'Meine Bank', provider: 'bank-setup', sinceUtc: '2026-12-01T00:00:00Z', lastUsedUtc: null }],
  services: ['anthropic', 'neu'], aiConsent: { provider: 'claude', givenAtUtc: '2026-12-01T00:00:00Z' },
};

describe('PrivacyPage', () => {
  function open(answer: PrivacyView = view) {
    const clear = vi.fn(() => Promise.resolve());
    const { http, create } = setup(PrivacyPage, [{ provide: FolderMemory, useValue: { clear } }]);
    const fixture = create();
    http.expectOne('/api/privacy').flush(answer);
    fixture.detectChanges();
    return { http, fixture, clear };
  }

  afterEach(() => vi.restoreAllMocks());

  it('zeigt Gespeichertes und Verbindungen, Leeres aber nicht', () => {
    const { fixture } = open();
    expect(text(fixture, 'stored-Bookings')).toContain('1.234 Buchungen');
    expect(text(fixture, 'stored-Tax')).toContain('verschlüsselt');
    expect(text(fixture, 'stored-Accounts')).not.toContain('verschlüsselt');
    expect(el(fixture, 'stored-Bank')).toBeNull();
    expect(text(fixture, 'privacy-connections')).toContain('Meine Bank · Enable Banking');
    expect(el(fixture, 'export')!.getAttribute('href')).toBe('/api/privacy/export');
  });

  it('nennt jede Verbindung einmal, auch unbekannte Dienste', () => {
    expect(connectionsOf(view).map((c) => c.name)).toEqual(['Meine Bank', 'Claude (Anthropic)', 'neu', 'Eigene Finanzfragen an eine KI']);
  });

  it('widerruft erst nach Rückfrage und erinnert an den Schlüssel beim Anbieter', () => {
    const { http, fixture } = open();
    const ask = vi.spyOn(window, 'confirm').mockReturnValue(false);
    el(fixture, 'revoke')!.click();
    http.expectNone('/api/privacy/revoke');
    ask.mockReturnValue(true);
    el(fixture, 'revoke')!.click();
    http.expectOne('/api/privacy/revoke').flush({ ...view, accesses: [], services: [], aiConsent: null });
    fixture.detectChanges();
    expect(el(fixture, 'no-connections')).not.toBeNull();
    expect(text(fixture, 'revoked')).toContain('in den Einstellungen deiner Börse');
    expect(el(fixture, 'revoke')!.hasAttribute('disabled')).toBe(true);
  });

  it('löscht nur mit dem eingetippten Wort', async () => {
    const { http, fixture, clear } = open();
    await fixture.whenStable();
    const button = el(fixture, 'erase-button') as HTMLButtonElement;
    expect(button.disabled).toBe(true);
    const input = el(fixture, 'erase-word') as HTMLInputElement;
    input.value = 'löschen';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(button.disabled).toBe(false);
    button.click();
    const request = http.expectOne('/api/privacy/erase');
    expect(request.request.body).toEqual({ confirmation: 'LÖSCHEN' });
    request.flush({ detail: 'Datenbank nicht erreichbar' }, { status: 500, statusText: 'Fehler' });
    fixture.detectChanges();
    expect(clear).not.toHaveBeenCalled();
    expect(el(fixture, 'error')).not.toBeNull();
  });
});
