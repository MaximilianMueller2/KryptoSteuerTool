import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { el, setup, text } from '../../../testing';
import { cards, facts, profile, sheet } from '../testing';
import { CoinPage } from './coin-page';

describe('CoinPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<CoinPage>;
  const params = new BehaviorSubject(convertToParamMap({ symbol: 'BTC' }));
  const query = new BehaviorSubject(convertToParamMap({}));

  function open(symbol: string): void {
    params.next(convertToParamMap({ symbol }));
    query.next(convertToParamMap({}));
    const s = setup(CoinPage, [{ provide: ActivatedRoute, useValue: { paramMap: params, queryParamMap: query } }]);
    http = s.http;
    fixture = s.create();
    fixture.detectChanges();
    http.expectOne('/api/coins').flush(cards);
    http.expectOne('/api/forecast/coins').flush([{ symbol: 'BTC', name: 'Bitcoin' }]);
  }

  it('zeigt auf einen Blick Kurzfassung, Stärken, Risiken und Zahlen', () => {
    open('BTC');
    http.expectOne('/api/coins/BTC').flush(sheet());
    fixture.detectChanges();
    expect(text(fixture, 'title')).toContain('Bitcoin');
    expect(text(fixture, 'summary')).toBe('Digitales Geld.');
    expect(text(fixture, 'strengths')).toContain('Grund Speed');
    expect(text(fixture, 'score-Established')).toContain('offen');
    expect(text(fixture, 'pro')).toContain('Feste Menge');
    expect(text(fixture, 'contra')).toContain('Quantencomputer');
    expect(text(fixture, 'numbers')).toContain('Mehr als 21 Mio. wird es nie geben.');
    expect(el(fixture, 'to-forecast')!.getAttribute('href')).toBe('/markt/krypto/prognose?coin=BTC');
    expect(text(fixture, 'sources')).toContain('27.12.2026');
  });

  it('beantwortet in den weiteren Ansichten jede Frage', () => {
    open('BTC');
    http.expectOne('/api/coins/BTC').flush(sheet());
    query.next(convertToParamMap({ ansicht: 'dahinter' }));
    fixture.detectChanges();
    for (const part of ['Senden und aufbewahren.', 'Satoshi Nakamoto.', 'Geld ohne Staat.', 'Schutz vor Inflation.']) expect(text(fixture, 'answers')).toContain(part);
    query.next(convertToParamMap({ ansicht: 'zukunft' }));
    fixture.detectChanges();
    for (const part of ['Größter Coin.', 'Wertspeicher.', 'Quantenschutz.', 'Mining-Pools']) expect(text(fixture, 'answers')).toContain(part);
  });

  it('stellt einen zweiten Coin daneben', () => {
    open('BTC');
    http.expectOne('/api/coins/BTC').flush(sheet());
    fixture.detectChanges();
    fixture.componentInstance['compare']('NEU');
    http.expectOne('/api/coins/NEU').flush(sheet({ symbol: 'NEU', profile: profile({ symbol: 'NEU', scores: profile().scores.map((s) => ({ ...s, value: 5, why: 'Weil neu' })) }) }));
    fixture.detectChanges();
    expect(text(fixture, 'score-Speed')).toContain('Grund Speed');
    expect(text(fixture, 'score-Speed')).toContain('Weil neu');
    expect(el(fixture, 'score-Speed')!.querySelector('[data-testid="other"]')!.getAttribute('aria-label')).toContain('5 von 5');
  });

  it('zeigt ohne Steckbrief die Beschreibung von CoinGecko und kennzeichnet sie', () => {
    open('XYZ');
    http.expectOne('/api/coins/XYZ').flush(sheet({ symbol: 'XYZ', profile: null, brief: { name: 'Xyz', about: 'A network.', categories: ['Gaming'], website: 'https://xyz.example', since: 2021 }, facts: facts({ change1y: null }) }));
    fixture.detectChanges();
    expect(text(fixture, 'brief')).toContain('A network.');
    expect(text(fixture, 'brief')).toContain('CoinGecko');
    expect(el(fixture, 'strengths')).toBeNull();
    expect(el(fixture, 'to-forecast')).toBeNull();
  });

  it('lädt beim Wechsel zu einem anderen Coin neu und sagt, wenn es ihn nicht gibt', () => {
    open('BTC');
    http.expectOne('/api/coins/BTC').flush(sheet());
    params.next(convertToParamMap({ symbol: 'NIX' }));
    fixture.detectChanges();
    http.expectOne('/api/coins/NIX').flush(null, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    expect(text(fixture, 'missing')).toContain('NIX');
    expect(el(fixture, 'title')).toBeNull();
    TestBed.inject(HttpTestingController).verify();
  });

  it('zeigt ohne aktuelle Zahlen trotzdem den Steckbrief', () => {
    open('BTC');
    http.expectOne('/api/coins/BTC').flush(sheet({ facts: null, profile: profile() }));
    fixture.detectChanges();
    expect(text(fixture, 'summary')).toBe('Digitales Geld.');
    expect(text(fixture, 'numbers')).toContain('gerade nicht');
  });
});
