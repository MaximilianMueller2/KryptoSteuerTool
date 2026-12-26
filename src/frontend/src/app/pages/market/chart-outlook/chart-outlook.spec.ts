import { el, setup, text } from '../../../testing';
import { patternOf, studyOf, summaryOf, zoneOf } from '../testing';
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
    expect(rows[0]).toContain('Uptrend');
    expect(rows[1]!.replaceAll('\u00a0', ' ')).toContain('Boden 99,00 $ bis 104 $: noch nicht bestätigt');
    expect(fixture.nativeElement.querySelectorAll('.count.reached').length).toBe(1);
    expect(text(fixture, 'open-pattern')).toContain('Double Bottom');
  });

  it('lässt die übrige Prognose bei einer Störung unberührt', async () => {
    const { http, fixture } = open();
    http.expectOne('/api/charts/BTC').flush(null, { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();
    expect(el(fixture, 'chart-failed')).not.toBeNull();
  });
});
