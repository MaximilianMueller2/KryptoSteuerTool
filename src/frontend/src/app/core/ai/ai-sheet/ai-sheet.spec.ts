import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { NEVER } from 'rxjs';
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
    const close = vi.fn();
    const { http, create } = setup(AiSheet, [{ provide: MatDialogRef, useValue: { close, afterClosed: () => NEVER } }]);
    const fixture = create();
    http.expectOne('/api/ai/providers').flush(list(hasKey, retired));
    http.expectOne('/api/finance/ai').flush(money());
    fixture.detectChanges();
    return { http, fixture, close };
  }
  const click = (f: ComponentFixture<unknown>, id: string, inner = '') => {
    (inner ? el(f, id)!.querySelector<HTMLElement>(inner)! : el(f, id)!).click();
    f.detectChanges();
  };
  const ticked = (f: ComponentFixture<unknown>) => el(f, 'consent-agree')!.querySelector('input')!.checked;

  it('nennt alle Stellen, an denen die KI hilft, mit einem Weg dorthin', () => {
    const { fixture } = open();
    expect([...(fixture.nativeElement as HTMLElement).querySelectorAll('.uses a')].map((a) => a.getAttribute('href'))).toEqual([
      '/markt/krypto/prognose?coin=BTC&ki=offen', '/markt/aktien/prognose?ki=offen', '/markt/rohstoffe/prognose?ki=offen', '/markt/aktien/check', '/markt/aktien/lage/black-swan?ansicht=weltlage',
      '/finanzplan?ansicht=frage', '/finanzplan?ansicht=ungeklaert',
    ]);
  });

  it('führt mit einem Knopf zu den Schritten und schließt sich dafür', () => {
    const { fixture, close } = open();
    expect(el(fixture, 'ai-on')).toBeNull();
    click(fixture, 'ai-start');
    expect(close).toHaveBeenCalledOnce();
  });

  it('erlaubt die eigenen Finanzen nur mit eigenem Häkchen, auch später, und es lässt sich widerrufen', () => {
    const { http, fixture } = open(true);
    expect(ticked(fixture)).toBe(false);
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
    expect(el(fixture, 'ai-start')).not.toBeNull();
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
