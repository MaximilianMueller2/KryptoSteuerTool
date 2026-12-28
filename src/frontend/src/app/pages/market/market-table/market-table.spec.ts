import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { MarketRow } from '../../../core/api/market-api';
import { el, text } from '../../../testing';
import { euroAsset } from '../testing';
import { MarketTable } from './market-table';

describe('Vergleich der Aktienmärkte', () => {
  const row = (change: Partial<MarketRow>): MarketRow => ({ id: 'us', name: 'USA', group: 'Nordamerika', dividend: { yield: 1.18, rank: 3 }, rate: 4.97, rateChange: 0.49, tie: 0.98, ...change });

  function open() {
    TestBed.configureTestingModule({ imports: [MarketTable], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), { provide: ActivatedRoute, useValue: {} }] });
    const fixture = TestBed.createComponent(MarketTable);
    fixture.componentRef.setInput('assets', [euroAsset({ id: 'us', year: 19.5 }), euroAsset({ id: 'japan', year: 23.2 }), euroAsset({ id: 'taiwan', year: null })]);
    fixture.detectChanges();
    const order = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('tbody th')].map((h) => h.textContent);
    return { fixture, order, request: TestBed.inject(HttpTestingController).expectOne('/api/market/table') };
  }

  it('sortiert nach jeder Spalte und stellt Fehlendes ans Ende', () => {
    const { fixture, order, request } = open();
    request.flush([row({}), row({ id: 'taiwan', name: 'Taiwan', rate: null, rateChange: null, tie: 0.72 }), row({ id: 'japan', name: 'Japan', dividend: null, rate: 2.64, rateChange: -0.01, tie: 0.77 })]);
    fixture.detectChanges();
    expect(order()).toEqual(['Japan', 'USA', 'Taiwan']);
    el(fixture, 'sort-rate')!.click();
    fixture.detectChanges();
    expect(order()).toEqual(['USA', 'Japan', 'Taiwan']);
    el(fixture, 'sort-rate')!.click();
    fixture.detectChanges();
    expect(order()).toEqual(['Japan', 'USA', 'Taiwan']);
    expect(el(fixture, 'sort-rate')!.closest('th')!.getAttribute('aria-sort')).toBe('ascending');
    el(fixture, 'sort-name')!.click();
    fixture.detectChanges();
    expect(order()).toEqual(['Japan', 'Taiwan', 'USA']);
    expect(text(fixture, 'row-us')).toMatch(/USA.*\+19,5 %.*1,2 %.*eher teuer.*5,0 %.*\+0,5 in 6 Mon\..*98.*fast wie die Welt/);
    expect(el(fixture, 'row-japan')!.querySelector('a')!.getAttribute('href')).toContain('wert=japan&ansicht=genau');
  });

  it('sagt, wenn der Vergleich nicht erreichbar ist', () => {
    const { fixture, request } = open();
    request.error(new ProgressEvent('error'));
    fixture.detectChanges();
    expect(el(fixture, 'table-failed')).not.toBeNull();
  });
});
