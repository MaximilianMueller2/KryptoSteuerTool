import { el, setup, text } from '../../../testing';
import { assetCharts, patternOf, studyOf, summaryOf, zoneOf } from '../testing';
import { ChartOutlook } from './chart-outlook';

describe('ChartOutlook', () => {
  const open = () => {
    const { http, create } = setup(ChartOutlook);
    const fixture = create();
    fixture.detectChanges();
    http.expectOne('/api/charts/study').flush(studyOf());
    return { http, fixture };
  };

  it('stellt Zeitebenen, Zonen und laufende Muster zusammen', async () => {
    const { http, fixture } = open();
    http.expectOne('/api/charts/BTC').flush([summaryOf({ patterns: [patternOf()] }), summaryOf({ timeframe: '1w', bottom: ['Stretched', 'Momentum', 'Volume', 'Rejection'], bottomZone: zoneOf() })]);
    await fixture.whenStable();
    expect(text(fixture, 'turn-summary')).toContain('eine mögliche Bodenzone auf 1 Woche');
    const rows = [...fixture.nativeElement.querySelectorAll('[data-testid="turn-row"]')].map((r: Element) => r.textContent);
    expect(rows[0]).toContain('Aufwärtstrend');
    expect(rows[1]!.replaceAll('\u00a0', ' ')).toContain('Boden 99,00 $ bis 104 $: noch nicht bestätigt');
    expect(fixture.nativeElement.querySelectorAll('.count.reached').length).toBe(1);
    expect(text(fixture, 'open-pattern')).toContain('Double Bottom');
  });

  it('zeigt zuerst vier Muster, die langen Zeitebenen voran', async () => {
    const { http, fixture } = open();
    http.expectOne('/api/charts/BTC').flush([summaryOf({ patterns: Array.from({ length: 5 }, () => patternOf()) }), summaryOf({ timeframe: '1w', patterns: [patternOf()] })]);
    await fixture.whenStable();
    const rows = () => [...fixture.nativeElement.querySelectorAll('[data-testid="open-pattern"]')].map((r: Element) => r.textContent);
    expect(rows()).toHaveLength(4);
    expect(rows()[0]).toContain('1 Woche');
    el(fixture, 'patterns-all')!.click();
    await fixture.whenStable();
    expect(rows()).toHaveLength(6);
  });

  it('lässt die übrige Prognose bei einer Störung unberührt', async () => {
    const { http, fixture } = open();
    http.expectOne('/api/charts/BTC').flush(null, { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();
    expect(el(fixture, 'chart-failed')).not.toBeNull();
  });

  it('nennt bei Rohstoffen fehlende Zeitebenen und Preise in Euro', async () => {
    const { http, create } = setup(ChartOutlook);
    const fixture = create();
    fixture.componentRef.setInput('kind', 'commodities');
    fixture.componentRef.setInput('symbol', 'gold');
    fixture.detectChanges();
    http.expectOne('/api/charts/study/commodities').flush(studyOf([]));
    http.expectOne('/api/charts/asset/commodities/gold').flush(assetCharts());
    await fixture.whenStable();
    expect(text(fixture, 'missing')).toContain('1 Woche gibt es erst 38 von 150');
    expect(text(fixture, 'turn-row')).toMatch(/101.€/);
  });

  it('erklärt, warum ein Markt keinen Kerzenchart hat', async () => {
    const { http, create } = setup(ChartOutlook);
    const fixture = create();
    fixture.componentRef.setInput('kind', 'stocks');
    fixture.componentRef.setInput('symbol', 'dax');
    fixture.detectChanges();
    http.expectOne('/api/charts/study/stocks').flush(studyOf([]));
    http.expectOne('/api/charts/asset/stocks/dax').flush(assetCharts({ frames: [], missing: [], gap: 'NoContract' }));
    await fixture.whenStable();
    expect(text(fixture, 'chart-gap')).toContain('nur Schlusskurse');
    expect(el(fixture, 'turn-row')).toBeNull();
  });

  it('verwirft die Antwort zu einem Coin, der inzwischen nicht mehr gewählt ist', () => {
    vi.useFakeTimers();
    try {
      const { http, fixture } = open();
      http.expectOne('/api/charts/BTC').flush([summaryOf({ patterns: [patternOf()] })]);
      fixture.detectChanges();
      vi.advanceTimersByTime(60_000);
      const late = http.expectOne('/api/charts/BTC');
      fixture.componentRef.setInput('symbol', 'SOL');
      fixture.detectChanges();
      http.expectOne('/api/charts/SOL').flush([summaryOf()]);
      late.flush([summaryOf({ patterns: [patternOf()] })]);
      fixture.detectChanges();
      expect(el(fixture, 'open-pattern')).toBeNull();
    } finally {
      vi.useRealTimers();
    }
  });
});
