import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { followUp } from './follow-up';

describe('followUp', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  const start = (answers: string[], partial: boolean) => {
    const taken: string[] = [];
    let asked = 0;
    const accept = TestBed.runInInjectionContext(() => followUp<string>((v) => v.endsWith('…'), () => of(answers[Math.min(asked++, answers.length - 1)]), (v) => taken.push(v), partial));
    return { taken, accept, asked: () => asked };
  };

  it('fragt nach, bis die Antwort vollständig ist', () => {
    const t = start(['b…', 'c'], true);
    t.accept('a…');
    vi.advanceTimersByTime(20_000);
    expect(t.taken).toEqual(['a…', 'b…', 'c']);
    expect(t.asked()).toBe(2);
  });

  it('hält Unvollständiges auf Wunsch zurück, gibt aber irgendwann auf', () => {
    const t = start(['b…'], false);
    t.accept('a…');
    vi.advanceTimersByTime(10_000);
    expect(t.taken).toEqual([]);
    vi.advanceTimersByTime(120_000);
    expect(t.taken).toEqual(['b…']);
    expect(t.asked()).toBe(20);
  });

  it('fragt bei einer vollständigen Antwort nicht nach', () => {
    const t = start(['b'], false);
    t.accept('a');
    vi.advanceTimersByTime(10_000);
    expect(t.taken).toEqual(['a']);
    expect(t.asked()).toBe(0);
  });
});
