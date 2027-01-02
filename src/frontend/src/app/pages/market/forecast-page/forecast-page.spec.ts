import { TimeChart } from '../../../core/charts/time-chart/time-chart';
import { By } from '@angular/platform-browser';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { showView } from '../../../testing';
import { analysisOf, blendOf, forecastView, marketView, scenarioOf, signalOf } from '../testing';
import { ForecastPage } from './forecast-page';

describe('ForecastPage', () => {
  let fixture: ComponentFixture<ForecastPage>;
  let http: HttpTestingController;
  const text = () => (fixture.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ');
  const at = (id: string) => (fixture.nativeElement as HTMLElement).querySelector(`[data-testid="${id}"]`)?.textContent?.replace(/\s+/g, ' ');

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ForecastPage);
    fixture.detectChanges();
  });

  afterEach(() => localStorage.clear());

  const show = async (id = 'ueberblick', view = forecastView()) => {
    http.expectOne('/api/forecast/BTC').flush(view);
    await showView(fixture, id);
  };

  it('zeigt sofort den gespeicherten Stand und rechnet nach dem Abruf neu', async () => {
    await show('spannen', { ...forecastView(), refreshing: true });
    expect(at('ranges')).toMatch(/in 1 Jahr.*150 – 300 \$.*Mitte.*in 1 Jahr150 – 300 \$200 \$100 – 400 \$/);
    expect(at('levels')).toContain('500 $All-Time High< 1 %9 %30 %');
    expect(at('check')).toBe('1 Mon.82 %1 Jahr82 %');
    await showView(fixture, 'ueberblick');
    expect(at('scenario-0')).toContain('62 %');

    await vi.waitFor(() => expect(http.match((r) => r.url === '/api/forecast/BTC').map((r) => r.flush({ ...forecastView(), outlook: { ...forecastView().outlook, scenarios: [scenarioOf({ scenarios: [] })] } })).length).toBe(1), 4000);
    fixture.detectChanges();
    expect(text()).toContain('kein klarer Weg');
  });

  it('stellt die KI über alle Ansichten und klappt sie über die Adresse auf', async () => {
    await show('kaufen');
    expect(at('ai')).toContain('Prognose mit KI abgleichen');
    expect(at('ai-body')).toBeUndefined();
    await TestBed.inject(Router).navigate([], { queryParams: { ki: 'offen' } });
    http.match('/api/ai').forEach((r) => r.flush({ providers: [{ id: 'gemini', name: 'Gemini', hasKey: true }], analyses: [], records: [], posts: null, running: false, error: null, renewal: 'Off' }));
    await fixture.whenStable();
    fixture.detectChanges();
    expect(at('ai-body')).toContain('Einstellungen');
  });

  it('verweist auf den Steckbrief des Coins', async () => {
    await show();
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid="to-coin"]')?.getAttribute('href')).toBe('/markt/krypto/coins/BTC');
  });

  it('nennt das Tief dieses Zyklus, das nächste Hoch und das Tief danach', async () => {
    await show('zyklus');
    expect(at('stage-current')).toMatch(/Tief dieses Zyklus.*150 \$.*05\.01\.2024.*62 % Chance, dass es das schon war93 % nur nach dem Zyklus, 31 % ohne Zyklus.*unterboten: 90,00 \$ bis 145 \$/);
    expect(at('stage-top')).toMatch(/Nächstes Hoch.*um 600 \$.*\+200 % gegenüber heute.*400 \$ bis 900 \$.*30 % Chance binnen 2 Jahren/);
    expect(at('stage-low')).toMatch(/Tief danach.*um 240 \$.*−60 % nach dem Hoch/);
    await showView(fixture, 'spannen');
    expect(at('turns')).toMatch(/Hoch 2023\+4 %.*Tief 2024 \(bisher\)\+15 %/);
    expect(at('gain')).toMatch(/seit 2018.*Mit Zyklus und Einflüssen29 %.*Nur mit Einflüssen15 %/);
  });

  it('zeigt, was die Prognose schiebt, und fasst Wirkungsloses zusammen', async () => {
    await show('gruende');
    expect(at('driver-valuation')).toMatch(/Bewertungpositiv\+14 %.*200-Week MA/);
    expect(at('driver-money')).toMatch(/negativ−2,1 %/);
    expect(at('drivers')).toContain('ohne messbare Wirkung: Stocks & Economy (neutral)');
  });

  it('rechnet auf Wunsch nur mit oder ganz ohne Zyklus', async () => {
    await show('spannen');
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('[data-testid="model-cycle"] button')!.click();
    fixture.detectChanges();
    expect(at('ranges')).toContain('66,70 – 600 $');
  });

  it('rechnet mit der KI, solange ihre Analyse aktuell ist, und lässt die Wahl', async () => {
    await show('spannen', forecastView({ ai: blendOf() }));
    expect(at('ai-status')).toMatch(/KI-Korrektur eingerechnet vom 20\.01\., \d\d:00, Gewicht 42 %\. Sie zählt bis 26\.01\. \(Fed-Sitzung\)\./);
    expect(at('ranges')).toContain('80,00 – 500 $');
    await showView(fixture, 'gruende');
    expect(at('driver-ai')).toContain('AI Correction');
    await showView(fixture, 'spannen');
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('[data-testid="model-mix"] button')!.click();
    fixture.detectChanges();
    expect(at('ranges')).toContain('100 – 400 $');
  });

  it('verlässt sich bei einer überholten Analyse auf die Rechnung der App und nennt den Grund', async () => {
    await show('spannen', forecastView({ ai: blendOf({ state: 'Event', weight: 0, model: null }) }));
    expect(at('ai-status')).toContain('zählt nicht mehr. Ein wichtiger Termin ist seitdem vorbei: Fed-Sitzung. Die Prognose beruht nur auf Kursen und Indikatoren.');
    expect(at('model-ai')).toBeUndefined();
    expect(at('ranges')).toContain('100 – 400 $');
  });

  it('nennt nur günstige Kurse als günstige Zone, mit Chance, früherem Ergebnis und Abstand', async () => {
    await show('kaufen');
    expect(at('buy-today')).toMatch(/Gerade in keiner günstigen Zone.*200 \$.*10 % tiefer/);
    expect(at('buy-zones')).toMatch(/170 – 180 \$.*79 %.*\+103 %.*62 % Chance binnen 3 Monaten.*98 % gestiegen, 4 Phasen.*−13 %.*Hoch: ?\+233 %.*immer gestiegen, 1 Phase.*unter 160 \$.*im besten Fall.*noch kein früherer Fall.*noch nie lange genug her/);
    expect(at('buy-tip')).toContain('als wöchentlich gleich viel zu kaufen');
    expect(at('buy-dips')).toMatch(/1 Monat.*190 \$.*−5 %.*3 Monate.*120 \$/);
    expect(at('buy-check')).toMatch(/immer höher, im Mittel \+131 % \(2 Phasen\)/);
    expect(at('buy-waiting')).toMatch(/2 Jahren in 37 %.*−17 %.*4 Jahren in 3 %/);
  });

  it('nennt keine günstigen Zonen, wenn günstige Kurse früher weiter fielen', async () => {
    const view = forecastView();
    await show('kaufen', { ...view, buy: { ...view.buy!, trust: 'None' } });
    expect(at('buy-none')).toContain('kein verlässliches Zeichen');
    expect(at('buy-zones')).toBeUndefined();
  });

  it('lässt die Günstige Zonen weg, solange Vorgeschichte fehlt', async () => {
    await show('kaufen', forecastView({ buy: null }));
    expect(at('buy-today')).toBeUndefined();
  });

  it('wechselt den Coin, ohne den Bitcoin-Bereich zu laden', async () => {
    await show('spannen');
    (fixture.componentInstance as unknown as { pick(s: string): void }).pick('ETH');
    fixture.detectChanges();
    expect(at('ranges')).toBeUndefined();
    const view = forecastView({ coin: { symbol: 'ETH', name: 'Ethereum' }, halvings: [], since: '2015-08-08' });
    http.expectOne('/api/forecast/ETH').flush({ ...view, outlook: { ...view.outlook, models: [view.outlook.models[2]], cycle: null, comparison: null } });
    fixture.detectChanges();
    await showView(fixture, 'signale');
    http.expectOne('/api/charts/ETH');
    await showView(fixture, 'gruende');
    expect(at('push')).toBeUndefined();
  });

  it('zeigt lange Zeiträume erst auf Wunsch und mit eigener Skala', async () => {
    await show('spannen');
    expect(at('ranges-long')).toContain('in 2 Jahren');
    expect(at('ranges-near')).not.toContain('in 2 Jahren');
  });

  it('kommt ohne Zyklus aus, solange es zu wenige gibt', async () => {
    const view = forecastView();
    await show('spannen', { ...view, outlook: { ...view.outlook, models: [view.outlook.models[2]], cycle: null, comparison: null } });
    expect(at('model-walk')).toBeUndefined();
    expect(at('ranges')).toContain('in 1 Jahr');
    await showView(fixture, 'ueberblick');
    expect(at('glance-zyklus')).toBeUndefined();
    expect(at('scenario-0')).toBeDefined();
  });

  it('zeigt nur beständige und deutliche Einflüsse des Markts', async () => {
    await show('gruende');
    const evidence = { days: 90, upShare: 0.7, usualShare: 0.55, episodes: 9, stable: true };
    http.expectOne('/api/market').flush(marketView({ signals: [
      signalOf({ id: 'a', name: 'Dollar', evidence: { ...evidence, upShare: 0.45 } }), signalOf({ id: 'b', name: 'MVRV', evidence }), signalOf({ id: 'c', name: 'Unstet', evidence: { ...evidence, stable: false } }), signalOf({ id: 'd', name: 'Klein', evidence: { ...evidence, upShare: 0.56 } }),
    ] }));
    await fixture.whenStable();
    fixture.detectChanges();
    expect(at('push')).toMatch(/MVRV\+15.*Dollar−10/);
    expect(at('push')).not.toMatch(/Unstet|Klein/);
  });

  it('zeigt je Marktphase, welcher Liquidationsbereich eher dran ist', async () => {
    await show('kaufen');
    http.expectOne('/api/bitcoin/liquidations').flush({
      phase: 'Bear', price: 200, fromUtc: '', toUtc: '', levels: [], leverages: [],
      targets: [{ shorts: true, from: 211, to: 213, usd: 1e6, chance: [0.2, 0.4, 0.62], usual: [0.25, 0.39, 0.54] }, { shorts: false, from: 187, to: 189, usd: 2e6, chance: [0.2, 0.3, 0.47], usual: [0.25, 0.39, 0.54] }],
    });
    fixture.detectChanges();
    expect(at('liquidation-targets')).toMatch(/Marktphase: Bärenmarkt.*eher die Shorts/);
    expect(at('liq-shorts')).toMatch(/um 212 \$ \+6 %.*7 Tage20 %.*30 Tage62 %/);
    expect((fixture.nativeElement as HTMLElement).querySelector('.first')?.getAttribute('data-testid')).toBe('liq-shorts');
  });

  it('lässt den Abschnitt weg, wenn der Terminmarkt nicht erreichbar ist', async () => {
    await show('kaufen');
    http.expectOne('/api/bitcoin/liquidations').flush(null, { status: 502, statusText: 'Bad Gateway' });
    fixture.detectChanges();
    expect(at('liquidation-targets')).toBeUndefined();
  });

  it('meldet fehlende Kurse und bietet einen neuen Versuch an', () => {
    http.expectOne('/api/forecast/BTC').flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(text()).toContain('fehlen Kurse aus mehr als vier Jahren');

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.banner button')!.click();
    http.expectOne('/api/forecast/BTC').flush(forecastView());
    fixture.detectChanges();
    expect(at('glance')).toBeDefined();
  });

  it('zeigt beim nächsten Besuch sofort den letzten Stand und behält ihn, wenn neue Kurse nicht erreichbar sind', () => {
    http.expectOne('/api/forecast/BTC').flush(forecastView());
    fixture.destroy();
    fixture = TestBed.createComponent(ForecastPage);
    fixture.detectChanges();
    expect(at('glance')).toBeDefined();
    http.expectOne('/api/forecast/BTC').flush(null, { status: 502, statusText: 'Bad Gateway' });
    fixture.detectChanges();
    expect(at('glance')).toBeDefined();
    expect(text()).toContain('letzten gespeicherten Stand');
  });

  it('erneuert die Analyse der KI beim Öffnen, wenn sie fällig ist, und lädt danach neu', () => {
    vi.useFakeTimers();
    try {
      http.expectOne('/api/forecast/BTC').flush(forecastView({ refreshing: true }));
      http.expectNone('/api/ai/renew');
      vi.advanceTimersByTime(1_500);
      http.expectOne('/api/forecast/BTC').flush(forecastView());
      fixture.detectChanges();
      http.match('/api/ai').forEach((r) => r.flush({ providers: [{ id: 'gemini', name: 'Gemini', hasKey: true }], analyses: [], records: [], posts: null, running: false, error: null, renewal: 'Stale' }));
      http.expectOne('/api/ai/renew').flush({ started: true });
      fixture.detectChanges();
      http.expectOne('/api/ai').flush({ providers: [{ id: 'gemini', name: 'Gemini', hasKey: true }], analyses: [], records: [], posts: null, running: true, error: null, renewal: 'Stale' });
      fixture.detectChanges();
      expect(at('ai-running')).toContain('Die KI arbeitet');
      vi.advanceTimersByTime(5_000);
      http.expectOne('/api/ai').flush({ providers: [{ id: 'gemini', name: 'Gemini', hasKey: true }], analyses: [analysisOf()], records: [], posts: null, running: false, error: null, renewal: 'Stale' });
      http.expectOne('/api/forecast/BTC').flush(forecastView({ ai: blendOf() }));
      fixture.detectChanges();
      expect(at('ai-running')).toBeUndefined();
      expect(at('ai-status')).toContain('eingerechnet');
    } finally {
      vi.useRealTimers();
    }
  });

  it('behält „Jahre“ und den Ausschnitt, während die Prognose im Hintergrund neu gerechnet wird', async () => {
    const view = forecastView();
    const years = { ...view, outlook: { ...view.outlook, scenarios: [...view.outlook.scenarios, scenarioOf({ id: 'years' })] } };
    await show('ueberblick', { ...years, refreshing: true });
    const button = () => (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('[data-testid="scale-years"] button')!;
    button().click();
    fixture.detectChanges();
    expect(button().getAttribute('aria-checked') ?? button().getAttribute('aria-pressed')).toBe('true');
    await vi.waitFor(() => expect(http.match('/api/forecast/BTC').map((r) => r.flush(structuredClone(years))).length).toBe(1), 4000);
    fixture.detectChanges();
    expect(button().getAttribute('aria-checked') ?? button().getAttribute('aria-pressed')).toBe('true');
  });

  it('behält den Ausschnitt der Kursspannen bei neuen Kursen', async () => {
    await show('spannen', { ...forecastView(), refreshing: true });
    const chart = () => fixture.debugElement.query(By.directive(TimeChart)).componentInstance as TimeChart;
    chart().choice.set({ span: { from: 10, to: 60 } });
    fixture.detectChanges();
    const next = { ...forecastView(), closes: [...forecastView().closes, 201] };
    await vi.waitFor(() => expect(http.match('/api/forecast/BTC').map((r) => r.flush(next)).length).toBe(1), 4000);
    fixture.detectChanges();
    expect(chart().choice()).toEqual({ span: { from: 10, to: 60 } });
  });

  it('bleibt beim Wechsel des Coins in der Ansicht und zeigt nie verspätete Zahlen des vorigen', async () => {
    await show('spannen');
    const page = fixture.componentInstance as unknown as { pick(s: string): void; reload(): void };
    page.reload();
    page.pick('ETH');
    http.expectOne('/api/forecast/ETH').flush(forecastView({ coin: { symbol: 'ETH', name: 'Ethereum' } }));
    http.expectOne('/api/forecast/BTC').flush(forecastView());
    await fixture.whenStable();
    fixture.detectChanges();
    expect(TestBed.inject(Router).url).toContain('ansicht=spannen');
    expect(at('ranges')).toBeDefined();
    expect((page as unknown as { view(): { coin: { symbol: string } } }).view().coin.symbol).toBe('ETH');
  });
});
