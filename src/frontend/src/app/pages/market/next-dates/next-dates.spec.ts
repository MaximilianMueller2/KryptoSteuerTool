import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CalendarView, EventKind } from '../../../core/api/market-api';
import { addDays } from '../../../core/charts/scales';
import { el, text } from '../../../testing';
import { berlinDay } from '../date-readings';
import { NextDates } from './next-dates';

describe('NextDates', () => {
  const today = berlinDay(new Date());
  const kind = (id: string, name: string, assets: string[], ...inDays: number[]): EventKind =>
    ({ id, name, about: `Warum ${name}`, assets, source: 'EIA', url: 'https://www.eia.gov/', next: inDays.map((n) => ({ day: addDays(today, n), atUtc: `${addDays(today, n)}T15:30:00Z` })) });
  const view: CalendarView = { asOf: '2026-12-28', kinds: [kind('oilstock', 'Öllager', ['oil'], 1, 8), kind('fed', 'Zinsentscheid', ['oil', 'gold'], 20)], ended: [kind('opec', 'Treffen der OPEC+', ['oil'])] };

  function open(assets: string[]) {
    TestBed.configureTestingModule({ imports: [NextDates], providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(NextDates);
    fixture.componentRef.setInput('assets', assets);
    fixture.componentRef.setInput('title', 'Termine: Öl');
    fixture.detectChanges();
    return { fixture, call: TestBed.inject(HttpTestingController).expectOne('/api/market/calendar') };
  }

  it('zeigt die nächsten Termine und erklärt sie erst auf Wunsch', () => {
    const { fixture, call } = open(['oil']);
    expect(el(fixture, 'next-dates')).toBeNull();
    call.flush(view);
    fixture.detectChanges();
    expect(text(fixture, 'date-oilstock')).toContain('morgen');
    expect(text(fixture, 'date-oilstock')).toContain('Warum Öllager');
    expect(el(fixture, 'date-oilstock')!.hasAttribute('open')).toBe(false);
    expect(text(fixture, 'date-fed')).toContain('in 20 Tagen');
    expect(text(fixture, 'dates-ended')).toBe('Neue Tage noch nicht bekannt: Treffen der OPEC+.');
  });

  it('lässt weg, was den Wert nicht betrifft', () => {
    const gold = open(['gold']);
    gold.call.flush(view);
    gold.fixture.detectChanges();
    expect(el(gold.fixture, 'date-oilstock')).toBeNull();
    expect(el(gold.fixture, 'dates-ended')).toBeNull();
    TestBed.resetTestingModule();
    const coffee = open(['coffee']);
    coffee.call.flush(view);
    coffee.fixture.detectChanges();
    expect(coffee.fixture.nativeElement.textContent.trim()).toBe('');
  });

  it('sagt es, wenn die Termine nicht erreichbar sind', () => {
    const { fixture, call } = open(['oil']);
    call.error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(el(fixture, 'dates-failed')).not.toBeNull();
  });
});
