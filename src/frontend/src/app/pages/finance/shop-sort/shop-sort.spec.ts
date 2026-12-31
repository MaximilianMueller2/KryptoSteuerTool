import { ShopSortView } from '../../../core/api/money-ai-api';
import { el, setup, text } from '../../../testing';
import { ShopSort } from './shop-sort';

const URL = '/api/finance/ai/shops';
const view = (extra: Partial<ShopSortView> = {}): ShopSortView => ({ count: 2, provider: 'Gemini', running: false, error: null, instructions: 'Auftrag', data: '1 Quastelwerk\n2 Zwirbelix', mark: 'm1', ...extra });

describe('Unbekannte Läden zuordnen lassen', () => {
  function open(v: ShopSortView) {
    const { http, create } = setup(ShopSort);
    const fixture = create();
    fixture.componentRef.setInput('payments', []);
    fixture.detectChanges();
    http.expectOne(URL).flush(v);
    fixture.detectChanges();
    return { http, fixture };
  }

  it('zeigt genau, was hinausgeht, fragt nur auf Knopfdruck und meldet, wenn die Antworten da sind', () => {
    vi.useFakeTimers();
    const { http, fixture } = open(view());
    const done = vi.fn();
    fixture.componentInstance.sorted.subscribe(done);
    expect(text(fixture, 'sort-data')).toContain('Zwirbelix');
    expect(text(fixture, 'sort')).toContain('2 Läden davon');
    el(fixture, 'sort-start')!.click();
    const post = http.expectOne((r) => r.method === 'POST' && r.url === URL);
    expect(post.request.body).toEqual({ mark: 'm1' });
    post.flush(null);
    http.expectOne(URL).flush(view({ running: true }));
    fixture.detectChanges();
    expect(el(fixture, 'sort-running')).not.toBeNull();
    expect(done).not.toHaveBeenCalled();
    vi.advanceTimersByTime(3_100);
    http.expectOne(URL).flush(view({ count: 0, data: '' }));
    fixture.detectChanges();
    expect(done).toHaveBeenCalledOnce();
    expect(el(fixture, 'sort')).toBeNull();
    vi.useRealTimers();
  });

  it('führt ohne eingeschaltete KI zum Fenster „KI“ und bleibt weg, wenn es nichts zu fragen gibt', () => {
    const { fixture } = open(view({ provider: null }));
    expect(el(fixture, 'sort-start')).toBeNull();
    expect(el(fixture, 'ai-enable')).not.toBeNull();
  });

  it('bleibt ohne offene Läden leer', () => {
    const { fixture } = open(view({ count: 0 }));
    expect((fixture.nativeElement as HTMLElement).textContent?.trim()).toBe('');
  });
});
