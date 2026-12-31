import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AiStore } from '../../../core/ai/ai-store';
import { AiView } from '../../../core/api/ai-api';
import { analysisOf, blendOf } from '../testing';
import { AiForecast } from './ai-forecast';

const providers = (hasKey = true) => [{ id: 'gemini' as const, name: 'Gemini', hasKey }];
const view = (change: Partial<AiView> = {}): AiView => ({ providers: providers(), posts: null, running: false, busy: null, error: null, analyses: [], records: [], renewal: 'Off', ...change });

describe('AiForecast', () => {
  let fixture: ComponentFixture<AiForecast>;
  let http: HttpTestingController;
  const root = () => fixture.nativeElement as HTMLElement;
  const find = <T extends HTMLElement>(id: string) => root().querySelector<T>(`[data-testid="${id}"]`);
  const at = (id: string) => find(id)?.textContent?.replace(/\s+/g, ' ');
  const answer = (v: AiView) => {
    http.expectOne('/api/ai').flush(v);
    fixture.detectChanges();
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AiForecast);
    fixture.detectChanges();
  });

  afterEach(() => vi.useRealTimers());

  it('hat keine eigene Einrichtung: Ohne KI führt ein Knopf ins Fenster „KI“, danach geht es von selbst weiter', () => {
    fixture.componentRef.setInput('open', true);
    answer(view({ providers: providers(false) }));
    expect(at('ai-enable')).toContain('KI einschalten');
    expect(find('ai-key')).toBeNull();
    expect(find('ai-body')).toBeNull();
    expect(find('ai-start')).toBeNull();
    TestBed.inject(AiStore).changed.next();
    answer(view());
    expect(find('ai-enable')).toBeNull();
    expect(at('ai-start')).toContain('Gemini');
  });

  it('startet nur auf Knopfdruck und fragt nach, bis das Ergebnis da ist', () => {
    vi.useFakeTimers();
    answer(view());
    http.expectNone('/api/ai/analyses');
    find('ai-start')!.click();
    const started = http.expectOne('/api/ai/analyses');
    expect(started.request.body).toEqual({ provider: 'gemini', model: '', posts: false });
    started.flush(null);
    answer(view({ running: true }));
    expect(at('ai-running')).toContain('Die KI arbeitet');

    vi.advanceTimersByTime(5_000);
    answer(view({ analyses: [analysisOf()] }));
    expect(at('scenario-up')).toContain('40 %');
    expect(at('scenario-up')).toContain('App: 36 %');
    expect(find('ai-news')!.querySelectorAll('a').length).toBe(1);
    expect(at('ai-news')).toContain('ohne geprüfte Quelle');
    expect(at('ai-latest')).toContain('etwa 0,42 $');
    vi.advanceTimersByTime(60_000);
    http.expectNone('/api/ai');
  });

  it('zeigt Fehler der Analyse, die Trefferquote und auf Wunsch den gesendeten Text', () => {
    fixture.componentRef.setInput('open', true);
    answer(view({ error: 'Guthaben reicht nicht.', records: [{ provider: 'gemini', checks: 2, aiInside: 1, appInside: 2, aiError: 0.08, appError: 0.05 }], analyses: [analysisOf(), analysisOf({ id: 'a2', outcome: { direction: 'up', change: 12 } })] }));
    expect(at('ai-error')).toContain('Guthaben');
    expect(at('ai-record')).toContain('Die App allein lag näher');
    expect(at('ai-older')).toContain('so kam es');

    http.expectNone((q) => q.url === '/api/ai/input');
    const details = find<HTMLDetailsElement>('ai-input')!;
    details.open = true;
    details.dispatchEvent(new Event('toggle'));
    http.expectOne('/api/ai/input?provider=gemini&posts=false').flush({ instructions: 'Auftrag', input: 'Kursdaten' });
    fixture.detectChanges();
    expect(details.querySelector('pre')!.textContent).toContain('Kursdaten');
  });

  it('stellt die Spannen der KI neben die der App und nennt, was sie ändert', () => {
    fixture.componentRef.setInput('open', true);
    answer(view({ analyses: [analysisOf({ checks: [{ days: 7, price: 98_000, aiInside: false, appInside: false }] })] }));
    const rows = [...root().querySelectorAll('[data-testid="ai-range"]')].map((r) => r.textContent!.replace(/\s+/g, ' '));
    expect(rows).toHaveLength(3);
    expect(rows[0]).toMatch(/in 7 Tagen.*Unverändert übernommen.*So kam es: 98\.000 \$/);
    expect(rows[1]).toMatch(/App.*72\.000 \$ bis 104\.000 \$.*KI.*75\.000 \$ bis 105\.000 \$.*Mitte 4,7 % höher, engere Spanne\. Zinssenkung wahrscheinlicher/);
    expect(rows[2]).toContain('keine glaubwürdige Spanne');
    expect(at('ai-corrections')).toMatch(/Zinsen.*App: kennt nur.*KI: rechnet mit/);
    expect(at('ai-signals')).toMatch(/Falling Wedge.*4h.*Spricht dagegen/);
    expect(at('ai-zones')).toMatch(/70\.000 – 76\.000 \$.*Unterstützung und Realized Price/);
    expect(at('ai-sources')).toContain('Fed');
    expect(at('ai-factors')).toMatch(/^\D*Bitcoin-Fonds negativ wirkt über Monate.*a\.example.*Geopolitik neutral/);
    expect(at('ai-unknown')).toContain('Anlegerstimmung');
    expect(at('ai-coins')).toMatch(/SOL.*Große Freigabe/);
  });

  it('erneuert von selbst nur auf Wunsch', () => {
    answer(view());
    http.expectNone('/api/ai/renew');
    (fixture.componentInstance as unknown as { setRenewal(r: string): void }).setRenewal('Stale');
    const saved = http.expectOne('/api/ai/renewal');
    expect(saved.request.body).toEqual({ renewal: 'Stale', provider: 'gemini', model: '', posts: false });
    saved.flush(null);
    http.expectOne('/api/ai/renew').flush({ started: true });
    answer(view({ renewal: 'Stale', running: true }));
  });

  it('erneuert, sobald die Prognose steht und das Backend es für fällig hält, und meldet das Ergebnis', () => {
    vi.useFakeTimers();
    let changes = 0;
    fixture.componentInstance.changed.subscribe(() => changes++);
    answer(view({ renewal: 'Daily' }));
    http.expectNone('/api/ai/renew');
    fixture.componentRef.setInput('ready', true);
    fixture.detectChanges();
    http.expectOne('/api/ai/renew').flush({ started: true });
    answer(view({ renewal: 'Daily', running: true }));
    expect(at('ai-running')).toContain('Die KI arbeitet');
    vi.advanceTimersByTime(5_000);
    answer(view({ renewal: 'Daily', analyses: [analysisOf()] }));
    expect(changes).toBe(1);
  });

  it('bleibt zugeklappt und sagt trotzdem, was die KI beiträgt und was eine neue Prüfung kostet', () => {
    fixture.componentRef.setInput('blend', blendOf());
    answer(view({ analyses: [analysisOf()] }));
    expect(find('ai-body')).toBeNull();
    expect(at('ai-status')).toContain('Gewicht 42 %');
    expect(at('ai')).toMatch(/Neu prüfen mit Gemini.*kostenlos oder mit Kosten bei Google/);
    find('ai-toggle')!.click();
    fixture.detectChanges();
    expect(at('ai-latest')).toContain('Ruhige Lage.');
  });

  it('zeigt Analysen aus früheren Versionen ohne die neuen Teile', () => {
    const old = analysisOf({ appRanges: [] });
    fixture.componentRef.setInput('open', true);
    answer(view({ analyses: [{ ...old, report: { ...old.report, ranges: null, corrections: null, signals: null, zones: null } }] }));
    expect(at('ai-summary')).toBe('Ruhige Lage.');
    expect(find('ai-corrections')).toBeNull();
    expect(find('ai-range')).toBeNull();
    expect(find('ai-zones')).toBeNull();
  });

  it('prüft einen Rohstoff mit seinen eigenen Angaben und zeigt Veränderungen statt Preisen', () => {
    fixture.destroy();
    fixture = TestBed.createComponent(AiForecast);
    fixture.componentRef.setInput('target', { kind: 'commodities', id: 'gold', name: 'Gold' });
    fixture.componentRef.setInput('open', true);
    http.match('/api/ai');
    fixture.detectChanges();
    const own = (v: AiView) => { http.expectOne('/api/ai?kind=commodities&id=gold').flush(v); fixture.detectChanges(); };
    const base = analysisOf();
    own(view({
      analyses: [analysisOf({
        kind: 'commodities', price: 100, base: null, checks: [{ days: 30, price: 104.2, aiInside: true, appInside: true }], appRanges: [{ days: 30, low: 92.6, middle: 100.2, high: 108.7, reason: null }],
        report: { ...base.report, scenarios: [], drivers: [], zones: null, coins: null, ranges: [{ days: 30, low: 95, middle: 103, high: 110, reason: 'Käufe' }], factors: [{ topic: 'centralbanks', effect: 'good', term: 'long', text: 'Kaufen weiter', url: null }] },
      })],
    }));
    expect(at('ai-range')).toMatch(/−7 % bis \+9 %.*−5 % bis \+10 %.*Käufe.*So kam es: \+4 %/);
    expect(at('ai-range')).not.toContain('$');
    expect(at('ai-factors')).toContain('Käufe der Notenbanken');
    expect(find('scenario-up')).toBeNull();
    expect(at('ai-latest')).not.toMatch(/bei 100/);
    expect(at('ai-no-record')).toContain('frühestens nach einem Monat');
    expect(at('ai')).not.toContain('X verbinden');
    expect(at('ai')).toContain('gilt nur für Gold');

    find('ai-start')!.click();
    expect(http.expectOne('/api/ai/analyses').request.body).toEqual({ provider: 'gemini', model: '', posts: false, kind: 'commodities', id: 'gold' });
  });

  it('nennt bei einer Aktie eigene Tage mit Quelle und was nicht zählte', () => {
    fixture.componentRef.setInput('target', { kind: 'equities', id: 'muster', name: 'Muster' });
    fixture.componentRef.setInput('open', true);
    fixture.detectChanges();
    for (const r of http.match((q) => q.url === '/api/ai')) if (!r.cancelled) r.flush(view({ analyses: [analysisOf({ kind: 'equities', price: 100, report: { ...analysisOf().report, scenarios: [], chart: '', ranges: [], factors: [{ topic: 'results', effect: 'good', term: 'short', text: 'Ausblick angehoben', url: 'https://a.example/1' }], moves: [{ day: '2026-08-12', text: 'Großauftrag', url: 'https://a.example/1' }], noise: ['Kursziel eines Hauses'] } })] }));
    fixture.detectChanges();
    expect(at('ai-moves')).toMatch(/12\.08\.2026.*Großauftrag.*a\.example/);
    expect(at('ai-noise')).toContain('Kursziel');
    expect(at('ai-latest')).toContain('Geschäftszahlen & Ausblick');
    expect(at('ai-latest')).not.toContain('Was der Chart hergibt');
    expect(at('ai-no-record')).toContain('nach einer Woche. Rückwirkend');
    expect(at('ai')).toContain('gilt nur für Muster');
  });

  it('startet nichts, solange ein anderer Wert geprüft wird', () => {
    vi.useFakeTimers();
    answer(view({ busy: 'Gold' }));
    expect(at('ai-busy')).toContain('Gold');
    expect(find<HTMLButtonElement>('ai-start')!.disabled).toBe(true);
    vi.advanceTimersByTime(5_000);
    answer(view());
    expect(find('ai-busy')).toBeNull();
    expect(find<HTMLButtonElement>('ai-start')!.disabled).toBe(false);
  });

  it('sagt, wie viel verbilligt aus dem Zwischenspeicher kam', () => {
    fixture.componentRef.setInput('open', true);
    answer(view({ providers: providers(), analyses: [analysisOf({ provider: 'gemini', costUsd: null, usage: { input: 50_000, output: 9_000, searches: 5, cached: 4_096 } })] }));
    expect(at('ai-latest')).toContain('50.000 Token gelesen, davon 4.096 verbilligt aus dem Zwischenspeicher, 9.000 geschrieben');
  });

  it('fragt nach, bevor eine frische Analyse noch einmal bezahlt wird; eine alte von Claude ist keine Wiederholung', () => {
    const ask = vi.spyOn(window, 'confirm').mockReturnValue(false);
    fixture.componentRef.setInput('blend', blendOf());
    answer(view({ providers: providers(), analyses: [{ ...analysisOf(), createdAtUtc: new Date().toISOString() }] }));
    find('ai-start')!.click();
    expect(ask).toHaveBeenCalledOnce();
    http.expectNone('/api/ai/analyses');
    TestBed.inject(AiStore).changed.next();
    answer(view({ providers: providers(), analyses: [{ ...analysisOf({ provider: 'claude' }), createdAtUtc: new Date().toISOString() }] }));
    find('ai-start')!.click();
    expect(ask).toHaveBeenCalledOnce();
    http.expectOne('/api/ai/analyses');
    ask.mockRestore();
  });

  it('lässt das Modell wählen, gibt Beiträge von X mit und erfindet keine Kosten', () => {
    fixture.componentRef.setInput('open', true);
    answer(view({ providers: providers(), posts: 12, analyses: [analysisOf({ provider: 'gemini', model: 'gemini-x', costUsd: null, posts: 12 })] }));
    expect(at('ai-latest')).toMatch(/12 Beiträge von X gingen mit.*50\.000 Token gelesen, 9\.000 geschrieben/);
    expect(find('ai-model')).not.toBeNull();
    expect(at('ai-posts')).toContain('(12)');
    find('ai-start')!.click();
    expect(http.expectOne('/api/ai/analyses').request.body).toEqual({ provider: 'gemini', model: '', posts: true });
  });
});
