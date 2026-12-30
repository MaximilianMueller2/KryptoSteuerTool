import { TestBed } from '@angular/core/testing';
import { el, setup, text } from '../../../testing';
import { AiProvider } from '../../api/ai-api';
import { AiButton } from '../ai-button/ai-button';
import { AiStore } from '../ai-store';
import { AiSheet } from './ai-sheet';

const list = (...keys: string[]): AiProvider[] => [{ id: 'claude', name: 'Claude', hasKey: keys.includes('claude') }, { id: 'gemini', name: 'Gemini', hasKey: keys.includes('gemini') }];

describe('KI verbinden', () => {
  function open(...keys: string[]) {
    const { http, create } = setup(AiSheet);
    const fixture = create();
    http.expectOne('/api/ai/providers').flush(list(...keys));
    fixture.detectChanges();
    return { http, fixture };
  }

  it('nennt alle Stellen, an denen die KI hilft, mit einem Weg dorthin', () => {
    const { fixture } = open();
    expect([...(fixture.nativeElement as HTMLElement).querySelectorAll('.uses a')].map((a) => a.getAttribute('href'))).toEqual([
      '/markt/krypto/prognose?coin=BTC&ki=offen', '/markt/aktien/prognose?ki=offen', '/markt/rohstoffe/prognose?ki=offen', '/markt/aktien/check', '/markt/aktien/lage/black-swan?ansicht=weltlage', '/finanzplan?ansicht=frage',
    ]);
    expect(text(fixture, 'ai-sheet')).toContain('bis du dort ausdrücklich zustimmst');
  });

  it('nimmt einen Schlüssel an und sagt offenen Seiten Bescheid', async () => {
    const { http, fixture } = open();
    const told = vi.fn();
    TestBed.inject(AiStore).changed.subscribe(told);
    expect(el(fixture, 'ai-key')).toBeNull();
    el(fixture, 'ai-add-gemini')!.click();
    fixture.detectChanges();
    await fixture.whenStable();
    const field = el(fixture, 'ai-key') as HTMLInputElement;
    field.value = 'AIza-erfunden';
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    el(fixture, 'save-key')!.click();
    expect(told).not.toHaveBeenCalled();
    http.expectOne('/api/ai/gemini/key').flush(null);
    fixture.detectChanges();
    expect(told).toHaveBeenCalledTimes(1);
    expect(text(fixture, 'ai-provider-gemini')).toContain('Verbunden');
    expect(text(fixture, 'ai-provider-claude')).not.toContain('Verbunden');
    expect(el(fixture, 'ai-key')).toBeNull();
  });

  it('trennt nur nach Rückfrage', () => {
    const { http, fixture } = open('claude');
    const ask = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    el(fixture, 'ai-remove-claude')!.click();
    http.expectNone('/api/ai/claude/key');
    el(fixture, 'ai-remove-claude')!.click();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/ai/claude/key').flush(null);
    fixture.detectChanges();
    expect(el(fixture, 'ai-add-claude')).not.toBeNull();
    ask.mockRestore();
  });
});

describe('Knopf „KI“ in der Kopfzeile', () => {
  it('sagt, ob und mit wem die App verbunden ist', () => {
    const { http, create } = setup(AiButton);
    const fixture = create();
    fixture.detectChanges();
    const label = () => el(fixture, 'ai-open')!.getAttribute('aria-label');
    const filled = () => el(fixture, 'ai-open')!.classList.contains('on');
    expect([label(), filled()]).toEqual(['KI verbinden', false]);
    http.expectOne('/api/ai/providers').flush(list('claude', 'gemini'));
    fixture.detectChanges();
    expect(label()).toBe('KI: verbunden mit Claude und Gemini');
    expect(filled()).toBe(true);
  });
});
