import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { el, text } from '../../../testing';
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
    expect(text(fixture, 'risk-context')).toContain('(1 auffällig)');
    expect(text(fixture, 'risk-context')).toContain('Gerade ohne Daten: Bankkredite');
    expect(el(fixture, 'step-1')!.classList).toContain('now');
    expect(text(fixture, 'step-4')).toContain('kam nie vor');
    expect(text(fixture, 'risk-limits')).toContain('Von 13 Warnungen kam nach 4');
    expect(text(fixture, 'risk-definition')).toContain('niemand vorhersagen');
    expect(el(fixture, 'risk-link')).toBeNull();
  });

  it('zeigt die Gefahren der KI, die größte zuerst, mit Beleg', () => {
    const { fixture } = open(riskView({ chance: 0.07, ai: { state: 'Active', weight: 1 / 3, endsAtUtc: '2027-01-24T10:00:00Z', reviews: [riskReview(), riskReview({ id: 'r0', crashed: false })] } }));
    expect(text(fixture, 'risk-ai')).toContain('Weltlage laut KI: 12 %');
    expect(text(fixture, 'risk-ai')).toContain('die App allein käme auf 5 %');
    expect(text(fixture, 'risk-state')).toContain('Zählt zu 33 % mit');
    expect(text(fixture, 'danger-bubble')).toContain('9 %');
    expect(text(fixture, 'danger-bubble')).toContain('Frist im Januar');
    expect(el(fixture, 'danger-bubble')!.querySelector('a')!.getAttribute('href')).toBe('https://a.example/1');
    expect(text(fixture, 'danger-taiwan')).toContain('ohne geprüfte Quelle');
    expect(text(fixture, 'danger-nature')).toContain('nichts gefunden');
    expect(text(fixture, 'risk-past')).toContain('kein Absturz');
  });

  it('startet eine Prüfung, zeigt sie als laufend und stellt die wöchentliche ein', () => {
    const { http, fixture, reload } = open();
    el(fixture, 'risk-start')!.click();
    const started = http.expectOne('/api/risk/reviews');
    expect(started.request.body).toEqual({ provider: 'gemini' });
    started.flush(null);
    reload(riskView({ ai: { running: true } }));
    expect(el(fixture, 'risk-running')).not.toBeNull();
    expect(el(fixture, 'risk-start')).toBeNull();
    fixture.destroy();
  });

  it('merkt sich die wöchentliche Prüfung und meldet, was schiefging', () => {
    const { http, fixture, reload } = open();
    el(fixture, 'risk-weekly')!.querySelector('input')!.click();
    const saved = http.expectOne('/api/risk/settings');
    expect(saved.request.body).toEqual({ weekly: true, provider: 'gemini' });
    saved.flush(null);
    http.expectOne('/api/risk/renew').flush({ started: true });
    reload(riskView({ ai: { weekly: true, error: 'Kein Guthaben.' } }));
    expect(text(fixture, 'risk-error')).toContain('Kein Guthaben.');
  });

  it('bietet ohne Schlüssel erst einen Knopf an und sagt bei fehlenden Daten, was fehlt', () => {
    const none = riskView().ai.providers.map((p) => ({ ...p, hasKey: false }));
    const { fixture } = open(riskView({ chance: null, level: null, app: null, ai: { providers: none } }));
    expect(text(fixture, 'risk-missing')).toContain('FRED');
    expect(el(fixture, 'risk-signs')).toBeNull();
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
