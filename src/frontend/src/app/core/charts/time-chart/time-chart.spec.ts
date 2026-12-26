import { Component, signal } from '@angular/core';
import { ComponentFixture } from '@angular/core/testing';
import { el, setup } from '../../../testing';
import { ChartLine, Choice, TimeChart } from './time-chart';

const values = Array.from({ length: 1000 }, (_, i) => i);

@Component({
  imports: [TimeChart],
  template: `<ks-time-chart label="Test" [lines]="lines()" start="2024-01-01" [days]="365" [(choice)]="choice" />`,
})
class Host {
  readonly lines = signal<ChartLine[]>([{ name: 'Kurs', color: 'red', values }, { name: 'Schnitt', color: 'blue', values: values.map((v) => v / 2) }]);
  readonly choice = signal<Choice | null>(null);
}

describe('TimeChart', () => {
  const open = async () => {
    const fixture = setup(Host).create();
    await fixture.whenStable();
    return fixture;
  };
  const span = (f: ComponentFixture<Host>) => ['grip-from', 'grip-to'].map((id) => Number(el(f, id)!.getAttribute('aria-valuenow')));
  const press = async (f: ComponentFixture<Host>, target: Element, key: string, shiftKey = false) => {
    target.dispatchEvent(new KeyboardEvent('keydown', { key, shiftKey, bubbles: true, cancelable: true }));
    await f.whenStable();
  };

  it('blendet Linien über die Legende aus, aber nie die letzte', async () => {
    const f = await open();
    const [price, average] = f.nativeElement.querySelectorAll('[data-testid="line-toggle"]') as NodeListOf<HTMLButtonElement>;
    price.click();
    await f.whenStable();
    expect(price.getAttribute('aria-pressed')).toBe('false');
    expect(f.nativeElement.querySelectorAll('path.line').length).toBe(1);
    average.click();
    await f.whenStable();
    expect(average.getAttribute('aria-pressed')).toBe('true');
    price.click();
    await f.whenStable();
    expect(f.nativeElement.querySelectorAll('path.line').length).toBe(2);
  });

  it('wechselt zwischen festen Zeiträumen und eigenen Daten', async () => {
    const f = await open();
    expect(span(f)).toEqual([634, 999]);
    expect(el(f, 'span-1460')).toBeNull();
    el(f, 'span-all')!.querySelector('button')!.click();
    await f.whenStable();
    expect(span(f)).toEqual([0, 999]);

    el(f, 'span-own')!.click();
    await f.whenStable();
    const set = async (id: string, value: string) => {
      const field = el(f, id) as HTMLInputElement;
      field.value = value;
      field.dispatchEvent(new Event('change'));
      await f.whenStable();
    };
    await set('span-from', '2024-03-01');
    await set('span-to', '2024-06-01');
    expect(span(f)).toEqual([60, 152]);
    await set('span-to', '2031-01-01');
    expect(span(f)).toEqual([60, 152]);
  });

  it('zoomt und verschiebt mit Tastatur, Griffen und Strg+Mausrad', async () => {
    const f = await open();
    const svg = f.nativeElement.querySelector('svg[role="img"]') as SVGElement;
    await press(f, svg, '+');
    expect(span(f)[1] - span(f)[0]).toBeLessThan(365);
    await press(f, svg, 'ArrowLeft', true);
    expect(span(f)[1]).toBeLessThan(999);
    await press(f, svg, '0');
    expect(span(f)).toEqual([634, 999]);

    await press(f, el(f, 'grip-from')!, 'ArrowLeft', true);
    expect(span(f)).toEqual([534, 999]);

    svg.dispatchEvent(new WheelEvent('wheel', { deltaY: -1, cancelable: true }));
    await f.whenStable();
    expect(span(f)).toEqual([534, 999]);
    svg.dispatchEvent(new WheelEvent('wheel', { deltaY: -1, ctrlKey: true, cancelable: true }));
    await f.whenStable();
    expect(span(f)[1] - span(f)[0]).toBe(372);
    svg.dispatchEvent(new Event('dblclick'));
    await f.whenStable();
    expect(span(f)).toEqual([634, 999]);
  });

  it('behält einen eigenen Ausschnitt, wenn neue Daten kommen, und lässt feste Zeiträume mitwandern', async () => {
    const f = await open();
    f.componentInstance.lines.set([{ name: 'Kurs', color: 'red', values: [...values, 1000] }]);
    await f.whenStable();
    expect(span(f)).toEqual([635, 1000]);
    f.componentInstance.choice.set({ span: { from: 10, to: 100 } });
    f.componentInstance.lines.set([{ name: 'Kurs', color: 'red', values: [...values, 1000, 1001] }]);
    await f.whenStable();
    expect(span(f)).toEqual([10, 100]);
  });
});
