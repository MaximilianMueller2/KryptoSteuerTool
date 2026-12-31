import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { WealthPage } from './wealth-page/wealth-page';
import { WealthHistoryView, WealthPosition, WealthView } from '../../core/api/wealth-api';
import { Holding } from '../../core/api/models';
import { el, setup, showView, text } from '../../testing';
import { parseAmount } from './amount';
import { changeIn, coinsOf, courseOf, dayWatch, isComparable, isCurrent, isLive, mergeCoins, periods, returnIn, valueOf, withLive } from './wealth-classes';

const position = (over: Partial<WealthPosition>): WealthPosition => ({
  class: 'Crypto', name: 'Bitcoin', symbol: 'BTC', accountId: 'a1', account: 'Börse', quantity: 0.5, priceEur: 50000, valueEur: 25000, valuedOn: null, costEur: 20000,
  basis: 'Exchange', uncertain: false, assetId: 'x1', possessionId: null, coin: null, coinPerUnit: null, ...over,
});
/** Zwei Tage: 20.000 € eingezahlt, 4.000 € Gewinn; ein Kredit ab dem zweiten Tag. */
const past = (over: Partial<WealthHistoryView> = {}): WealthHistoryView => ({
  start: '2026-12-25', withoutPrice: [], incomplete: false, ...over,
  classes: over.classes ?? [{ class: 'Crypto', values: [21000, 24000], gain: [1000, 4000] }, { class: 'Debt', values: [null, -1000], gain: null }],
});
const view = (over: Partial<WealthView> = {}): WealthView => ({
  atUtc: '2026-12-26T10:00:00Z', totalEur: 24000, cashHints: [], problems: [],
  groups: [
    { class: 'Crypto', valueEur: 25000, positions: [position({}), position({ name: 'ZZZ', symbol: 'ZZZ', priceEur: null, valueEur: null, costEur: null })], withoutValue: ['ZZZ'] },
    { class: 'Debt', valueEur: -1000, withoutValue: [], positions: [position({ class: 'Debt', name: 'Kredit', symbol: null, quantity: null, priceEur: null, valueEur: 1000, valuedOn: '2026-12-01', costEur: null, basis: 'Manual', assetId: null, possessionId: 'p1' })] },
  ],
  ...over,
});

const holding = (over: Partial<Holding>): Holding => ({
  accountId: 'a1', account: 'Börse', asset: 'BTC', quantity: 0.5, costEur: 20000, lots: 1, oldestAcquired: '2024-01-01', nextTaxFreeFrom: '2025-01-02', taxFreeQuantity: 0.5, allTaxFreeFrom: '2025-01-02', open: false, ...over,
});

async function open(v: WealthView, history: WealthHistoryView | null = null, holdings: Holding[] = [], look = 'ueberblick') {
  const { http, create } = setup(WealthPage);
  const fixture = create();
  await showView(fixture, look);
  http.expectOne('/api/wealth').flush(v);
  http.expectOne('/api/wealth/history').flush(history);
  http.expectOne('/api/tax/holdings').flush(holdings);
  await fixture.whenStable();
  const type = (id: string, value: string) => {
    const input = el(fixture, id) as HTMLInputElement;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const click = async (id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  return { http, fixture, type, click };
}

describe('Cockpit', () => {
  it('zeigt Summe, Anteile, Gewinn und nennt Positionen ohne Kurs', async () => {
    const { fixture } = await open(view());
    expect(text(fixture, 'total')).toBe('24.000 €');
    expect(text(fixture, 'shares')).toContain('100 %');
    expect(text(fixture, 'without-value')).toContain('ZZZ');
    expect(el(fixture, 'pie-debt')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('ks-wealth-summary a').getAttribute('href')).toBe('/cockpit#bereich-Crypto');
    await showView(fixture, 'bestand');
    expect(text(fixture, 'group-Crypto')).toContain('+5.000 € (+25,0 %)');
    expect(text(fixture, 'group-Crypto')).toContain('kein Kurs');
    expect(text(fixture, 'group-Debt')).toContain('Wert vom 01.12.2026');
    await showView(fixture, 'verlauf');
    expect(el(fixture, 'history-start')).not.toBeNull();
  });

  it('zeigt je Unterseite ihren Namen und ihre Frage; Verweise auf einen Abschnitt führen auf die richtige', async () => {
    const { fixture } = await open(view());
    expect(text(fixture, 'title')).toBe('Vermögen');
    expect(el(fixture, 'group-Crypto')).toBeNull();
    const next = () => el(fixture, 'next-page')!.getAttribute('href');
    expect(next()).toBe('/cockpit?ansicht=bestand');
    const router = TestBed.inject(Router);
    await router.navigate([], { fragment: 'bereich-Debt' });
    fixture.detectChanges();
    expect(text(fixture, 'title')).toBe('Bestand');
    expect(el(fixture, 'group-Debt')).not.toBeNull();
    // Ohne Wertpapiere sagt die Streuung, was fehlt, statt zu verschwinden.
    await router.navigate([], { fragment: 'depot' });
    fixture.detectChanges();
    expect(text(fixture, 'no-depot')).toContain('Sobald dein Depot dabei ist');
    expect(next()).toBe('/finanzplan');
  });

  it('klappt Reste unter 1 € ein, Ungeklärtes und Coins ohne Kurs bleiben sichtbar', async () => {
    const dust = position({ name: 'DUST', symbol: 'DUST', quantity: 1, priceEur: 0.1, valueEur: 0.1 });
    const { fixture } = await open(view({ groups: [{ class: 'Crypto', valueEur: 25000.1, positions: [position({}), dust], withoutValue: [] }] }), null, [holding({}), holding({ asset: 'DUST' }), holding({ asset: 'NEU' })], 'bestand');
    const rest = el(fixture, 'holdings-rest') as HTMLDetailsElement;
    expect(rest.open).toBe(false);
    expect(rest.querySelector('summary')!.textContent).toContain('(1)');
    expect([...fixture.nativeElement.querySelectorAll('.holdings > ng-container, .holdings > details > summary')].map((s: Element) => s.getAttribute('data-testid')).filter(Boolean)).toEqual(['holding-BTC', 'holding-NEU']);
  });

  it('zeigt ohne jeden Kurs weder 0 € noch einen Verlust und nennt sich nicht live', async () => {
    const lost = view({ totalEur: 0, groups: [{ class: 'Crypto', valueEur: 0, positions: [position({ priceEur: null, valueEur: null, coin: 'BTC', coinPerUnit: 1 })], withoutValue: ['Bitcoin'] }] });
    const { fixture } = await open(lost, past({ classes: [{ class: 'Crypto', values: [21000, 24000], gain: [1000, 4000] }] }));
    expect(text(fixture, 'total')).toBe('–');
    expect(text(fixture, 'shares')).toContain('kein Kurs');
    expect(fixture.nativeElement.querySelector('ks-wealth-summary').textContent).not.toContain('heute');
    expect(el(fixture, 'live')).toBeNull();
  });

  it('zeigt je Coin, was heute steuerfrei wäre, mit den Kursen der Seite', async () => {
    const { fixture } = await open(view(), null, [holding({}), holding({ asset: 'NEUCOIN' })], 'bestand');
    expect(el(fixture, 'holdings')!.closest('#bestand')).not.toBeNull();
    expect(text(fixture, 'holding-BTC')).toContain('alles steuerfrei');
    expect(text(fixture, 'holdings')).not.toContain('Lots');
    expect([...fixture.nativeElement.querySelectorAll('[data-testid="value-now"]')].map((c: Element) => c.textContent!.trim()).sort()).toEqual(['25.000,00 €', 'kein Kurs']);
    expect(text(fixture, 'price-note')).toContain('Für die Steuer');
    expect(el(fixture, 'group-Crypto')!.querySelector('.links a')!.getAttribute('href')).toBe('/cockpit#bestand');
  });

  it('zeigt den Geldfluss, sobald es einen gibt', async () => {
    const { http, fixture } = await open(view(), null, [], 'verlauf');
    expect(el(fixture, 'cash-flow')).toBeNull();
    http.expectOne('/api/wealth/cash-flow').flush({ months: [{ month: '2026-12-01', income: 0, spending: 0, dividends: 12, interest: 0, rewards: 0, fees: 0, taxes: 0, paidIn: 0, paidOut: 0 }], bankSince: null, hasCards: false, withoutValue: 0 });
    await fixture.whenStable();
    expect(el(fixture, 'cash-flow')!.closest('#geldfluss')).not.toBeNull();
    expect(text(fixture, 'flow-figures')).toContain('Dividenden');
  });

  it('lässt den Bestand ohne Coins weg', async () => {
    const { fixture } = await open(view(), null, [], 'bestand');
    expect(el(fixture, 'holdings')).toBeNull();
  });

  it('zeigt den Anteil jeder Position als Kreis, umschaltbar nach Bereich', async () => {
    const coins = ['BTC', 'ETH', 'SOL', 'XRP', 'ADA', 'DOT', 'LTC', 'UNI'].map((symbol, i) => position({ name: symbol, symbol, valueEur: 800 - i * 100 }));
    const etf = position({ class: 'Securities', name: 'Welt-ETF', symbol: 'IE0', valueEur: 400 });
    const { fixture, click } = await open(view({ groups: [{ class: 'Crypto', valueEur: 3600, positions: coins, withoutValue: ['ZZZ'] }, { class: 'Securities', valueEur: 400, positions: [etf], withoutValue: [] }] }));
    const rows = () => [...fixture.nativeElement.querySelectorAll('[data-testid="pie-row"]')].map((r: Element) => r.textContent?.replace(/\s+/g, ' ').trim());
    expect(rows()[0]).toMatch(/^BTC ?20 % ?800 €$/);
    expect(rows().length).toBe(7);
    expect(text(fixture, 'pie-rest')).toMatch(/Übrige \(2\).*7,5 %.*300 €.*LTC.*UNI/);
    expect(text(fixture, 'pie-middle')).toContain('4.000 €');
    expect(text(fixture, 'pie-without')).toContain('ZZZ');
    expect(el(fixture, 'pie-debt')).toBeNull();
    await click('pie-row');
    expect(text(fixture, 'pie-middle')).toContain('20 %');
    (el(fixture, 'pie-Securities')!.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(rows()).toEqual([expect.stringMatching(/^Welt-ETF ?100 % ?400 €$/)]);
    expect(text(fixture, 'pie-middle')).toContain('1 Position');
    expect(el(fixture, 'pie-without')).toBeNull();
  });

  it('nennt über mehrere Jahre die Rendite im Jahr und erklärt die Zahl für den ganzen Zeitraum', async () => {
    // 1.000 € lagen zwei Jahre und halbierten sich, 9.000 € kamen gestern: ein kleiner Verlust, aber −50 % für Geld von Anfang an.
    const days = 731;
    const value = (i: number) => (i < days - 1 ? 1000 - (500 * i) / (days - 2) : 9500);
    const values = Array.from({ length: days }, (_, i) => value(i));
    const gain = values.map((v, i) => v - (i < days - 1 ? 1000 : 10_000));
    const { fixture } = await open(view({ totalEur: 9500, groups: [{ class: 'Crypto', valueEur: 9500, positions: [position({ valueEur: 9500 })], withoutValue: [] }] }), past({ start: '2024-12-26', classes: [{ class: 'Crypto', values, gain }] }), [], 'verlauf');
    expect(text(fixture, 'history-rate')).toMatch(/^Rendite im Schnitt −\d+,\d % im Jahr$/);
    expect(text(fixture, 'history-whole')).toMatch(/sind das −\d+,\d %: So hätte sich Geld entwickelt/);
  });

  it('trennt im Verlauf Gewinn und Einzahlungen und rechnet mit dem laufenden Wert', async () => {
    const { fixture } = await open(view(), past({ withoutPrice: ['ZZZ'] }), [], 'verlauf');
    // Der Wert ist seit der Berechnung auf 25.000 € gestiegen: 1.000 € mehr Gewinn.
    expect(text(fixture, 'history-result')).toContain('+5.000 € Gewinn');
    expect(text(fixture, 'history-result')).toContain('25.12.2026 – heute · 19.000 € eingezahlt');
    expect(text(fixture, 'history-rate')).toMatch(/^Rendite \+2\d,\d %$/);
    expect(text(fixture, 'history-without')).toContain('ZZZ');
    expect(text(fixture, 'history-later')).toContain('Schulden ab heute');
    expect([...fixture.nativeElement.querySelectorAll('[data-testid="x-tick"]')].map((t: Element) => t.textContent)).toEqual(['25.', '26.']);
    (el(fixture, 'pick-Debt')!.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(text(fixture, 'history-new')).toContain('erst seit heute');
    await showView(fixture, 'ueberblick');
    expect(fixture.nativeElement.querySelector('ks-wealth-summary').textContent).toContain('+4.000 €');
  });

  it('sagt, wenn der Verlauf lädt, scheitert oder Kurse fehlen', async () => {
    const { http, create } = setup(WealthPage);
    const fixture = create();
    await showView(fixture, 'verlauf');
    http.expectOne('/api/wealth').flush(view());
    await fixture.whenStable();
    expect(el(fixture, 'history-loading')).not.toBeNull();
    http.expectOne('/api/wealth/history').flush('', { status: 500, statusText: 'x' });
    await fixture.whenStable();
    (el(fixture, 'history-failed')!.querySelector('button') as HTMLButtonElement).click();
    http.expectOne('/api/wealth/history').flush(past({ incomplete: true }));
    await fixture.whenStable();
    expect(el(fixture, 'history-incomplete')).not.toBeNull();
  });

  it('vergleicht nach Mitternacht nicht mit dem falschen Tag und lädt den Verlauf einmal neu', async () => {
    const late = view({ atUtc: '2026-12-26T23:30:00Z' });
    expect(isCurrent(past(), view())).toBe(true);
    expect(isCurrent(past(), late)).toBe(false);
    const watch = dayWatch();
    expect([watch(null, late), watch(past(), view()), watch(past(), late), watch(past(), late)]).toEqual([false, false, true, false]);
    const { http, fixture } = await open(late, past({ withoutPrice: ['ZZZ'] }));
    expect(fixture.nativeElement.querySelector('ks-wealth-summary').textContent).not.toContain('heute');
    http.expectOne('/api/wealth/history').flush(past({ withoutPrice: ['ZZZ'], classes: [{ class: 'Crypto', values: [21000, 24000, 24500], gain: [1000, 4000, 4500] }, { class: 'Debt', values: [null, -1000, -1000], gain: null }] }));
    await fixture.whenStable();
    expect(fixture.nativeElement.querySelector('ks-wealth-summary').textContent).toContain('+1.000 €');
  });

  it('zeigt Verluste offener Futures als eigene Zeile', async () => {
    const open1 = position({ name: 'Offene Futures', symbol: null, quantity: -200, priceEur: 0.9, valueEur: -180, costEur: null, basis: 'OpenFutures', assetId: null, coin: 'USDT', coinPerUnit: 1 });
    const { fixture } = await open(view({ groups: [{ class: 'Crypto', valueEur: 24820, positions: [position({}), open1], withoutValue: [] }], totalEur: 24820 }));
    await showView(fixture, 'bestand');
    expect(text(fixture, 'group-Crypto')).toMatch(/Offene Futures.*-200 USDT.*180 €/);
    expect(el(fixture, 'minor')).toBeNull();
    await showView(fixture, 'ueberblick');
    expect(text(fixture, 'pie-middle')).toContain('25.000 €');
  });

  it('kennzeichnet einen geschätzten Sparplan und verrechnet ihn nicht mit dem echten Bestand', async () => {
    const plan = position({ name: 'Bitcoin', quantity: null, priceEur: null, valueEur: 50, costEur: 50, valuedOn: '2026-12-02', basis: 'Estimated', coin: null, coinPerUnit: null });
    const { fixture } = await open(view({ groups: [{ class: 'Crypto', valueEur: 25050, positions: [position({}), plan], withoutValue: [] }], totalEur: 25050 }), null, [], 'bestand');
    expect(text(fixture, 'group-Crypto')).toMatch(/Geschätzt: Sparplan vom 02\.12\.2026/);
    expect(text(fixture, 'group-Crypto')).toContain('2 Positionen');
    expect(el(fixture, 'minor')).toBeNull();
  });

  it('führt ohne Daten zu den Konten', async () => {
    const { fixture } = await open(view({ groups: [], totalEur: 0 }));
    expect(el(fixture, 'empty')?.querySelector('a')?.getAttribute('href')).toBe('/konten?neu=ja');
  });

  it('öffnet von der Startseite aus gleich das Formular, aber nur einmal', async () => {
    const { create } = setup(WealthPage);
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/?neu=ja');
    const fixture = create();
    await vi.waitFor(() => expect(router.url).toBe('/'));
    fixture.detectChanges();
    expect(el(fixture, 'possession-form')).not.toBeNull();
  });

  it('trägt einen Besitz ein und lädt neu', async () => {
    const { http, fixture, type, click } = await open(view());
    await click('add');
    expect((el(fixture, 'possession-save') as HTMLButtonElement).disabled).toBe(true);
    await click('class-Metals');
    (el(fixture, 'by-value')!.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    type('possession-name', 'Gold');
    type('possession-amount', '3.500,50');
    await fixture.whenStable();
    await click('possession-save');
    const request = http.expectOne({ method: 'POST', url: '/api/wealth/possessions' });
    expect(request.request.body).toEqual({ name: 'Gold', class: 'Metals', valueEur: 3500.5, valuedOn: null, accountId: null });
    request.flush({});
    http.expectOne('/api/wealth').flush(view());
    http.expectOne('/api/wealth/history').flush(null);
    await fixture.whenStable();
    expect(el(fixture, 'possession-form')).toBeNull();
  });

  it('nimmt Edelmetall nach Gewicht, mit dem Feingehalt des gewählten Metalls', async () => {
    const { http, fixture, type, click } = await open(view());
    await click('add');
    await click('class-Metals');
    expect(el(fixture, 'possession-amount')).toBeNull();
    expect((el(fixture, 'possession-fineness') as HTMLInputElement).value).toBe('999,9');
    type('possession-name', 'Krügerrand');
    type('possession-weight', '2');
    (el(fixture, 'unit-ounce')!.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    await click('possession-save');
    expect(http.expectOne({ method: 'POST', url: '/api/wealth/possessions' }).request.body).toEqual({
      name: 'Krügerrand', class: 'Metals', valueEur: 0, valuedOn: null, accountId: null, metal: { kind: 'Gold', weight: 2, unit: 'Ounce', fineness: 999.9 },
    });
  });

  it('zeigt Gewicht und Kurs und lässt Edelmetall mit seinen Angaben ändern', async () => {
    const ring = position({ class: 'Metals', name: 'Ring', symbol: null, accountId: null, account: null, quantity: 5.85, priceEur: 100, valueEur: 585, costEur: null, basis: 'Manual', assetId: null, possessionId: 'm1', metal: { kind: 'Gold', weight: 10, unit: 'Gram', fineness: 585 } });
    const { fixture, click } = await open(view({ groups: [{ class: 'Metals', valueEur: 585, withoutValue: [], positions: [ring] }] }), null, [], 'bestand');
    expect(text(fixture, 'position')).toContain('10 g 585er Gold · Kurs 100,00');
    await click('edit');
    expect((el(fixture, 'possession-weight') as HTMLInputElement).value).toBe('10');
    expect((el(fixture, 'possession-fineness') as HTMLInputElement).value).toBe('585');
  });

  it('nimmt einen Kredit mit Rate, aber keinen, der nie fertig würde', async () => {
    const { http, fixture, type, click } = await open(view());
    await click('add');
    await click('class-Debt');
    type('possession-name', 'Auto');
    type('possession-amount', '100.000');
    type('possession-payment', '400');
    await fixture.whenStable();
    expect((el(fixture, 'possession-save') as HTMLButtonElement).disabled).toBe(true);
    type('possession-rate', '6');
    await fixture.whenStable();
    expect(el(fixture, 'loan-small')).not.toBeNull();
    type('possession-payment', '1.000');
    await fixture.whenStable();
    await click('possession-save');
    expect(http.expectOne({ method: 'POST', url: '/api/wealth/possessions' }).request.body).toMatchObject({ class: 'Debt', valueEur: 100000, loan: { rate: 6, payment: 1000 } });
  });

  it('nennt beim Kredit mit Rate das voraussichtliche Ende', async () => {
    const loan = position({ class: 'Debt', name: 'Auto', symbol: null, quantity: null, priceEur: null, valueEur: 5000, costEur: null, basis: 'Manual', assetId: null, possessionId: 'd1', loan: { rate: 3.5, payment: 250, paidOffOn: '2028-09-15', interestLeft: 123.4 } });
    const { fixture } = await open(view({ groups: [{ class: 'Debt', valueEur: -5000, withoutValue: [], positions: [loan] }] }), null, [], 'bestand');
    expect(text(fixture, 'position')).toContain('3,5 % Zins');
    expect(text(fixture, 'position')).toContain('Abbezahlt voraussichtlich September 2028');
    expect(el(fixture, 'outdated')).toBeNull();
  });

  it('fragt bei alten Schätzwerten nach und übernimmt sie auf Wunsch ab heute', async () => {
    const flat = position({ class: 'RealEstate', name: 'Wohnung', symbol: null, accountId: null, account: null, quantity: null, priceEur: null, valueEur: 200000, valuedOn: '2020-01-01', costEur: null, basis: 'Manual', assetId: null, possessionId: 'w1' });
    const { http, fixture, click } = await open(view({ groups: [{ class: 'RealEstate', valueEur: 200000, withoutValue: [], positions: [flat] }] }), null, [], 'bestand');
    expect(el(fixture, 'outdated')).not.toBeNull();
    await click('confirm-value');
    expect(http.expectOne({ method: 'PUT', url: '/api/wealth/possessions/w1' }).request.body).toEqual({ name: 'Wohnung', class: 'RealEstate', valueEur: 200000, valuedOn: null, accountId: null });
    await showView(fixture, 'ueberblick');
    expect(text(fixture, 'place-step')).toContain('Wert prüfen');
    await click('place-step');
    expect((el(fixture, 'possession-amount') as HTMLInputElement).value).toBe('200.000');
  });

  it('ändert und entfernt eigene Einträge', async () => {
    const { http, fixture, click } = await open(view(), null, [], 'bestand');
    await click('edit');
    expect((el(fixture, 'possession-amount') as HTMLInputElement).value).toBe('1.000');
    await click('possession-save');
    http.expectOne({ method: 'PUT', url: '/api/wealth/possessions/p1' }).flush({});
    http.expectOne('/api/wealth').flush(view());
    await fixture.whenStable();
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    await click('remove');
    http.expectOne({ method: 'DELETE', url: '/api/wealth/possessions/p1' }).flush(null);
    confirm.mockRestore();
  });

  it('nimmt den heutigen Kurs eines Wertpapiers und das Guthaben beim Broker entgegen', async () => {
    const etf = position({ class: 'Securities', name: 'Welt-ETF', symbol: 'IE0', quantity: 10, priceEur: 100, valueEur: 1000, valuedOn: '2025-03-03', costEur: null, basis: 'Bookings', assetId: 'e1', uncertain: true });
    const { http, fixture, type, click } = await open(view({ cashHints: [{ accountId: 'a2', account: 'Broker' }], groups: [{ class: 'Securities', valueEur: 1000, positions: [etf], withoutValue: [] }] }), null, [], 'bestand');
    expect(text(fixture, 'position')).toContain('Kurs vom 03.03.2025');
    expect(el(fixture, 'uncertain')).not.toBeNull();
    await click('quote');
    type('quote-price', '120,5');
    await fixture.whenStable();
    await click('quote-save');
    expect(http.expectOne({ method: 'PUT', url: '/api/wealth/quotes/e1' }).request.body).toEqual({ eurPrice: 120.5 });
    await showView(fixture, 'ueberblick');
    (el(fixture, 'cash-hint')!.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect((el(fixture, 'possession-name') as HTMLInputElement).value).toBe('Guthaben bei Broker');
  });
});

describe('Rechenhelfer des Cockpits', () => {
  it('nennt den Gewinn ohne Einzahlungen und nur für Zeiträume, die es gibt', () => {
    const values = [100, 110, 110, 110, 110, 110, 110, 330];
    const paid = [100, 100, 100, 100, 100, 100, 100, 300];
    const list = periods({ start: '2026-12-19', values, paid });
    expect(list.map((p) => [p.label, p.eur])).toEqual([['heute', 20], ['in 7 Tagen', 30]]);
    expect(list[0].percent).toBeCloseTo((20 / 310) * 100, 6);
    // 200 € kamen erst am letzten Tag dazu und konnten kaum etwas beitragen.
    const x = 1 + list[1].percent! / 100;
    expect(100 * x + 200 * x ** (1 / 7)).toBeCloseTo(330, 6);
    expect(periods({ start: '2026-12-19', values, paid: null })).toEqual([]);
    expect(changeIn({ start: '2026-12-19', values, paid }, null, 7)).toEqual({ value: 330, paid: 300, gain: 30 });
    expect(changeIn({ start: '2026-12-19', values, paid: null }, 1, 7)).toEqual({ value: 220, paid: 0, gain: null });
  });

  it('rechnet die Rendite nach Dauer und Höhe des angelegten Gelds', () => {
    const days = (n: number, f: (i: number) => number) => Array.from({ length: n }, (_, i) => f(i));
    const c = (values: number[], paid: number[] | null) => ({ start: '2025-01-01', values, paid });
    // Zwei Jahre, aus 1.000 € wurden 1.210 €: 21 % zusammen, 10 % im Jahr.
    const two = c(days(731, (i) => (i === 730 ? 1210 : 1000)), days(731, () => 1000));
    expect(returnIn(two, 0, 730)!.percent).toBeCloseTo(21, 6);
    expect(returnIn(two, 0, 730)!.yearly).toBeCloseTo(10, 6);
    expect(returnIn(two, 700, 730)!.yearly).toBeNull();
    // Seit Beginn zählt der erste Tag mit, eine Auszahlung am Ende ist kein Verlust.
    expect(returnIn(c([1050, 1100, 100], [1000, 1000, 0]), null, 2)!.percent).toBeCloseTo(10, 6);
    // Verlust, Totalverlust ohne Zahl, negativer Wert und Bereiche ohne Buchungen.
    expect(returnIn(c([1000, 400], [1000, 1000]), 0, 1)!.percent).toBeCloseTo(-60, 6);
    expect(returnIn(c([1000, 0], [1000, 1000]), 0, 1)).toBeNull();
    expect(returnIn(c([-5, 10], [0, 0]), 0, 1)).toBeNull();
    expect(returnIn(c([1000, 1100], null), 0, 1)).toBeNull();
    expect(returnIn(c([0, 0], [0, 0]), 0, 1)).toBeNull();
  });

  it('fasst denselben Coin zusammen, ohne einen Kaufpreis zu erfinden', () => {
    const merged = mergeCoins([position({}), position({ account: 'Zweite', quantity: 1, valueEur: 50000, costEur: null }), position({ class: 'Securities', symbol: 'A' }), position({ class: 'Securities', symbol: 'A' })]);
    expect(merged.map((p) => [p.symbol, p.quantity, p.valueEur, p.costEur, p.account])).toEqual([
      ['BTC', 1.5, 75000, null, 'Börse, Zweite'], ['A', 0.5, 25000, 20000, 'Börse'], ['A', 0.5, 25000, 20000, 'Börse'],
    ]);
  });

  it('addiert die Bereiche; ohne Buchungen gibt es kein eingezahltes Geld', () => {
    expect(courseOf(past(), 'all')).toEqual({ start: '2026-12-25', values: [21000, 23000], paid: [20000, 19000] });
    expect(courseOf(past(), 'Debt')).toEqual({ start: '2026-12-26', values: [-1000], paid: null });
    expect(courseOf(past({ withoutPrice: ['ZZZ'] }), 'Crypto', view())).toEqual({ start: '2026-12-25', values: [21000, 25000], paid: [20000, 20000] });
    // Fehlt heute ein Bereich, bleibt der berechnete Stand.
    expect(courseOf(past(), 'all', view({ groups: [] })).values).toEqual([21000, 23000]);
  });

  it('hält fehlende Kurse für eine Lücke, nicht für einen Verlust', () => {
    const lost = view({ groups: [{ class: 'Crypto', valueEur: 0, positions: [position({ priceEur: null, valueEur: null, coin: 'BTC', coinPerUnit: 1 })], withoutValue: ['Bitcoin'] }, view().groups[1]] });
    expect([isComparable(past(), lost), isComparable(past({ withoutPrice: ['Bitcoin'] }), lost), isComparable(past({ withoutPrice: ['ZZZ'] }), view())]).toEqual([false, true, true]);
    expect(courseOf(past(), 'Crypto', lost).values).toEqual([21000, 24000]);
    expect([valueOf(lost.groups[0]), valueOf(view().groups[0]), valueOf({ class: 'Cash', valueEur: 0, positions: [], withoutValue: [] })]).toEqual([null, 25000, 0]);
    // Mit dem Kurs von gestern stimmt der Wert, „live“ ist er nicht; der erste laufende Kurs ersetzt ihn samt Tag.
    const old = view({ groups: [{ class: 'Crypto', valueEur: 25000, positions: [position({ valuedOn: '2026-12-25', coin: 'BTC', coinPerUnit: 1 })], withoutValue: [] }] });
    expect([isLive(lost), isLive(old), isLive(view())]).toEqual([false, false, true]);
    const now = withLive(old, { atUtc: '2026-12-26T10:00:05Z', eurPrices: { BTC: 51000 } });
    expect([now.groups[0].positions[0].valuedOn, now.totalEur, isLive(now)]).toEqual([null, 25500, true]);
  });

  it('liest deutsche Beträge', () => {
    expect(['1.234,56', '12.500', '1234.5', '99,90 €', '1.000.000'].map(parseAmount)).toEqual([1234.56, 12500, 1234.5, 99.9, 1000000]);
    expect(['', 'abc', '-5', '1,2,3'].map(parseAmount)).toEqual([null, null, null, null]);
  });
});

describe('laufende Kurse im Cockpit', () => {
  const live = { atUtc: '2026-12-26T10:00:05Z', eurPrices: { BTC: 60000, XRP: 2 } };
  const v = view({
    groups: [
      { class: 'Crypto', valueEur: 25000, withoutValue: ['ZZZ'], positions: [position({ coin: 'BTC', coinPerUnit: 1 }), position({ name: 'ZZZ', symbol: 'ZZZ', coin: 'ZZZ', coinPerUnit: 1, priceEur: null, valueEur: null })] },
      { class: 'Securities', valueEur: 1500, withoutValue: [], positions: [
        position({ class: 'Securities', name: 'XRP-Fonds', quantity: 10, priceEur: 50, valueEur: 500, coin: 'XRP', coinPerUnit: 37 }), position({ class: 'Securities', name: 'Aktie', quantity: 1, priceEur: 1000, valueEur: 1000 })] },
      { class: 'Debt', valueEur: -1000, withoutValue: [], positions: [position({ class: 'Debt', quantity: null, priceEur: null, valueEur: 1000 })] },
    ],
  });

  it('rechnet Werte, Gruppen und Summe nach und lässt Aktien und Coins ohne Kurs stehen', () => {
    const now = withLive(v, live);
    expect(coinsOf(v)).toEqual(['BTC', 'ZZZ', 'XRP']);
    expect(now.groups.map((g) => g.valueEur)).toEqual([30000, 1740, -1000]);
    expect(now.totalEur).toBe(30740);
    expect(now.groups[0].withoutValue).toEqual(['ZZZ']);
    expect(now.atUtc).toBe(live.atUtc);
    expect(withLive(v, { atUtc: null, eurPrices: {} })).toBe(v);
  });

  it('lädt nach dem Speichern neu, auch wenn gerade eine Aktualisierung läuft, und räumt alte Fehler weg', async () => {
    const { http, fixture, click } = await open(view());
    const page = fixture.componentInstance as unknown as { load(): void; saveQuote(q: { assetId: string; eurPrice: number }): void };
    page.load();
    http.expectOne('/api/wealth').flush({ detail: 'Kurz nicht erreichbar.' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(text(fixture, 'error')).toContain('Kurz nicht erreichbar');
    page.load();
    const running = http.expectOne('/api/wealth');
    page.saveQuote({ assetId: 'x1', eurPrice: 5 });
    http.expectOne((r) => r.method !== 'GET').flush({});
    expect(running.cancelled).toBe(true);
    http.expectOne('/api/wealth').flush(view({ totalEur: 25000 }));
    await fixture.whenStable();
    expect(el(fixture, 'error')).toBeNull();
    expect(click).toBeDefined();
  });

  it('zeigt offene Futures getrennt vom Bestand und nennt Unbekanntes unbekannt', async () => {
    const futures: WealthView['futures'] = [
      { accountId: 'a1', account: 'Börse', connected: true, positions: [{ market: 'BTCUSDT', long: true, coin: 'USDT', size: 0.01, margin: 100, marginEur: 90, leverage: 5, entryPrice: 50000, markPrice: 49000, result: -10, resultEur: -9 }] },
      { accountId: 'a2', account: 'Zweite', connected: false, positions: null },
    ];
    const { fixture } = await open(view({ futures }), null, [holding({ asset: 'USDT', quantity: 130, booked: 900, inFutures: 100 })], 'bestand');
    expect(text(fixture, 'futures-margin')).toContain('90,00 €');
    expect(text(fixture, 'futures-position')).toContain('BTC/USDT');
    expect(text(fixture, 'futures-position')).toContain('Long (setzt auf steigend) · 5-fach · Börse');
    expect(text(fixture, 'futures')).toContain('in Futures. Stand jetzt:');
    expect(text(fixture, 'futures-unknown')).toContain('steht in keiner Datei');
    expect(el(fixture, 'futures-unknown')!.querySelector('a')!.getAttribute('href')).toBe('/konten?konto=a2');
    expect(text(fixture, 'futures')).toContain('keine Haltefrist');
    expect(text(fixture, 'in-futures')).toBe('davon 100 als Sicherheit in Futures');
    expect(text(fixture, 'booked')).toBe('laut Buchungen 900');
    expect(text(fixture, 'booked-why')).toContain('nennt weniger');
  });
});
