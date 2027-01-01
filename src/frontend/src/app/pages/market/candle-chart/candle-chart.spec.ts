import { ComponentFixture, TestBed } from '@angular/core/testing';
import { chartView, patternOf } from '../testing';
import { theories } from '../chart-theories';
import { CandleChart, Layer } from './candle-chart';

describe('CandleChart', () => {
  const create = async (layers: Layer[], change: Parameters<typeof chartView>[0] = {}) => {
    const fixture = TestBed.createComponent(CandleChart);
    fixture.componentRef.setInput('view', chartView(change));
    fixture.componentRef.setInput('label', 'Bitcoin');
    fixture.componentRef.setInput('layers', new Set(layers));
    await fixture.whenStable();
    return fixture;
  };
  const count = (f: ComponentFixture<unknown>, id: string) => f.nativeElement.querySelectorAll(`[data-testid="${id}"]`).length;
  const names = (f: ComponentFixture<unknown>) => [...f.nativeElement.querySelectorAll('text.name')].map((t: Element) => t.textContent!.replace('\u00a0', ' '));

  it('zeichnet nur die gewählten Ebenen', async () => {
    const f = await create([]);
    expect(f.nativeElement.querySelector('[data-testid="candles-up"]').getAttribute('d')).toMatch(/^M/);
    expect(['zone', 'level', 'shape', 'signal'].map((id) => count(f, id))).toEqual([0, 0, 0, 0]);

    f.componentRef.setInput('layers', new Set<Layer>(['zones', 'levels', 'patterns', 'signals', 'structure']));
    await f.whenStable();
    expect(['zone', 'level', 'shape', 'signal'].map((id) => count(f, id))).toEqual([1, 1, 1, 1]);
    expect(names(f)).toContain('Double Bottom');
    expect(names(f)).toContain('HH');
  });

  it('zeigt auf Wunsch nur die Schlusskurse als Linie und behält die Ebenen', async () => {
    localStorage.clear();
    const f = await create(['zones']);
    f.nativeElement.querySelector('[data-testid="style-line"] button').click();
    await f.whenStable();
    expect([count(f, 'candles-up'), count(f, 'close-line'), count(f, 'zone')]).toEqual([0, 1, 1]);
    f.nativeElement.querySelector('[data-testid="style-candles"] button').click();
    await f.whenStable();
    expect([count(f, 'candles-up'), count(f, 'close-line')]).toEqual([1, 0]);
    localStorage.clear();
  });

  it('zeigt abgeschlossene Muster nur auf Wunsch', async () => {
    expect(count(await create(['patterns']), 'shape')).toBe(1);
    expect(count(await create(['patterns', 'past']), 'shape')).toBe(2);
  });

  it('hebt das gewählte Muster mit Ziel und Stopp hervor', async () => {
    const f = await create([]);
    f.componentRef.setInput('selected', patternOf());
    await f.whenStable();
    expect(f.nativeElement.querySelectorAll('.shape.strong').length).toBe(1);
    expect(names(f)).toEqual(expect.arrayContaining(['Ziel 120 $', 'Stopp 105 $']));
  });

  it('führt vom Kurs zum Ziel jeder Theorie, wartende gestrichelt über den Auslöser', async () => {
    const f = await create([], { zones: [], patterns: [patternOf(), patternOf({ id: 'DoubleTop', up: false, state: 'Forming', entry: null, trigger: 104, stop: 114, target: 96 })], trend: { state: 'Mixed', since: 0, breakAt: null, broken: false } });
    f.componentRef.setInput('theories', theories(f.componentInstance.view(), null));
    await f.whenStable();
    const ways = [...f.nativeElement.querySelectorAll('.way')] as SVGPathElement[];
    expect(ways.map((w) => [w.classList.contains('waiting'), w.getAttribute('d')!.split('L').length])).toEqual([[false, 2], [true, 3]]);
    expect(names(f)).toEqual(['1 · 120 $', '2 · 96,00 $']);
    expect(ways.every((w) => !w.getAttribute('d')!.includes('NaN'))).toBe(true);
  });

  it('lässt den Pfeil am Rand enden, wenn das Ziel weit außerhalb liegt', async () => {
    const f = await create([], { zones: [], patterns: [patternOf({ target: 300 })], trend: { state: 'Mixed', since: 0, breakAt: null, broken: false } });
    f.componentRef.setInput('theories', theories(f.componentInstance.view(), null));
    await f.whenStable();
    const y = Number(f.nativeElement.querySelector('.way').getAttribute('d').split(',').at(-1));
    expect(y).toBeGreaterThan(0);
    expect(names(f)[0]).toBe('1 · 300 $');
  });

  it('überdeckt keine Beschriftung mit einer anderen', async () => {
    const swings = Array.from({ length: 3 }, () => ({ index: 23, price: 112, isTop: true, label: 'HH' as const }));
    expect(names(await create(['structure'], { swings }))).toEqual(['HH']);
  });

  it('nennt den Kurs auf Höhe des Mauszeigers, auch rechts vom letzten Kurs', async () => {
    const f = await create([]);
    const svg = f.nativeElement.querySelector('.box svg') as SVGElement;
    svg.dispatchEvent(new MouseEvent('pointermove', { clientX: 645, clientY: 200, bubbles: true }));
    await f.whenStable();
    expect(f.nativeElement.querySelector('.tip')).toBeNull();
    expect(f.nativeElement.querySelector('[data-testid="level-value"]').textContent).toMatch(/\d\s\$/);
  });

  it('nennt bei der Tastatur Kurse und Fund der Kerze', async () => {
    const f = await create([]);
    const svg: SVGElement = f.nativeElement.querySelector('svg');
    for (let i = 0; i < 9; i++) svg.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft' }));
    await f.whenStable();
    const tip = f.nativeElement.querySelector('[role="status"]').textContent;
    expect(tip).toContain('Close');
    svg.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft' }));
    await f.whenStable();
    expect(f.nativeElement.querySelector('[role="status"]').textContent).toContain('Hammer');
  });
});
