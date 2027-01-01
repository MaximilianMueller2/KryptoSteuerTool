import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { By } from '@angular/platform-browser';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { BehaviorSubject } from 'rxjs';
import { el, setup, text } from '../../../testing';
import { horizonOf, outlookBoard, outlookView, rangeOf } from '../testing';
import { OutlookPage } from './outlook-page';

describe('OutlookPage', () => {
  afterEach(() => localStorage.clear());

  const open = async (kind: string, params: Record<string, string> = {}, view: object | null = outlookView(), board = outlookBoard()) => {
    const query = new BehaviorSubject(convertToParamMap(params));
    const route = { snapshot: { data: { class: kind }, queryParamMap: query.value }, queryParamMap: query };
    const { http, create } = setup(OutlookPage, [{ provide: ActivatedRoute, useValue: route }]);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = create();
    fixture.detectChanges();
    http.expectOne(`/api/market/outlook/${kind}`).flush(board);
    fixture.detectChanges();
    const request = http.expectOne((r) => r.url.startsWith(`/api/market/outlook/${kind}/`));
    if (view) request.flush(view);
    else request.flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    await fixture.whenStable();
    const to = async (ansicht: string) => { query.next(convertToParamMap({ ...params, ansicht })); fixture.detectChanges(); await fixture.whenStable(); };
    const at = (id: string) => text(fixture, id)?.replace(/\s+/g, ' ');
    return { http, fixture, to, at, url: request.request.url };
  };

  it('zeigt die Antwort zuerst und führt zu Spannen, Zonen, Einflüssen und Track Record', async () => {
    const { at, to, fixture, http } = await open('stocks', { wert: 'germany' });
    http.match('/api/market/live').forEach((r) => r.flush({ atUtc: '2026-12-28T12:00:00Z', assets: [{ id: 'germany', price: null, unit: null, change24h: 0.4, atUtc: '2026-12-28T12:00:00Z' }] }));
    fixture.detectChanges();
    expect(at('value-now')).toMatch(/Deutschland.*\+0,4 %.*Schlusskurs vom 24.12.2026/);
    expect(at('glance-spannen')).toMatch(/In einem Jahr.*72 %.*Mitte der Prognose \+9 %/);
    expect(at('glance-span')).toContain('−13 % bis +27 %');
    expect(at('glance-swing')).toContain('unruhig');
    expect(at('glance-bilanz')).toContain('78 %');
    expect(at('outlook-chart')).toContain('In 1 Jahr am ehesten −2 % bis +19 %');
    expect(at('compare')).toMatch(/Aktien weltweit.*Deutschland.*nicht verlässlich genug: Spanien/);
    expect(el(fixture, 'fund-gap')).toBeNull();

    await to('spannen');
    expect(at('ranges-near')).toMatch(/in 1 Monat.*in 1 Jahr.*−2 % bis \+19 %/);
    expect(at('ranges-long')).toContain('in 2 Jahren');
    expect(at('hidden')).toContain('Für 3 Jahre trafen');
    expect(at('moves')).toMatch(/in 1 Jahr.*12 %.*40 %/);
    await to('kaufen');
    expect(at('buy-today')).toMatch(/Gerade in keiner günstigen Zone.*36 % tiefer/);
    expect(at('buy-zones')).toMatch(/−46 % bis −36 %.*5 %.*−55 % und tiefer/);
    expect(at('buy-dips')).toMatch(/3 Monate ?−6 % ?−13 %/);
    await to('gruende');
    expect(at('factors-counts')).toMatch(/Anstieg aller Aktienmärkte.*\+7 % im Jahr.*gerade unruhig/);
    expect(at('factors-tested')).toContain('200-Week MA');
    await to('bilanz');
    expect(at('record')).toContain('In 8 von 10 Fällen richtig');
    expect(at('record-miss')).toContain('lag 15 % daneben');
    expect(at('record-3 Jahre')).toContain('nicht verlässlich genug');
    expect(at('record-5 Jahre')).toContain('zu wenig Geschichte');
  });

  it('nennt bei Rohstoffen Preise und warnt vor Fonds', async () => {
    const board = outlookBoard({ class: 'Commodities', assets: [{ id: 'copper', name: 'Kupfer', note: '', group: 'Industriemetalle', monthly: true, day: '2026-11-01', year: null }] });
    const base = outlookView();
    const view = outlookView({ id: 'copper', name: 'Kupfer', note: '', group: 'Industriemetalle', monthly: true, unit: 'Tonne', price: 11300, buy: null, outlook: { ...base.outlook, day: '2026-11-01', pull: { distance: 0.29, shift: -0.023 } } });
    const { at, to, url } = await open('commodities', {}, view, board);
    // Der erste Rohstoff wäre Gold; gibt es ihn noch nicht, bleibt die Anfrage dabei.
    expect(url).toContain('/commodities/');
    expect(at('fund-gap')).toContain('Ein Fonds darauf kann deutlich schlechter laufen');
    await to('spannen');
    expect(at('ranges')).toMatch(/heute \(11\.300 €\).*Preise je Tonne.*11\.100 – 13\.400 €/);
    await to('kaufen');
    expect(at('no-zones')).toContain('keine günstigen Zonen');
    await to('gruende');
    expect(at('factors-counts')).toMatch(/200-Week MA.*\+29 % zum Schnitt.*−2 %/);
  });

  it('sagt bei Öl, wie voll die Lager sind und was das ausmacht', async () => {
    const board = outlookBoard({ class: 'Commodities', assets: [{ id: 'oil', name: 'Öl', note: '', group: 'Energie', monthly: false, day: '2026-12-31', year: null }] });
    const base = outlookView();
    const view = (stocks: { known: string; percent: number; shift: number } | null) => outlookView({ id: 'oil', name: 'Öl', note: '', group: 'Energie', unit: 'Barrel', buy: null, outlook: { ...base.outlook, stocks } });
    const full = await open('commodities', { wert: 'oil' }, view({ known: '2026-12-24', percent: 7.2, shift: 0.05 }), board);
    await full.to('gruende');
    expect(full.at('factors-counts')).toMatch(/Öllager der USA.*gerade voll \(\+7 % zur Jahreszeit\).*um \+5 %/);
    expect(full.at('factor-map')).toMatch(/Öllager der USA.*zählt, zur Hälfte/);
    TestBed.resetTestingModule();
    const old = await open('commodities', { wert: 'oil' }, view(null), board);
    await old.to('gruende');
    expect(old.at('factors-counts')).toContain('gerade kein aktueller Stand');
  });

  it('stellt die KI über alle Ansichten und lässt zwischen ihr und der App wählen', async () => {
    const ai = { analysisId: 'a', provider: 'gemini' as const, createdAtUtc: '2026-12-28T10:00:00Z', state: 'Active' as const, weight: 0.5, endsAtUtc: '2027-01-04T10:00:00Z', event: null, model: null, horizons: [horizonOf(12, { range: rangeOf(1, { mid: 0.03, lowMid: -0.05, highMid: 0.11, up: 0.6 }) })] };
    const { at, to, fixture, http } = await open('stocks', { wert: 'germany', ki: 'offen' }, outlookView({ ai }));
    http.expectOne('/api/ai?kind=stocks&id=germany').flush({ providers: [{ id: 'gemini', name: 'Gemini', hasKey: true }], posts: null, running: false, busy: null, error: null, analyses: [], records: [], renewal: 'Off' });
    fixture.detectChanges();
    expect(at('ai')).toContain('Gewicht 50 %');
    expect(el(fixture, 'ai-body')).not.toBeNull();
    expect(at('glance-spannen')).toContain('Mitte der Prognose +3 %');
    for (const view of ['spannen', 'bilanz', 'kaufen']) {
      await to(view);
      expect(el(fixture, 'ai')).not.toBeNull();
    }
    expect(el(fixture, 'ai-switch')).toBeNull();

    await to('spannen');
    expect(at('ranges-near')).toMatch(/in 1 Jahr.*−5 % bis \+11 %/);
    expect(at('ranges-long')).toContain('in 2 Jahren');
    el(fixture, 'ai-switch')!.querySelectorAll('button')[1].click();
    fixture.detectChanges();
    expect(at('ranges-near')).toMatch(/in 1 Jahr.*−2 % bis \+19 %/);
  });

  it('bietet keine KI an, wo die App selbst nichts zeigt', async () => {
    const { fixture } = await open('stocks', { wert: 'germany' }, outlookView({ outlook: { ...outlookView().outlook, horizons: [horizonOf(12, { state: 'Unsure', range: null }), horizonOf(24)] } }));
    expect(el(fixture, 'ai')).toBeNull();
  });

  it('rät nicht, wenn kein Zeitraum verlässlich ist', async () => {
    const base = outlookView();
    const { at, fixture } = await open('commodities', { wert: 'germany' }, outlookView({ outlook: { ...base.outlook, horizons: [horizonOf(1, { state: 'Thin', range: null, record: null }), horizonOf(12, { state: 'Thin', range: null, record: null })] } }));
    expect(at('no-outlook')).toMatch(/Noch keine Prognose.*für jeden Zeitraum zu kurz/);
    expect(el(fixture, 'glance')).toBeNull();
  });

  it('sagt, wenn zu einem Wert noch keine Kurse da sind', async () => {
    const { at, http, fixture } = await open('stocks', {}, null);
    expect(at('value-failed')).toContain('noch keine Kurse');
    el(fixture, 'value-failed')!.querySelector('button')!.click();
    fixture.detectChanges();
    http.expectOne('/api/market/outlook/stocks').flush(outlookBoard());
    http.expectOne('/api/market/outlook/stocks/world').flush(outlookView({ id: 'world', name: 'Aktien weltweit' }));
    fixture.detectChanges();
    expect(at('value-now')).toContain('Aktien weltweit');
  });

  it('behält den Ausschnitt des Schaubilds, wenn die Prognose neu geladen wird', async () => {
    const { fixture, http, url } = await open('stocks', { wert: 'germany' });
    const chart = () => fixture.debugElement.query(By.directive(TimeChart)).componentInstance as TimeChart;
    chart().choice.set({ span: { from: 20, to: 90 } });
    fixture.detectChanges();
    (fixture.componentInstance as unknown as { reload(): void }).reload();
    fixture.detectChanges();
    const days = outlookView().days;
    http.expectOne(url).flush({ ...outlookView(), days: [...days, days.at(-1)! + 1], closes: [...outlookView().closes, 101] });
    fixture.detectChanges();
    expect(chart().choice()).toEqual({ span: { from: 20, to: 90 } });
  });
});
