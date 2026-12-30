import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { of } from 'rxjs';
import { EquitySheet } from '../../../core/api/equities-api';
import { el, setup, text } from '../../../testing';
import { equityCard, equitySheet, missing } from '../testing';
import { EquityPage } from './equity-page';

describe('EquityPage', () => {
  async function open(answer: EquitySheet | number) {
    const { http, create } = setup(EquityPage, [{ provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ id: 'muster' })), snapshot: {} } }]);
    const fixture = create();
    fixture.detectChanges();
    await fixture.whenStable();
    const request = http.expectOne('/api/equities/muster');
    if (typeof answer === 'number') request.flush(null, { status: answer, statusText: 'x' });
    else request.flush(answer);
    fixture.detectChanges();
    return { http, fixture };
  }

  it('zeigt Kurs, fünf Antworten, Warnung, verlangtes Wachstum und Jahre', async () => {
    const { fixture } = await open(equitySheet());
    expect(text(fixture, 'title')).toBe('Muster MSTR');
    expect(text(fixture, 'cap')).toMatch(/Börsenwert 1.Bio/);
    expect(fixture.nativeElement.querySelectorAll('ks-check-row')).toHaveLength(5);
    expect(text(fixture, 'check-Price')).toContain('teuer');
    expect(text(fixture, 'check-Price')).toContain('P/S Ratio nur zur Info');
    expect(text(fixture, 'warning')).toContain('immer mehr Aktien');
    expect(text(fixture, 'implied')).toContain('etwa das bisherige Tempo');
    expect(el(fixture, 'years-1')?.querySelectorAll('.bar.negative')).toHaveLength(1);
    expect(el(fixture, 'sec-set')).not.toBeNull();
    expect(text(fixture, 'stock-ranges')).toMatch(/7 Tagen.*78 bis 82.€.*weiter Bereich 76 bis 84.€/);
    expect(text(fixture, 'stock-ranges')).not.toContain('höher als heute');
    expect(text(fixture, 'results')).toContain('um den');
    expect(text(fixture, 'insider')).toContain('Keine Käufe');
    expect(text(fixture, 'forces')).toMatch(/Vor allem die Firma und ihre Branche.*Gesamtmarkt.*31.%.*nach Quartalszahlen/);
    expect(text(fixture, 'chart-context')).toContain('vom Gesamtmarkt');
  });

  it('sagt ohne E-Mail-Adresse, was fehlt, und lädt nach dem Speichern neu', async () => {
    const calm = equitySheet().check.questions[4];
    const { http, fixture } = await open(equitySheet({ state: 'NoContact', eventsState: 'NoContact', results: null, insider: null, numbers: null, cik: null, sec: { hasContact: false, error: null }, check: { questions: [missing('Growth'), missing('Profit'), missing('Price'), missing('Solid'), calm], marketCapUsd: null, implied: null, warnings: [] } }));
    expect(text(fixture, 'open')).toMatch(/Wächst es\? Verdient es gut\? Ist es teuer\? Ist es solide\?.*E-Mail-Adresse/);
    expect(el(fixture, 'check-Growth')).toBeNull();
    expect(text(fixture, 'check-Calm')).toContain('schwankt wenig');
    expect(el(fixture, 'years')).toBeNull();
    expect(el(fixture, 'results')).toBeNull();
    expect(el(fixture, 'stock-ranges')).not.toBeNull();
    expect(text(fixture, 'sec-setup')).toContain('sonst an niemanden');

    const input = el(fixture, 'sec-contact') as HTMLInputElement;
    input.value = ' a@b.example ';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    (el(fixture, 'sec-save') as HTMLButtonElement).click();
    const first = http.expectOne('/api/equities/contact');
    expect(first.request.body).toEqual({ contact: 'a@b.example' });
    first.flush({ detail: 'Die SEC hat die Anfrage mit dieser Adresse abgelehnt.' }, { status: 400, statusText: 'x' });
    fixture.detectChanges();
    expect(text(fixture, 'sec-error')).toContain('abgelehnt');

    (el(fixture, 'sec-save') as HTMLButtonElement).click();
    http.expectOne('/api/equities/contact').flush(null);
    await fixture.whenStable();
    http.expectOne('/api/equities/muster').flush(equitySheet());
    fixture.detectChanges();
    expect(el(fixture, 'years')).not.toBeNull();
  });

  it('zeigt die Korrektur der KI und auf Wunsch wieder nur die Rechnung der App', async () => {
    const ai = { analysisId: 'a', provider: 'gemini' as const, createdAtUtc: '2026-12-28T10:00:00Z', state: 'Active' as const, weight: 0.5, endsAtUtc: '2027-01-04T10:00:00Z', event: null, model: null, stock: [{ days: 7, p10: 0, p25: 5, p75: 10, p90: 15 }] };
    const { fixture } = await open(equitySheet({ ai }));
    expect(fixture.nativeElement.querySelector('ks-ai-forecast')).not.toBeNull();
    expect(text(fixture, 'stock-ranges')).toMatch(/7 Tagen.*84 bis 88.€/);
    expect(text(fixture, 'stock-ranges')).toMatch(/1 Monat.*76 bis 84.€/);
    expect(text(fixture, 'stock-ranges')).toContain('höchstens zur Hälfte');
    el(fixture, 'ai-switch')!.querySelectorAll('button')[1].click();
    fixture.detectChanges();
    expect(text(fixture, 'stock-ranges')).toMatch(/7 Tagen.*78 bis 82.€/);
    expect(text(fixture, 'stock-ranges')).toContain('sagt die Spanne nicht');
  });

  it('bietet ohne Spanne keine Prüfung durch eine KI an', async () => {
    const { fixture } = await open(equitySheet({ forecast: null }));
    expect(fixture.nativeElement.querySelector('ks-ai-forecast')).toBeNull();
  });

  it('nennt unbekannte Aktien und Störungen', async () => {
    const { fixture } = await open(404);
    expect(text(fixture, 'missing')).toContain('kennt die App nicht');
  });

  it('zeigt eine Aktie ohne Kurs', async () => {
    const { fixture } = await open(equitySheet({ card: equityCard({ priceEur: null, priceUsd: null }) }));
    expect(fixture.nativeElement.querySelector('.price')).toBeNull();
    expect(el(fixture, 'stock-ranges')).toBeNull();
  });

  it('sagt, wenn die Meldungen noch gelesen werden', async () => {
    const { fixture } = await open(equitySheet({ eventsState: 'Loading', results: null, insider: null }));
    expect(text(fixture, 'events-open')).toContain('gerade gelesen');
  });

  it('lädt den Chart erst beim Aufklappen', async () => {
    const { http, fixture } = await open(equitySheet());
    const details = el(fixture, 'chart') as HTMLDetailsElement;
    http.expectNone('/api/charts/asset/equities/muster/4h');
    details.open = true;
    details.dispatchEvent(new Event('toggle'));
    fixture.detectChanges();
    http.expectOne('/api/charts/study/equities');
    http.expectOne('/api/charts/asset/equities/muster/4h').flush({ view: null, gap: 'Mismatch', candles: 0, needed: 150 });
    await fixture.whenStable();
    expect(text(fixture, 'chart-gap')).toContain('passt nicht zum Kurs');
  });
});
