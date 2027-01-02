import { CandleChart } from '../candle-chart/candle-chart';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { el, setup, text } from '../../../testing';
import { chartView, goldChart, studyOf } from '../testing';
import { ChartAnalysis } from './chart-analysis';

describe('ChartAnalysis', () => {
  const open = async () => {
    const { http, create } = setup(ChartAnalysis);
    const fixture = create();
    fixture.detectChanges();
    http.expectOne('/api/charts/coins').flush([{ symbol: 'BTC', name: 'Bitcoin' }, { symbol: 'XRP', name: 'XRP' }]);
    http.expectOne('/api/charts/study').flush(studyOf());
    return { http, fixture };
  };

  const showDetails = async (fixture: Awaited<ReturnType<typeof open>>['fixture']) => {
    el(fixture, 'details')!.querySelector('button')!.click();
    await fixture.whenStable();
  };

  it('zeigt zuerst nur die Lage und die möglichen Fortsetzungen', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/charts/BTC/4h').flush(chartView());
    await fixture.whenStable();
    expect(text(fixture, 'glance-word')).toBe('Eher positiv');
    expect(text(fixture, 'trend')).toContain('Aufwärtstrend');
    expect(text(fixture, 'glance-bottom')).toContain('4');
    expect(text(fixture, 'theory')).toContain('Double Bottom');
    const root: HTMLElement = fixture.nativeElement;
    expect(root.querySelectorAll('[data-testid="arrow"]').length).toBeGreaterThan(0);
    expect(root.querySelectorAll('.shape, .structure, [data-testid="level"], [data-testid="signs-bottom"], [data-testid="study"], table').length).toBe(0);
  });

  it('zeigt nach einem Klick nur diese Theorie, mit Ziel und Stopp', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/charts/BTC/4h').flush(chartView());
    await fixture.whenStable();
    el(fixture, 'theory')!.click();
    await fixture.whenStable();
    const root: HTMLElement = fixture.nativeElement;
    expect([root.querySelectorAll('[data-testid="arrow"]').length, root.querySelectorAll('.shape.strong').length, root.querySelectorAll('.plan').length]).toEqual([1, 1, 2]);
    expect(text(fixture, 'theory-about')).toContain('Ging früher in 40');
    el(fixture, 'theory')!.click();
    await fixture.whenStable();
    expect(root.querySelectorAll('.shape.strong').length).toBe(0);
  });

  it('zeigt in den Details Anzeichen, Muster und ihre Trefferquote', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/charts/BTC/4h').flush(chartView());
    await fixture.whenStable();
    await showDetails(fixture);
    expect(fixture.nativeElement.querySelectorAll('[data-testid="arrow"]').length).toBe(0);
    expect(text(fixture, 'signs-bottom')).toContain('4');
    expect(text(fixture, 'signs-top')).toContain('1');
    expect(text(fixture, 'pattern')).toContain('Double Bottom');
    expect(text(fixture, 'pattern')).toContain('Vorteil nicht belegt');
    expect(text(fixture, 'recent-signal')).toContain('Hammer');
    expect(text(fixture, 'study')).toContain('+7');
  });

  it('hebt ein angeklicktes Muster hervor und lässt es wieder los', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/charts/BTC/4h').flush(chartView());
    await fixture.whenStable();
    await showDetails(fixture);
    const strong = () => fixture.nativeElement.querySelectorAll('.shape.strong').length;
    el(fixture, 'pattern')!.click();
    await fixture.whenStable();
    expect(strong()).toBe(1);
    el(fixture, 'pattern')!.click();
    await fixture.whenStable();
    expect(strong()).toBe(0);
  });

  it('verwirft die Antwort zur vorigen Zeitebene', async () => {
    const { http, fixture } = await open();
    const first = http.expectOne('/api/charts/BTC/4h');
    await fixture.whenStable();
    el(fixture, 'tf-1d')!.querySelector('button')!.click();
    fixture.detectChanges();
    expect(first.cancelled).toBe(true);
    http.expectOne('/api/charts/BTC/1d').flush(chartView({ timeframe: '1d', trend: { state: 'Down', since: 1, breakAt: 120, broken: false } }));
    await fixture.whenStable();
    expect(text(fixture, 'trend')).toContain('Abwärtstrend');
  });

  it('meldet eine gestörte Quelle und versucht es erneut', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/charts/BTC/4h').flush(null, { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();
    const banner: HTMLElement = fixture.nativeElement.querySelector('.banner');
    expect(banner.textContent).toContain('nicht erreichbar');
    banner.querySelector('button')!.click();
    http.expectOne('/api/charts/BTC/4h').flush(chartView());
    await fixture.whenStable();
    expect(el(fixture, 'trend')).not.toBeNull();
  });

  describe('für Aktien und Rohstoffe', () => {
    const gold = async () => {
      const { http, create } = setup(ChartAnalysis);
      const fixture = create();
      fixture.componentRef.setInput('kind', 'commodities');
      fixture.componentRef.setInput('value', { id: 'gold', name: 'Gold' });
      fixture.detectChanges();
      http.expectNone('/api/charts/coins');
      http.expectOne('/api/charts/study/commodities').flush(studyOf([]));
      return { http, fixture };
    };

    it('zeigt Euro je Unze, nennt Quelle und Handelszeiten und bietet keine Coins an', async () => {
      const { http, fixture } = await gold();
      http.expectOne('/api/charts/asset/commodities/gold/4h').flush(goldChart());
      await fixture.whenStable();
      const page = (fixture.nativeElement as HTMLElement).textContent!;
      expect(el(fixture, 'chart-coin')).toBeNull();
      expect(page).toContain('OKX');
      expect(page).toContain('je Unze');
      expect(page).toContain('je Gramm');
      expect(page).toContain('Handelszeiten');
      expect(page).not.toContain('Binance');
      expect(page).not.toMatch(/\d\s\$/);
    });

    it('sagt in den Details, dass es noch keine Trefferquoten gibt', async () => {
      const { http, fixture } = await gold();
      http.expectOne('/api/charts/asset/commodities/gold/4h').flush(goldChart());
      await fixture.whenStable();
      await showDetails(fixture);
      expect(text(fixture, 'study-thin')).toContain('30 Fälle');
      expect(text(fixture, 'study-thin')).toContain('Rohstoffen');
    });

    it('weicht auf Stundenkerzen aus, solange es für 4 Stunden zu wenige gibt', async () => {
      const { http, fixture } = await gold();
      http.expectOne('/api/charts/asset/commodities/gold/4h').flush({ view: null, gap: 'TooFew', candles: 149, needed: 150 });
      fixture.detectChanges();
      http.expectOne('/api/charts/asset/commodities/gold/1h').flush(goldChart({ timeframe: '1h' }));
      await fixture.whenStable();
      expect(el(fixture, 'glance')).not.toBeNull();
      el(fixture, 'tf-4h')!.querySelector('button')!.click();
      fixture.detectChanges();
      http.expectOne('/api/charts/asset/commodities/gold/4h').flush({ view: null, gap: 'TooFew', candles: 149, needed: 150 });
      await fixture.whenStable();
      expect(text(fixture, 'chart-gap')).toContain('149 von 150');
      expect(el(fixture, 'tf-1d')).not.toBeNull();
    });

    it('nennt den Grund, wenn es keinen Chart gibt, und lädt beim Wechsel des Werts neu', async () => {
      const { http, fixture } = await gold();
      http.expectOne('/api/charts/asset/commodities/gold/4h').flush(goldChart());
      await fixture.whenStable();
      fixture.componentRef.setInput('value', { id: 'wheat', name: 'Weizen' });
      fixture.detectChanges();
      http.expectOne('/api/charts/asset/commodities/wheat/4h').flush({ view: null, gap: 'NoContract', candles: 0, needed: 150 });
      await fixture.whenStable();
      expect(text(fixture, 'chart-gap')).toContain('keinen auf diesen Rohstoff');
      expect(el(fixture, 'tf-1d')).toBeNull();
    });
  });

  it('behält die gewählte Theorie, wenn der neue Stand erst nach dem Klick eintrifft', async () => {
    const first = await open();
    first.http.expectOne('/api/charts/BTC/4h').flush(chartView());
    await first.fixture.whenStable();
    first.fixture.destroy();

    const fixture = TestBed.createComponent(ChartAnalysis);
    await fixture.whenStable();
    el(fixture, 'theory')!.click();
    await fixture.whenStable();
    const strong = () => (fixture.nativeElement as HTMLElement).querySelectorAll('.shape.strong').length;
    expect(strong()).toBe(1);
    first.http.expectOne('/api/charts/BTC/4h').flush(structuredClone(chartView()));
    await fixture.whenStable();
    expect(strong()).toBe(1);
  });

  it('behält den Ausschnitt eines gewählten Musters bei neuen Kursen', async () => {
    const { http, fixture } = await open();
    http.expectOne('/api/charts/BTC/4h').flush(chartView());
    await fixture.whenStable();
    await showDetails(fixture);
    el(fixture, 'pattern')!.click();
    await fixture.whenStable();
    const chart = () => fixture.debugElement.query(By.directive(CandleChart)).componentInstance as unknown as { pick(s: object): void; span(): object };
    chart().pick({ from: 2, to: 14 });
    const span = chart().span();
    (fixture.componentInstance as unknown as { show(v: object): void }).show(structuredClone(chartView()));
    await fixture.whenStable();
    expect(chart().span()).toEqual(span);
  });
});
