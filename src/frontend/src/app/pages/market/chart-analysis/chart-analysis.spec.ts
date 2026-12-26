import { el, setup, text } from '../../../testing';
import { chartView, studyOf } from '../testing';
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
    expect(text(fixture, 'glance-word')).toBe('Eher bullish');
    expect(text(fixture, 'trend')).toContain('Uptrend');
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
    expect(first.cancelled).toBe(true);
    http.expectOne('/api/charts/BTC/1d').flush(chartView({ timeframe: '1d', trend: { state: 'Down', since: 1, breakAt: 120, broken: false } }));
    await fixture.whenStable();
    expect(text(fixture, 'trend')).toContain('Downtrend');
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
});
