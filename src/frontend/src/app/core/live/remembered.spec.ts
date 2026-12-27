import { TestBed } from '@angular/core/testing';
import { remembered } from './remembered';

describe('letzter Stand einer Seite', () => {
  it('steht beim nächsten Besuch sofort wieder da, je Schlüssel für sich', () => {
    const first = TestBed.runInInjectionContext(() => remembered<number>('a'));
    expect(first()).toBeNull();
    first.set(7);
    TestBed.tick();
    expect(TestBed.runInInjectionContext(() => remembered<number>('a'))()).toBe(7);
    expect(TestBed.runInInjectionContext(() => remembered<number>('b'))()).toBeNull();
  });
});
