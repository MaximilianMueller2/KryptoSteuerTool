import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { BehaviorSubject } from 'rxjs';
import { el, setup, text } from '../../../testing';
import { bitcoinView } from '../../bitcoin/testing';
import { boardOf, factorOf, recordOf, valueView } from '../testing';
import { IndicatorPage } from './indicator-page';

describe('IndicatorPage', () => {
  afterEach(() => localStorage.clear());

  const open = async (kind: string, params: Record<string, string> = {}, board = boardOf()) => {
    const query = new BehaviorSubject(convertToParamMap(params));
    const route = { snapshot: { data: { class: kind }, queryParamMap: query.value }, queryParamMap: query };
    const { http, create } = setup(IndicatorPage, [{ provide: ActivatedRoute, useValue: route }]);
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const fixture = create();
    fixture.detectChanges();
    http.expectOne(`/api/market/indicators/${kind}`).flush(board);
    fixture.detectChanges();
    const to = async (next: Record<string, string>) => { query.next(convertToParamMap(next)); fixture.detectChanges(); await fixture.whenStable(); };
    return { http, fixture, navigate, to };
  };
  /** Der Wert wird nach der Tafel noch einmal mit seinem Tag geladen; die erste Anfrage ist dann hinfällig. */
  const answer = async ({ http, fixture }: Awaited<ReturnType<typeof open>>, url: string, view = valueView()) => {
    http.match((r) => r.url === url).filter((r) => !r.cancelled).forEach((r) => r.flush(view));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  it('zeigt für einen Aktienmarkt, was anschlägt und ob es früher half', async () => {
    const page = await open('stocks', { wert: 'germany' });
    await answer(page, '/api/market/indicators/stocks/germany');
    const { fixture } = page;
    expect(text(fixture, 'value-now')).toContain('Deutschland');
    expect(text(fixture, 'value-now')).toContain('Schlusskursen bis 24.12.2026');
    expect(text(fixture, 'active-signals')).toContain('Ein bewährtes positives Signal schlägt gerade an');
    expect(text(fixture, 'verdict-mayer-low')).toContain('In 21 von 22 Aktienmärkten');
    expect(text(fixture, 'signals-rest')).toContain('RSI über 70 Warnung');
    expect(text(fixture, 'glance-momentum')).toContain('74 · überkauft');
    expect(el(fixture, 'only-bitcoin')).toBeNull();
    expect(localStorage.getItem('ks-wert-stocks')).toBe('germany');

    await page.to({ wert: 'germany', ansicht: 'bewertung' });
    expect(text(fixture, 'chart-mayer')).toContain('Half in beiden Zeiträumen');
    expect(text(fixture, 'chart-mayer')).toContain('gerade der Fall');
    await page.to({ wert: 'germany', ansicht: 'bilanz' });
    expect(text(fixture, 'track-record')).toContain('1 von 4 Signalen halfen in beiden Zeiträumen');
    expect(text(fixture, 'record-rsi-high')).toContain('24 von 24');
    expect(text(fixture, 'record-relative-up')).toContain('zu selten');
    expect(text(fixture, 'record-limit')).toContain('gemeinsam');
    await page.to({ wert: 'germany', ansicht: 'monate' });
    expect(text(fixture, 'returns')).toContain('2026');
    expect(el(fixture, 'ret-asset')).toBeNull();
    page.http.expectNone('/api/market/returns');
  });

  it('verbindet Kurssignale mit Bewertung, Stimmung und Umfeld', async () => {
    const page = await open('stocks', { wert: 'germany' });
    page.http.match((r) => r.url === '/api/market/factors/stocks/germany').filter((r) => !r.cancelled).forEach((r) => r.flush(factorOf({ missing: ['cape'] })));
    await answer(page, '/api/market/indicators/stocks/germany');
    const { fixture } = page;
    expect(text(fixture, 'active-signals')).toContain('2 bewährte positive Signale');
    expect(text(fixture, 'signals-rest')).toContain('Deutschland: hier umgekehrt');
    expect(text(fixture, 'glance-stimmung')).toContain('18 · Angst');
    expect(text(fixture, 'factors-missing')).toContain('CAPE');

    await page.to({ wert: 'germany', ansicht: 'bewertung' });
    expect(text(fixture, 'chart-buffett')).toContain('Alle US-Unternehmen zusammen kosten 247 %');
    expect(text(fixture, 'later-buffett')).toContain('in beiden Zeiträumen besser als nach teuren. Heute gilt: teuer.');
    expect(text(fixture, 'later-buffett')).toContain('kam nicht vor');
    expect(text(fixture, 'later-buffett')).toContain('nur 2 und 3 Zeiträume');
    expect(text(fixture, 'chart-mayer')).toContain('Mayer Multiple');
    await page.to({ wert: 'germany', ansicht: 'makro' });
    expect(text(fixture, 'chart-curve')).toContain('umgekehrt');
    await page.to({ wert: 'germany', ansicht: 'monate' });
    expect(text(fixture, 'season')).toContain('7 von 12 Monaten');
    expect(text(fixture, 'winter')).toContain('In 21 von 22 Aktienmärkten');
    await page.to({ wert: 'germany', ansicht: 'bilanz' });
    expect(text(fixture, 'track-record')).toContain('1 von 4 Signalen');
    expect(text(fixture, 'fact-record')).toContain('2 von 2 Signalen');
    expect(text(fixture, 'fact-limit')).toContain('USA');
  });

  it('merkt sich die Wahl, prüft sie aber', async () => {
    localStorage.setItem('ks-wert-stocks', 'germany');
    const page = await open('stocks');
    await answer(page, '/api/market/indicators/stocks/germany');
    expect(text(page.fixture, 'value-now')).toContain('Deutschland');
    await page.to({ wert: 'gibtsnicht' });
    await answer(page, '/api/market/indicators/stocks/world', valueView({ id: 'world', name: 'Aktien weltweit' }));
    expect(text(page.fixture, 'value-now')).toContain('Aktien weltweit');
  });

  it('nimmt für Monatswerte deren eigenes Zeugnis', async () => {
    const page = await open('commodities', { wert: 'copper', ansicht: 'bilanz' }, boardOf({
      assets: [{ id: 'copper', name: 'Kupfer', note: '', group: 'Industriemetalle', monthly: true, day: '2026-11-01', active: [] }], monthRecords: [recordOf({ id: 'above-10m', indicator: 'month10', level: null })],
    }));
    await answer(page, '/api/market/indicators/commodities/copper', valueView({ id: 'copper', name: 'Kupfer', monthly: true, unit: 'Tonne' }));
    expect(text(page.fixture, 'value-now')).toContain('Monatsmitteln bis');
    expect(text(page.fixture, 'track-record')).toContain('1 von 1');
    expect(text(page.fixture, 'record-above-10m')).toContain('Über dem Schnitt von zehn Monaten');
    expect(text(page.fixture, 'record-limit')).toContain('Monatswerten');
  });

  it('zeigt bei Krypto den gewählten Coin mit laufendem Kurs und sonst die Bitcoin-Ansichten', async () => {
    const coins = boardOf({ assets: [{ id: 'btc', name: 'Bitcoin', note: '', group: '', monthly: false, day: '2026-12-27', active: [] }, { id: 'eth', name: 'Ethereum', note: '', group: '', monthly: false, day: '2026-12-27', active: [] }] });
    const page = await open('crypto', { coin: 'ETH' }, coins);
    page.http.match((r) => r.url === '/api/prices/live').forEach((r) => r.flush({ atUtc: '2026-12-28T12:00:00Z', eurPrices: { ETH: 1441 } }));
    await answer(page, '/api/market/indicators/crypto/eth', valueView({ id: 'eth', name: 'Ethereum', currency: 'USD', unit: '', compared: 'Bitcoin' }));
    expect(text(page.fixture, 'value-now')).toContain('1.441 €');
    expect(text(page.fixture, 'only-bitcoin')).toContain('nur für Bitcoin');

    // Ein Verweis auf eine Bitcoin-Ansicht ohne Coin meint Bitcoin, obwohl zuletzt Ethereum gewählt war.
    await page.to({ ansicht: 'zyklus' });
    page.http.expectOne('/api/bitcoin/refresh').flush(bitcoinView());
    page.fixture.detectChanges();
    expect(el(page.fixture, 'btc-price')).not.toBeNull();
    expect(page.navigate).toHaveBeenCalledWith([], expect.objectContaining({ queryParams: { coin: 'BTC' } }));
  });

  it('sagt, wenn zu einem Wert noch keine Kurse da sind', async () => {
    const page = await open('stocks', {}, boardOf({ assets: [], records: [], missing: ['Aktien weltweit'] }));
    page.http.match((r) => r.url.endsWith('/stocks/world')).filter((r) => !r.cancelled).forEach((r) => r.flush(null, { status: 404, statusText: 'Not Found' }));
    page.fixture.detectChanges();
    expect(text(page.fixture, 'value-failed')).toContain('noch keine Kurse');
    expect(el(page.fixture, 'value-now')).toBeNull();
  });
});
