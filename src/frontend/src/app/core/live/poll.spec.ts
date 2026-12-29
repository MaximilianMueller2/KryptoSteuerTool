import { TestBed } from '@angular/core/testing';
import { NEVER, of, throwError } from 'rxjs';
import { poll } from './poll';

describe('poll', () => {
  let state: DocumentVisibilityState;
  beforeEach(() => {
    vi.useFakeTimers();
    state = 'visible';
    vi.spyOn(document, 'visibilityState', 'get').mockImplementation(() => state);
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
  });
  const show = (next: DocumentVisibilityState) => {
    state = next;
    document.dispatchEvent(new Event('visibilitychange'));
  };

  it('fragt in festem Abstand, auch nach einem Fehler', () => {
    const answers = [of(1), throwError(() => new Error('x')), of(3)];
    const seen: number[] = [];
    TestBed.runInInjectionContext(() => poll(1000, () => answers.shift() ?? null, (v) => seen.push(v)));
    vi.advanceTimersByTime(3500);
    expect(seen).toEqual([1, 3]);
  });

  it('ruht in einem verborgenen Fenster ganz und fragt beim Zurückkehren sofort', () => {
    let asked = 0;
    TestBed.runInInjectionContext(() => poll(1000, () => of(asked++), () => undefined));
    show('hidden');
    vi.advanceTimersByTime(60_000);
    expect(asked).toBe(0);
    expect(vi.getTimerCount()).toBe(0);
    show('visible');
    expect(asked).toBe(1);
    vi.advanceTimersByTime(1000);
    expect(asked).toBe(2);
  });

  it('wartet auf die Antwort und hört mit der Komponente auf', () => {
    let asked = 0;
    TestBed.runInInjectionContext(() => poll(1000, () => (asked++, NEVER), () => undefined));
    vi.advanceTimersByTime(5000);
    expect(asked).toBe(1);

    TestBed.resetTestingModule();
    TestBed.runInInjectionContext(() => poll(1000, () => of(asked++), () => undefined));
    show('hidden');
    vi.advanceTimersByTime(1000);
    TestBed.resetTestingModule();
    show('visible');
    vi.advanceTimersByTime(5000);
    expect(asked).toBe(1);
  });
});
