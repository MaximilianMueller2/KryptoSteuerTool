import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { el, showView, text } from '../../../testing';
import { crashResult, riskReview, riskView } from '../testing';
import { RiskTeaser } from '../risk-teaser/risk-teaser';
import { RiskPage } from './risk-page';

describe('Black-Swan-Barometer', () => {
  function open(view = riskView(), type: typeof RiskPage | typeof RiskTeaser = RiskPage) {
    TestBed.configureTestingModule({ imports: [type], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent<RiskPage | RiskTeaser>(type);
    http.expectOne('/api/risk').flush(view);
    http.expectOne('/api/risk/renew').flush({ started: false });
    fixture.detectChanges();
    const reload = (next: typeof view) => { http.expectOne('/api/risk').flush(next); fixture.detectChanges(); };
    return { http, fixture, reload };
  }

  it('zeigt Zahl, Stufe, Zeichen und was sie in Frage stellt', () => {
    const { fixture } = open();
    expect(text(fixture, 'risk-value')).toBe('5 %');
    expect(text(fixture, 'risk-level')).toBe('üblich');
    expect(text(fixture, 'risk-card')).toContain('1 von 4 Warnzeichen schlagen an: Ölpreis. Knapp davor: Trend');
    expect(text(fixture, 'risk-ai')).toContain('noch nicht geprüft');
    expect(text(fixture, 'sign-oil')).toContain('schlägt an');
    expect(text(fixture, 'sign-sahm')).toContain('keinen Vergleich');
    expect(text(fixture, 'risk-score')).toContain('Gerade ohne Daten: Bankkredite');
    expect(el(fixture, 'risk-context')).toBeNull();
    expect(text(fixture, 'risk-definition')).toContain('niemand vorhersagen');
    expect(el(fixture, 'risk-link')).toBeNull();
  });

  it('fasst alle Messwerte zu einem Score zusammen, die auffälligen Bereiche zuerst', () => {
    const { fixture } = open();
    expect(text(fixture, 'risk-card-score')).toContain('24 von 100, normal');
    expect(text(fixture, 'score-value')).toContain('24');
    expect(text(fixture, 'score-trend')).toContain('Vor drei Monaten waren es 31, der Score ist also gesunken. Neu auffällig: Trend. Wieder ruhig: Term Premium.');
    expect(text(fixture, 'score-together')).toContain('Viele Anleger auf Kredit');
    const areas = [...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid^="area-"]')].map((e) => e.getAttribute('data-testid'));
    expect(areas).toEqual(['area-world', 'area-economy', 'area-credit']);
    expect(text(fixture, 'area-credit')).toContain('keine Daten');
    expect(el(fixture, 'score-Normal')!.classList).toContain('now');
    expect(text(fixture, 'score-limits')).toContain('vor 1 von 4 Abstürzen stand der Score auf normal');
    expect(text(fixture, 'score-limits')).toContain('Kritisch war er in 13 Phasen, davon folgte 2');
  });

  it('zeigt ohne Score die übrigen Anzeichen beim Tacho', async () => {
    const { fixture } = open(riskView({ app: crashResult({ warning: null }) }));
    expect(el(fixture, 'risk-score')).toBeNull();
    expect(text(fixture, 'risk-context')).toContain('(1 auffällig)');
    await showView(fixture, 'kombinationen');
    expect(text(fixture, 'no-warning')).toContain('fehlen noch Messreihen');
  });

  it('stellt heute neben die Zeit vor 2000, 2008 und 2020', async () => {
    const { fixture } = open();
    await showView(fixture, 'krisen');
    expect(text(fixture, 'compare-summary')).toBe('Heute steht der Score bei 24. Am Hoch vor Dotcom-Blase 2000: 30, vor Finanzkrise 2008: 33, vor Corona 2020: 12.');
    const cells = () => [...el(fixture, 'compare-credit')!.querySelectorAll('td')].map((c) => c.textContent);
    expect(cells()).toEqual(['17', '0', '50', '50', '50', '33', '33', '67', '83', '0', '0', '0', '0']);
    expect(el(fixture, 'compare-policy')).toBeNull();
    el(fixture, 'compare-all')!.click();
    fixture.detectChanges();
    expect([...el(fixture, 'compare-policy')!.querySelectorAll('td')].map((c) => c.textContent)).toEqual(['●', '', '', '', '', '', '', '', '●', '', '', '', '·']);
    expect(text(fixture, 'compare-older')).toContain('Schwarzer Montag 1987');
    expect(text(fixture, 'compare-older')).toContain('keine Daten');
    expect(el(fixture, 'step-1')!.classList).toContain('now');
    expect(text(fixture, 'step-4')).toContain('kam nie vor');
    expect(text(fixture, 'risk-limits')).toContain('Von 13 Warnungen kam nach 4');
  });

  it('nennt zutreffende Kombinationen zuerst und ihre Bilanz', async () => {
    const { fixture } = open();
    await showView(fixture, 'kombinationen');
    expect(text(fixture, 'combos-count')).toContain('Gerade trifft eine von 2');
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid^="combo-"]')!.getAttribute('data-testid')).toBe('combo-crowded');
    expect(text(fixture, 'combo-crowded')).toContain('Seit 1977 traf das in 14 Phasen zusammen, davon folgte 2 ein Absturz.');
    expect(text(fixture, 'combo-swings')).toContain('ruhig');
  });

  it('zeigt den gedachten Schock und die früheren Verluste', async () => {
    const { fixture } = open();
    await showView(fixture, 'stresstest');
    expect(text(fixture, 'stress-shares')).toContain('−53 %');
    expect(text(fixture, 'stress-gold')).toContain('+2 %');
    expect(text(fixture, 'stress-example')).toContain('etwa 4.700 $');
    expect(text(fixture, 'risk-stress')).toContain('noch nicht');
    expect(text(fixture, 'risk-stress')).toContain('keine Daten');
  });

  it('sagt zu jedem Punkt der Checkliste, wie er abgedeckt ist', async () => {
    const { fixture } = open();
    await showView(fixture, 'checkliste');
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid^="check-"]')).toHaveLength(14);
    expect(text(fixture, 'check-stress')).toContain('durch Ersatz abgedeckt');
    expect(text(fixture, 'check-economy')).toContain('1 offen');
  });

  it('zeigt die Gefahren der KI, die größte zuerst, mit Beleg', async () => {
    const { fixture } = open(riskView({ chance: 0.07, ai: { state: 'Active', weight: 1 / 3, endsAtUtc: '2027-01-24T10:00:00Z', reviews: [riskReview(), riskReview({ id: 'r0', crashed: false })] } }));
    await showView(fixture, 'weltlage');
    expect(text(fixture, 'risk-ai')).toContain('Weltlage laut KI: 12 %');
    expect(text(fixture, 'risk-ai')).toContain('die App allein käme auf 5 %');
    expect(text(fixture, 'risk-state')).toContain('Zählt zu 33 % mit');
    expect(text(fixture, 'danger-bubble')).toContain('9 %');
    expect(text(fixture, 'danger-bubble')).toContain('Frist im Januar');
    expect(el(fixture, 'danger-bubble')!.querySelector('a')!.getAttribute('href')).toBe('https://a.example/1');
    expect(text(fixture, 'danger-taiwan')).toContain('ohne geprüfte Quelle');
    expect(text(fixture, 'danger-nature')).toContain('nichts gefunden');
    expect(text(fixture, 'risk-past')).toContain('kein Absturz');
    expect((fixture.nativeElement as HTMLElement).querySelector('[data-testid^="gauge-"]')!.textContent).toContain('MOVE Index: 118');
    expect(text(fixture, 'gauge-baltic')).toContain('ohne geprüfte Quelle');
  });

  it('startet eine Prüfung, zeigt sie als laufend und stellt die wöchentliche ein', async () => {
    const { http, fixture, reload } = open();
    await showView(fixture, 'weltlage');
    el(fixture, 'risk-start')!.click();
    const started = http.expectOne('/api/risk/reviews');
    expect(started.request.body).toEqual({ provider: 'gemini' });
    started.flush(null);
    reload(riskView({ ai: { running: true } }));
    expect(el(fixture, 'risk-running')).not.toBeNull();
    expect(el(fixture, 'risk-start')).toBeNull();
    fixture.destroy();
  });

  it('merkt sich die wöchentliche Prüfung und meldet, was schiefging', async () => {
    const { http, fixture, reload } = open();
    await showView(fixture, 'weltlage');
    el(fixture, 'risk-weekly')!.querySelector('input')!.click();
    const saved = http.expectOne('/api/risk/settings');
    expect(saved.request.body).toEqual({ weekly: true, provider: 'gemini' });
    saved.flush(null);
    http.expectOne('/api/risk/renew').flush({ started: true });
    reload(riskView({ ai: { weekly: true, error: 'Kein Guthaben.' } }));
    expect(text(fixture, 'risk-error')).toContain('Kein Guthaben.');
  });

  it('bietet ohne Schlüssel erst einen Knopf an und sagt bei fehlenden Daten, was fehlt', async () => {
    const none = riskView().ai.providers.map((p) => ({ ...p, hasKey: false }));
    const { fixture } = open(riskView({ chance: null, level: null, app: null, ai: { providers: none } }));
    expect(text(fixture, 'risk-missing')).toContain('FRED');
    expect(el(fixture, 'risk-signs')).toBeNull();
    await showView(fixture, 'weltlage');
    el(fixture, 'risk-setup')!.click();
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('ks-ai-key')).not.toBeNull();
  });

  it('führt von der Marktlage Aktien zur Erklärung', () => {
    const { fixture } = open(riskView({ chance: 0.25, level: 'High', app: crashResult({ chance: 0.25 }) }), RiskTeaser);
    expect(text(fixture, 'risk-level')).toBe('hoch');
    expect(el(fixture, 'risk-link')!.getAttribute('href')).toBe('/markt/aktien/lage/black-swan');
  });
});
