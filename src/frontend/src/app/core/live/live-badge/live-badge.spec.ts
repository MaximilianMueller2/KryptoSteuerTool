import { TestBed } from '@angular/core/testing';
import { LiveBadge } from './live-badge';

describe('LiveBadge', () => {
  beforeEach(() => vi.useFakeTimers({ now: new Date(2026, 11, 29, 23, 58, 0) }));
  afterEach(() => vi.useRealTimers());

  it('wechselt erst dann, wenn der Kurs alt wird, und braucht dazwischen keinen Takt', async () => {
    const f = TestBed.createComponent(LiveBadge);
    const text = async () => {
      TestBed.tick();
      await f.whenStable();
      return (f.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ').trim();
    };
    f.componentRef.setInput('atUtc', new Date().toISOString());
    expect(await text()).toBe('Live 23:58:00 Uhr');
    vi.advanceTimersByTime(19_000);
    expect(await text()).toBe('Live 23:58:00 Uhr');
    vi.advanceTimersByTime(1_000);
    expect(await text()).toBe('Kurs von 23:58 Uhr');
    // Nach Mitternacht braucht die Uhrzeit ihren Tag.
    vi.advanceTimersByTime(3 * 60_000);
    expect(await text()).toBe('Kurs von 29.12.2026 23:58 Uhr');
    expect(vi.getTimerCount()).toBe(0);
  });
});
