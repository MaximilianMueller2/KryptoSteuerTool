import { provideRouter } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { HomePage, buildSteps } from './home-page';
import { setup, text } from '../testing';
import { Overview } from '../api/models';

const empty: Overview = {
  accounts: 0, transactions: 0, years: [], imports: [], prices: 0, ecbRatesUntil: null, openFindings: 0, missingPrices: 0, findingsByKind: {},
};
const imported: Overview = {
  ...empty,
  accounts: 2,
  transactions: 5782,
  years: [2024, 2025, 2026],
  imports: [{ id: 'i', source: 'bitget-csv', fileName: 'f.csv', accountId: 'a', account: 'Bitget', status: 'Committed', createdAtUtc: '2026-11-28T10:00:00Z', new: 5009 }],
  openFindings: 14,
  missingPrices: 2,
};

describe('buildSteps', () => {
  it('ohne Daten ist nur der Import zu tun, die übrigen Schritte sind gesperrt', () => {
    const steps = buildSteps(empty);
    expect(steps.map((s) => s.state)).toEqual(['action', 'blocked', 'blocked', 'blocked']);
  });

  it('mit Daten zeigt es fehlende Kurse, offene Punkte und das letzte Jahr', () => {
    const steps = buildSteps(imported);
    expect(steps.map((s) => s.state)).toEqual(['done', 'action', 'action', 'todo']);
    expect(steps[0].text).toContain('5782');
    expect(steps[2].text).toContain('14 Punkte');
    expect(steps[3].query).toEqual({ jahr: 2026 });
  });

  it('ein nicht übernommener Import bleibt eine offene Aufgabe', () => {
    const steps = buildSteps({ ...imported, imports: [{ ...imported.imports[0], status: 'Pending' }] });
    expect(steps[0].state).toBe('action');
    expect(steps[0].text).toContain('wartet');
  });

  it('ohne fehlende Kurse und ohne Befunde sind die Schritte 2 und 3 erledigt', () => {
    const steps = buildSteps({ ...imported, openFindings: 0, missingPrices: 0, prices: 0 });
    expect(steps.map((s) => s.state)).toEqual(['done', 'optional', 'done', 'todo']);
  });
});

describe('HomePage', () => {
  it('lädt die Übersicht und hebt den nächsten Schritt hervor', async () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const { http, create } = setup(HomePage);
    const fixture = create();
    http.expectOne('/api/overview').flush(imported);
    await fixture.whenStable();

    const step2 = (fixture.nativeElement as HTMLElement).querySelector('[data-testid="step-2"]') as HTMLElement;
    expect(step2.classList).toContain('next');
    expect(text(fixture, 'step-1')).toContain('5782 Buchungen');
    expect(text(fixture, 'step-4')).toContain('Report 2026 öffnen');
  });
});
