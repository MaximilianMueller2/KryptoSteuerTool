import { TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { el, setup, text } from '../../../testing';
import { AiStore } from '../ai-store';
import { AiSetup } from './ai-setup';

const money = { providers: [], terms: 4, consent: null, running: false, error: null, answers: [] };

async function open() {
  const close = vi.fn();
  const { http, create } = setup(AiSetup, [{ provide: MatDialogRef, useValue: { close } }]);
  const store = TestBed.inject(AiStore);
  store.providers.set([{ id: 'gemini', name: 'Gemini', hasKey: false, retired: false }]);
  const told = vi.fn();
  store.changed.subscribe(told);
  const fixture = create();
  await fixture.whenStable();
  const click = async (id: string, inner = '') => {
    (inner ? el(fixture, id)!.querySelector<HTMLElement>(inner)! : el(fixture, id)!).click();
    await fixture.whenStable();
  };
  /** Bis zur Frage nach den eigenen Finanzen. */
  const key = async () => {
    await click('next');
    const field = el(fixture, 'access-value') as HTMLInputElement;
    field.value = 'AIza-erfunden';
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    await click('access-save');
    return http.expectOne((r) => r.method === 'PUT' && r.url === '/api/ai/gemini/key');
  };
  return { http, fixture, close, store, told, click, key };
}

describe('KI einschalten', () => {
  it('führt in drei Schritten und willigt nur mit eigenem Häkchen in die eigenen Finanzen ein', async () => {
    const { http, fixture, close, store, told, click, key } = await open();
    expect(text(fixture, 'step-note')).toBe('Schritt 1 von 3');
    expect(text(fixture, 'ai-setup')).toContain('rechnet Google ab');
    (await key()).flush(null);
    await fixture.whenStable();
    expect(store.active()?.id).toBe('gemini');
    expect(text(fixture, 'step-note')).toBe('Schritt 3 von 3');
    expect(el(fixture, 'consent-agree')!.querySelector('input')!.checked).toBe(false);
    expect((el(fixture, 'ai-agree') as HTMLButtonElement).disabled).toBe(true);
    expect(text(fixture, 'consent-keeps')).toContain('Google');
    await click('consent-agree', 'input');
    await click('ai-agree');
    http.expectOne('/api/finance/ai').flush(money);
    const put = http.expectOne('/api/finance/ai/consent');
    expect(put.request.body).toEqual({ provider: 'gemini', terms: 4, agreed: true });
    put.flush(null);
    await fixture.whenStable();
    expect(text(fixture, 'ai-done')).toContain('auch bei deinen eigenen Finanzen');
    expect(told).toHaveBeenCalledTimes(2);
    await click('done');
    expect(close).toHaveBeenCalledOnce();
  });

  it('lässt die eigenen Finanzen mit einem Klick außen vor', async () => {
    const { http, fixture, click, key } = await open();
    (await key()).flush(null);
    await fixture.whenStable();
    await click('ai-markets-only');
    http.expectNone('/api/finance/ai/consent');
    expect(text(fixture, 'ai-done')).toContain('bleiben außen vor');
  });

  it('meldet einen abgelehnten Schlüssel und bleibt aus', async () => {
    const { fixture, store, key } = await open();
    (await key()).flush({ detail: 'Nicht angenommen.' }, { status: 400, statusText: 'x' });
    await fixture.whenStable();
    expect(text(fixture, 'access-error')).toContain('Nicht angenommen.');
    expect(store.active()).toBeNull();
    expect(el(fixture, 'ai-agree')).toBeNull();
  });
});
