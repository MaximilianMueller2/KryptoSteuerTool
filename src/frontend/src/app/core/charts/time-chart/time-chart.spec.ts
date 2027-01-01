import { Component, signal } from '@angular/core';
import { ComponentFixture } from '@angular/core/testing';
import { el, setup } from '../../../testing';
import { ChartLine, Choice, TimeChart, withoutClash } from './time-chart';

const values = Array.from({ length: 1000 }, (_, i) => i);

@Component({
  imports: [TimeChart],
  template: `<ks-time-chart label="Test" [lines]="lines()" start="2024-01-01" [days]="365" [(choice)]="choice" />`,
})
class Host {
  readonly lines = signal<ChartLine[]>([{ name: 'Kurs', color: 'red', values }, { name: 'Schnitt', color: 'blue', values: values.map((v) => v / 2) }]);
  readonly choice = signal<Choice | null>(null);
}

describe('withoutClash', () => {
  const line = (x: number, label: string, anchor = 'middle') => ({ x, label, anchor });
  const labels = (...l: ReturnType<typeof line>[]) => withoutClash(l).map((e) => e.label);

  it('lässt nur Namen weg, die noch an einer anderen Linie stehen', () => {
    expect(labels(line(40, 'Halving'), line(60, 'Halving'), line(200, 'heute'))).toEqual(['', 'Halving', 'heute']);
    expect(labels(line(40, 'Halving'), line(60, 'heute'), line(200, 'Halving'))).toEqual(['', 'heute', 'Halving']);
    expect(labels(line(40, 'heute'), line(60, 'Halving'), line(200, 'Halving'))).toEqual(['heute', '', 'Halving']);
  });

  it('lässt alles stehen, was nebeneinander passt', () => {
    expect(labels(line(40, 'Halving', 'end'), line(60, 'heute', 'start'))).toEqual(['Halving', 'heute']);
  });
});

@Component({
  imports: [TimeChart],
  template: `<ks-time-chart label="Kurs" price="eins" [coin]="coin()" [lines]="lines()" start="2024-01-01" [days]="60" /><ks-time-chart label="Anderer Kurs" price="zwei" [lines]="lines()" start="2024-01-01" [days]="60" /><ks-time-chart label="Index" [lines]="lines()" start="2024-01-01" [days]="60" />`,
})
class PriceHost {
  readonly coin = signal<string | null>(null);
  readonly lines = signal<ChartLine[]>([{ name: 'Kurs', color: 'red', values: values.map((v) => 100 + (v % 7)) }]);
}

describe('Linie und Kerzen', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());
  const open = async () => {
    const { create, http } = setup(PriceHost);
    const fixture = create();
    await fixture.whenStable();
    const choose = async (id: string) => {
      el(fixture, id)!.click();
      await fixture.whenStable();
    };
    return { fixture, http, choose };
  };

  it('bietet Kerzen nur bei Kursen an und schaltet hin und zurück', async () => {
    const { fixture, choose } = await open();
    expect(fixture.nativeElement.querySelectorAll('[data-testid="chart-style"]')).toHaveLength(2);
    expect(el(fixture, 'candles')).toBeNull();
    await choose('style-candles');
    expect(el(fixture, 'candles')!.getAttribute('d')).toContain('M');
    expect(el(fixture, 'candle-note')!.textContent).toContain('Ausschläge innerhalb eines Tages fehlen');
    await choose('style-line');
    expect(el(fixture, 'candles')).toBeNull();
  });

  it('schaltet jede Karte einzeln um und merkt sich das', async () => {
    const { fixture, choose } = await open();
    await choose('style-candles');
    expect(fixture.nativeElement.querySelectorAll('[data-testid="candles"]')).toHaveLength(1);
    expect([...fixture.nativeElement.querySelectorAll('[data-testid="style-candles"]')].map((b) => (b as Element).getAttribute('aria-pressed'))).toEqual(['true', 'false']);
    expect(JSON.parse(localStorage.getItem('ks-price-styles')!)).toEqual({ eins: 'candles' });
  });

  it('holt bei Coins Hoch und Tief erst, wenn Kerzen zu sehen sind', async () => {
    const { fixture, http, choose } = await open();
    fixture.componentInstance.coin.set('BTC');
    await fixture.whenStable();
    http.expectNone('/api/charts/BTC/days');
    await choose('style-candles');
    http.expectOne('/api/charts/BTC/days').flush({ start: '2024-01-01', high: values.map(() => 1.1), low: values.map(() => 0.9), provider: 'Binance', website: 'https://x.example' });
    await fixture.whenStable();
    expect(el(fixture, 'candle-note')!.textContent).toContain('höchsten und tiefsten Kurs');
  });
});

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

  it('zeigt die Zahlen als Tabelle erst auf Knopfdruck', async () => {
    const f = await open();
    expect(f.nativeElement.querySelector('table')).toBeNull();
    el(f, 'table-toggle')!.click();
    await f.whenStable();
    expect(f.nativeElement.querySelector('table')).not.toBeNull();
  });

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

  it('nennt den Betrag auf Höhe des Mauszeigers', async () => {
    const f = await open();
    const svg = f.nativeElement.querySelector('.box svg') as SVGElement;
    const tick = [...svg.querySelectorAll('.tick')].find((t) => t.textContent === '600 $')!;
    const y = Number(tick.getAttribute('y')) - 4;
    const move = async (clientX: number, clientY: number) => {
      svg.dispatchEvent(new MouseEvent('pointermove', { clientX, clientY, bubbles: true }));
      await f.whenStable();
      return el(f, 'level-value');
    };
    const shown = async (x: number) => Number((await move(x, y))!.textContent!.replace(/\D/g, ''));
    expect(Math.abs((await shown(200)) - 600)).toBeLessThanOrEqual(1);
    expect(f.nativeElement.querySelector('.tip')).not.toBeNull();
    // Am rechten Rand weicht das Hinweisfeld dem Schild aus.
    await move(715, 40);
    expect(f.nativeElement.querySelector('.tip.below')).not.toBeNull();
    expect(await move(300, 318)).toBeNull();
    await move(300, y);
    await press(f, svg, 'ArrowLeft');
    expect(el(f, 'level-value')).toBeNull();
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

  it('beschriftet auch zwei Tage mit fast gleichen Werten eindeutig', async () => {
    @Component({
      imports: [TimeChart],
      template: `<ks-time-chart label="Test" [lines]="lines" start="2026-12-25" [spread]="spread()" [format]="exact" [axisFormat]="rough" (shownSpan)="shown.push($event)" />`,
    })
    class Short {
      readonly lines: ChartLine[] = [{ name: 'Wert', color: 'red', values: [7010, 7090] }];
      readonly spread = signal(0);
      readonly shown: unknown[] = [];
      readonly exact = (v: number) => `${v} €`;
      readonly rough = (v: number) => `${Math.round(v / 1000)} Tsd.`;
    }
    const f = setup(Short).create();
    await f.whenStable();
    const labels = () => [...f.nativeElement.querySelectorAll('svg text')].map((t: Element) => t.textContent!.trim());
    const euros = () => labels().filter((l) => l.endsWith('€')).map((l) => parseFloat(l));
    expect(labels().slice(-3)).toEqual(['25.', '26.', 'Dez 2026']);
    expect(euros().length).toBeGreaterThan(2);
    expect(new Set(euros()).size).toBe(euros().length);
    expect(f.componentInstance.shown).toEqual([{ from: 0, to: 1 }]);

    // Mindestens 10 % des Werts auf der Achse: 1 % Anstieg sieht dann nicht wie eine Rallye aus.
    f.componentInstance.spread.set(0.1);
    await f.whenStable();
    expect(Math.max(...euros()) - Math.min(...euros())).toBeGreaterThan(300);
  });

  it('zeichnet Kerzen statt der ersten Linie und Kursbereiche mit Namen, die Achse umfasst beides', () => {
    const fixture = setup(TimeChart).create();
    const set = (name: string, value: unknown) => fixture.componentRef.setInput(name, value);
    set('label', 'Kerzen');
    set('lines', [{ name: 'Kurs', color: 'red', values: Array(28).fill(100) }]);
    set('candles', { every: 7, open: [100, 110, 120, 90], high: [130, 130, 130, 130], low: [80, 80, 80, 80], close: [110, 120, 90, 100] });
    set('boxes', [{ key: 'a', label: 'Tief', color: 'red', from: 10, to: 40, low: 20, high: 60 }, { key: 'b', label: 'Weit weg', color: 'red', from: 90, to: 99, low: 1, high: 2 }]);
    set('last', 50);
    set('log', true);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelectorAll('.line').length).toBe(0);
    expect(host.querySelector('.candle.up')!.getAttribute('d')!.match(/Z/g)!.length).toBe(3);
    expect(host.querySelector('.candle.down')!.getAttribute('d')!.match(/Z/g)!.length).toBe(1);
    expect(host.querySelectorAll('[data-testid="box"]').length).toBe(1);
    expect([...host.querySelectorAll('.name')].map((n) => n.textContent)).toEqual(['Tief']);
    expect([...host.querySelectorAll('.tick')].map((n) => n.textContent)).toContain('20,00 $');
  });

  it('zeigt nach dem Wechsel auf eine Reihe mit anderem Beginn denselben Zeitraum', async () => {
    @Component({ imports: [TimeChart], template: `<ks-time-chart label="Test" [lines]="lines" [start]="start()" />` })
    class Other {
      readonly lines: ChartLine[] = [{ name: 'Kurs', color: 'red', values }];
      readonly start = signal('2024-01-01');
    }
    const f = setup(Other).create();
    await f.whenStable();
    const chart = f.debugElement.children[0].componentInstance as TimeChart;
    chart.choice.set({ span: { from: 100, to: 200 } });
    await f.whenStable();
    f.componentInstance.start.set('2024-01-31');
    await f.whenStable();
    expect(chart.choice()).toEqual({ span: { from: 70, to: 170 } });
    f.componentInstance.start.set('2030-01-01');
    await f.whenStable();
    expect(chart.choice()).toBeNull();
  });
});
