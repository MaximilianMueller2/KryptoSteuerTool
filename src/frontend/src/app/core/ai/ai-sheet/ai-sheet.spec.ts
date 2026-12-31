import { ComponentFixture, TestBed } from '@angular/core/testing';
import { el, setup, text } from '../../../testing';
import { AiProvider } from '../../api/ai-api';
import { AiConsent } from '../../api/money-ai-api';
import { AiButton } from '../ai-button/ai-button';
import { AiStore } from '../ai-store';
import { AiSheet } from './ai-sheet';

const list = (hasKey: boolean, retired = false): AiProvider[] => [{ id: 'gemini', name: 'Gemini', hasKey, retired: false }, ...(retired ? [{ id: 'claude' as const, name: 'Claude', hasKey: true, retired: true }] : [])];
const money = (consent: AiConsent | null = null) => ({ providers: [], terms: 4, consent, running: false, error: null, answers: [] });
const given: AiConsent = { provider: 'gemini', version: 4, givenAtUtc: '2026-12-31T10:00:00Z' };

describe('Fenster „KI“', () => {
  function open(hasKey = false, retired = false) {
    const { http, create } = setup(AiSheet);
    const fixture = create();
    http.expectOne('/api/ai/providers').flush(list(hasKey, retired));
    http.expectOne('/api/finance/ai').flush(money());
    fixture.detectChanges();
    return { http, fixture };
  }
  const click = (f: ComponentFixture<unknown>, id: string, inner = '') => {
    (inner ? el(f, id)!.querySelector<HTMLElement>(inner)! : el(f, id)!).click();
    f.detectChanges();
  };
  async function enterKey(f: ComponentFixture<unknown>, key: string) {
    await f.whenStable();
    const field = el(f, 'ai-key') as HTMLInputElement;
    field.value = key;
    field.dispatchEvent(new Event('input'));
    f.detectChanges();
    click(f, 'save-key');
  }
  const ticked = (f: ComponentFixture<unknown>) => el(f, 'consent-agree')!.querySelector('input')!.checked;

  it('nennt alle Stellen, an denen die KI hilft, mit einem Weg dorthin', () => {
    const { fixture } = open();
    expect([...(fixture.nativeElement as HTMLElement).querySelectorAll('.uses a')].map((a) => a.getAttribute('href'))).toEqual([
      '/markt/krypto/prognose?coin=BTC&ki=offen', '/markt/aktien/prognose?ki=offen', '/markt/rohstoffe/prognose?ki=offen', '/markt/aktien/check', '/markt/aktien/lage/black-swan?ansicht=weltlage',
      '/finanzplan?ansicht=frage', '/finanzplan?ansicht=ungeklaert',
    ]);
  });

  it('schaltet mit einem Knopf alles ein: Schlüssel und, nur mit eigenem Häkchen, die eigenen Finanzen', async () => {
    const { http, fixture } = open();
    const told = vi.fn();
    TestBed.inject(AiStore).changed.subscribe(told);
    expect(ticked(fixture)).toBe(false);
    expect(text(fixture, 'consent-keeps')).toContain('Google');
    click(fixture, 'consent-agree', 'input');
    await enterKey(fixture, 'AIza-erfunden');
    expect(text(fixture, 'ai-sheet')).not.toContain('Eingeschaltet');
    http.expectNone('/api/finance/ai/consent');
    http.expectOne((r) => r.method === 'PUT' && r.url === '/api/ai/gemini/key').flush(null);
    http.expectOne('/api/finance/ai').flush(money());
    const put = http.expectOne('/api/finance/ai/consent');
    expect(put.request.body).toEqual({ provider: 'gemini', terms: 4, agreed: true });
    put.flush(null);
    http.expectOne('/api/finance/ai').flush(money(given));
    fixture.detectChanges();
    expect(text(fixture, 'ai-on')).toContain('Gemini');
    expect(text(fixture, 'ai-finance-on')).toContain('31.12.2026');
    expect(told).toHaveBeenCalledTimes(2);
  });

  it('lässt die eigenen Finanzen ohne Häkchen aus; später geht es mit einem Klick, und es lässt sich widerrufen', async () => {
    const { http, fixture } = open();
    await enterKey(fixture, 'AIza-erfunden');
    http.expectOne('/api/ai/gemini/key').flush(null);
    http.expectOne('/api/finance/ai').flush(money());
    http.expectNone('/api/finance/ai/consent');
    fixture.detectChanges();
    expect((el(fixture, 'ai-agree') as HTMLButtonElement).disabled).toBe(true);
    click(fixture, 'consent-agree', 'input');
    click(fixture, 'ai-agree');
    http.expectOne('/api/finance/ai/consent').flush(null);
    http.expectOne('/api/finance/ai').flush(money(given));
    fixture.detectChanges();

    const ask = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    click(fixture, 'ai-revoke');
    http.expectNone('/api/finance/ai/consent');
    click(fixture, 'ai-revoke');
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/finance/ai/consent').flush(null);
    http.expectOne('/api/finance/ai').flush(money());
    fixture.detectChanges();
    expect(ticked(fixture)).toBe(false);
    ask.mockRestore();
  });

  it('meldet einen abgelehnten Schlüssel und bleibt aus', async () => {
    const { http, fixture } = open();
    click(fixture, 'consent-agree', 'input');
    await enterKey(fixture, 'falsch');
    http.expectOne('/api/ai/gemini/key').flush({ detail: 'Nicht angenommen.' }, { status: 400, statusText: 'x' });
    fixture.detectChanges();
    expect(text(fixture, 'key-error')).toContain('Nicht angenommen.');
    http.expectNone('/api/finance/ai/consent');
    expect(el(fixture, 'ai-on')).toBeNull();
  });

  it('zeigt den genauen Text erst auf Wunsch', () => {
    const { http, fixture } = open(true);
    http.expectNone('/api/finance/ai/input');
    const details = el(fixture, 'consent-details') as HTMLDetailsElement;
    details.open = true;
    details.dispatchEvent(new Event('toggle'));
    http.expectOne('/api/finance/ai/input').flush({ instructions: 'Auftrag', data: 'Einkommen: 2.300 €', mark: 'm', refreshing: false });
    fixture.detectChanges();
    expect(text(fixture, 'consent-data')).toContain('2.300 €');
  });

  it('schaltet die KI nur nach Rückfrage aus', () => {
    const { http, fixture } = open(true);
    const ask = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    click(fixture, 'ai-remove');
    http.expectNone('/api/ai/gemini/key');
    click(fixture, 'ai-remove');
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/ai/gemini/key').flush(null);
    http.expectOne('/api/finance/ai').flush(money());
    fixture.detectChanges();
    expect(TestBed.inject(AiStore).active()).toBeNull();
    expect(el(fixture, 'save-key')).not.toBeNull();
    ask.mockRestore();
  });

  it('nutzt einen früheren Schlüssel für Claude nicht mehr und lässt ihn entfernen', () => {
    const { http, fixture } = open(false, true);
    expect(TestBed.inject(AiStore).active()).toBeNull();
    expect(text(fixture, 'ai-retired')).toContain('Claude');
    const ask = vi.spyOn(window, 'confirm').mockReturnValue(true);
    click(fixture, 'ai-remove-retired');
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/ai/claude/key').flush(null);
    http.expectOne('/api/finance/ai').flush(money());
    fixture.detectChanges();
    expect(el(fixture, 'ai-retired')).toBeNull();
    ask.mockRestore();
  });
});

describe('Knopf „KI“ in der Kopfzeile', () => {
  it('sagt, ob die KI eingeschaltet ist', () => {
    const { http, create } = setup(AiButton);
    const fixture = create();
    fixture.detectChanges();
    const label = () => el(fixture, 'ai-open')!.getAttribute('aria-label');
    const filled = () => el(fixture, 'ai-open')!.classList.contains('on');
    expect([label(), filled()]).toEqual(['KI einschalten', false]);
    http.expectOne('/api/ai/providers').flush(list(true, true));
    fixture.detectChanges();
    expect(label()).toBe('KI: eingeschaltet, Gemini');
    expect(filled()).toBe(true);
  });
});
