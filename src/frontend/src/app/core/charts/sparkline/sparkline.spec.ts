import { TestBed } from '@angular/core/testing';
import { PriceStyles } from '../chart-style/chart-style';
import { Sparkline } from './sparkline';

describe('Sparkline', () => {
  beforeEach(() => localStorage.clear());
  afterEach(() => localStorage.clear());
  const create = async (price: string | null, values = [10, 12, 11, 13]) => {
    const f = TestBed.createComponent(Sparkline);
    f.componentRef.setInput('values', values);
    f.componentRef.setInput('price', price);
    await f.whenStable();
    return f;
  };
  const candles = (f: Awaited<ReturnType<typeof create>>) => f.nativeElement.querySelector('[data-testid="spark-candles"]');

  it('folgt bei Kursen der Wahl zwischen Linie und Kerzen', async () => {
    const f = await create('karte');
    expect(candles(f)).toBeNull();
    TestBed.inject(PriceStyles).choose('karte', 'candles');
    await f.whenStable();
    expect(candles(f).getAttribute('d')).toMatch(/^M/);
    expect(f.nativeElement.querySelector('polyline')).toBeNull();
    expect(candles(await create('andere Karte')), 'die Wahl gilt nur für ihre Karte').toBeNull();
  });


  it('bleibt bei allem, was kein Kurs ist, eine Linie', async () => {
    TestBed.inject(PriceStyles).choose('karte', 'candles');
    expect(candles(await create(null))).toBeNull();
  });

  it('zeichnet auch lange Reihen ohne ungültige Werte', async () => {
    TestBed.inject(PriceStyles).choose('karte', 'candles');
    const f = await create('karte', Array.from({ length: 60 }, (_, i) => 100 + Math.sin(i)));
    expect(f.nativeElement.innerHTML).not.toContain('NaN');
  });
});
