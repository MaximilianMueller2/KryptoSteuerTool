import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { el, setup, text } from '../../testing';
import { Alert } from './alert';

@Component({
  imports: [Alert],
  template: `
    @if (first(); as e) { <ks-alert data-testid="first" (closed)="first.set(null)">{{ e }}</ks-alert> }
    @if (second(); as e) { <ks-alert data-testid="second" (closed)="second.set(null)">{{ e }}<button type="button" (click)="retried.set(true)">Erneut</button></ks-alert> }
  `,
})
class Host {
  readonly first = signal<string | null>(null);
  readonly second = signal<string | null>(null);
  readonly retried = signal(false);
}

describe('Alert', () => {
  const heights: Record<string, number> = { first: 60, second: 40 };
  const shown: string[] = [];
  let height: PropertyDescriptor | undefined;

  beforeEach(() => {
    shown.length = 0;
    height = Object.getOwnPropertyDescriptor(HTMLElement.prototype, 'offsetHeight');
    Object.defineProperty(HTMLElement.prototype, 'offsetHeight', { configurable: true, get(this: HTMLElement) { return heights[this.dataset['testid'] ?? ''] ?? 0; } });
    Object.assign(HTMLElement.prototype, { showPopover(this: HTMLElement) { shown.push(this.dataset['testid']!); } });
  });
  afterEach(() => {
    Object.defineProperty(HTMLElement.prototype, 'offsetHeight', height!);
    delete (HTMLElement.prototype as Partial<HTMLElement>).showPopover;
  });

  const top = (testId: string, fixture: Parameters<typeof el>[0]) => parseFloat(el(fixture, testId)!.style.getPropertyValue('--shift'));

  it('liegt über allem, wird vorgelesen und lässt sich schließen', () => {
    const fixture = setup(Host).create();
    fixture.componentInstance.first.set('Das hat nicht geklappt.');
    fixture.detectChanges();
    TestBed.tick();
    const alert = el(fixture, 'first')!;
    expect(shown).toEqual(['first']);
    expect(alert.getAttribute('popover')).toBe('manual');
    expect(alert.getAttribute('role')).toBe('alert');
    expect(text(fixture, 'first')).toContain('Das hat nicht geklappt.');

    alert.querySelector<HTMLButtonElement>('[data-testid="alert-close"]')!.click();
    fixture.detectChanges();
    expect(el(fixture, 'first')).toBeNull();
  });

  it('stapelt mehrere Meldungen, statt sie übereinander zu legen, und rückt nach', () => {
    const fixture = setup(Host).create();
    fixture.componentInstance.first.set('Eins');
    fixture.detectChanges();
    TestBed.tick();
    fixture.componentInstance.second.set('Zwei');
    fixture.detectChanges();
    TestBed.tick();
    expect(top('first', fixture)).toBe(0);
    expect(top('second', fixture)).toBeGreaterThanOrEqual(60);

    fixture.componentInstance.first.set(null);
    fixture.detectChanges();
    TestBed.tick();
    expect(top('second', fixture)).toBe(0);
  });

  it('nimmt einen eigenen Knopf auf, etwa „Erneut versuchen“', () => {
    const fixture = setup(Host).create();
    fixture.componentInstance.second.set('Zwei');
    fixture.detectChanges();
    el(fixture, 'second')!.querySelector('button')!.click();
    expect(fixture.componentInstance.retried()).toBe(true);
  });
});
