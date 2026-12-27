import { ComponentFixture } from '@angular/core/testing';
import { WeekCandles } from '../../../core/api/bitcoin-api';
import { el, setup, text } from '../../../testing';
import { forecastView } from '../testing';
import { PriceBoxes } from './price-boxes';

describe('PriceBoxes', () => {
  /** 57 Wochen bis zum 04.02.2024, dem Tag der Prognose. */
  const weeks = (): WeekCandles => {
    const column = (v: number) => Array<number>(57).fill(v);
    return { start: '2023-01-02', open: column(190), high: column(210), low: column(180), close: column(200), days: Array<number>(399).fill(200), provider: 'Bitview', website: 'https://bitview.space/' };
  };
  const plain = (fixture: ComponentFixture<unknown>) => (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  const show = (view = forecastView()) => {
    const { http, create } = setup(PriceBoxes);
    const fixture = create();
    fixture.componentRef.setInput('view', view);
    fixture.detectChanges();
    return { http, fixture };
  };

  it('zeichnet Kerzen, Bereiche und Zyklusphasen und nennt Chance und Zeitraum', async () => {
    const { http, fixture } = show();
    http.expectOne('/api/bitcoin/candles').flush(weeks());
    fixture.detectChanges();
    expect(plain(fixture)).toContain('Nach dem Vierjahreszyklus liegt das Tief im Zeitraum Dez. 2023 bis März 2024, das nächste Hoch Apr. 2025 bis Jan. 2026. Der Kurs liegt gerade im roten Kaufbereich.');
    expect(text(fixture, 'boxes-buy')).toMatch(/Dez\. 2023 bis März 2024.*190 \$ bis 210 \$ ?am ehesten ?erreicht ?am 03\.01\.2024.*Best Case ?55 % Chance ?binnen eines Jahres; bis März 2024 21 %/);
    expect(text(fixture, 'boxes-sell')).toMatch(/Apr\. 2025 bis Jan\. 2026.*400 \$ bis 500 \$.*78 % Chance ?bis Jan\. 2026/);
    expect(text(fixture, 'box-tip')).toContain('nicht nur auf Grün');
    expect(text(fixture, 'box-tops')).toContain('2023: 480 $ erwartet, 500 $ erreicht');
    expect(el(fixture, 'candles')!.getAttribute('d')).toMatch(/^M/);

    const count = () => fixture.nativeElement.querySelectorAll('[data-testid="box"]').length;
    const phases = fixture.nativeElement.querySelectorAll('.box-area.soft').length;
    expect(phases).toBeGreaterThanOrEqual(3);
    expect(count()).toBe(6 + phases);
    el(fixture, 'box-phases')!.querySelector('button')!.click();
    fixture.detectChanges();
    expect(count()).toBe(6);

    el(fixture, 'box-low')!.querySelector('button')!.click();
    fixture.detectChanges();
    expect(count()).toBeLessThan(6);
    el(fixture, 'box-averages')!.querySelector('button')!.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('ks-ma-picker')).not.toBeNull();
  });

  it('sagt, wenn der Zeitraum vorbei ist und der Bereich nicht erreicht wurde', () => {
    const [, , low, ...sells] = forecastView().boxes;
    const { http, fixture } = show(forecastView({ boxes: [{ ...low, end: '2024-01-31', chance: 0 }, ...sells] }));
    http.expectOne('/api/bitcoin/candles').flush(weeks());
    fixture.detectChanges();
    expect(text(fixture, 'boxes-buy')).toContain('binnen eines Jahres; bis Jan. 2024 nicht erreicht');
    expect(plain(fixture)).not.toContain('Der Kurs liegt gerade');
  });

  it('lässt sich nach einem Ausfall erneut laden', () => {
    const { http, fixture } = show();
    http.expectOne('/api/bitcoin/candles').flush(null, { status: 502, statusText: 'Bad Gateway' });
    fixture.detectChanges();
    el(fixture, 'box-failed')!.querySelector('button')!.click();
    http.expectOne('/api/bitcoin/candles').flush(weeks());
    fixture.detectChanges();
    expect(el(fixture, 'candles')).not.toBeNull();
  });
});
