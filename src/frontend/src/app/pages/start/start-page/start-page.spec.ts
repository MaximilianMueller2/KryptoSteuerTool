import { TestBed } from '@angular/core/testing';
import { WorldsView } from '../../../core/api/market-api';
import { HintsView } from '../../../core/api/finance-api';
import { newsItem, newsView } from '../../../core/news/testing';
import { AccountStats, FilingListItem, Overview } from '../../../core/api/models';
import { el, flushOverview, setup, text } from '../../../testing';
import { worldsOf } from '../../market/testing';
import { StartPage } from './start-page';

const year = new Date().getFullYear() - 1;
const account = (id: string, name: string): AccountStats => ({ id, name, platform: name, type: 'Exchange', transactions: 9, years: [year], imports: 1, lastImportAtUtc: null });
const position = (accountId: string, symbol: string, valueEur: number) => ({ class: 'Crypto', name: symbol, symbol, accountId, account: accountId, quantity: 1, priceEur: valueEur, valueEur, valuedOn: null, costEur: null, basis: 'Bookings', uncertain: false, assetId: symbol, possessionId: null, coin: null, coinPerUnit: null });
const days = (n: number) => new Date(Date.now() - n * 86_400_000).toISOString();

describe('Startseite', () => {
  function open(overview: Partial<Overview> = {}, filings: Partial<FilingListItem>[] = [], worlds: WorldsView = { worlds: worldsOf(), refreshing: false }, hints: Partial<HintsView> = {}) {
    const { http, create } = setup(StartPage);
    const fixture = create();
    fixture.detectChanges();
    const full = !!overview.transactions;
    flushOverview(http, overview);
    http.expectOne('/api/tax/filings').flush(filings);
    http.expectOne('/api/tax-profiles').flush({ profiles: [], unassignedAccounts: [], years: [] });
    http.expectOne('/api/tax/holdings').flush(full ? [{ accountId: 'a', account: 'Bitvavo', asset: 'BTC', quantity: 2, costEur: 1, lots: 2, oldestAcquired: '2024-01-01', nextTaxFreeFrom: '2025-01-02', taxFreeQuantity: 1, allTaxFreeFrom: '2099-01-02', open: false }] : []);
    http.expectOne('/api/connections/balances').flush({ pricesAtUtc: full ? days(0) : null, eurPrices: { BTC: 500 }, accounts: [] });
    http.expectOne('/api/wealth').flush({ atUtc: days(0), totalEur: full ? 1234.5 : 0, groups: full ? [{ class: 'Crypto', valueEur: 1234.5, positions: [position('a', 'BTC', 1000), position('b', 'ETH', 234.5)], withoutValue: [] }] : [], cashHints: [], problems: [] });
    http.expectOne('/api/finance/hints').flush({ bank: false, free: null, readyFrom: null, last: null, hints: [], refreshing: false, ...hints });
    http.expectOne('/api/wealth/history').flush({ start: '2026-01-01', classes: [] });
    http.expectOne('/api/news/BTC').flush(newsView({ items: [newsItem({ coins: ['BTC'] })], balance: { good: 1, bad: 0, open: 0 } }));
    http.expectOne('/api/market/worlds').flush(worlds);
    http.expectOne('/api/bitcoin/price').flush({ usd: 50000, eur: 46000, change24h: -1.5, atUtc: days(0) });
    http.expectOne('/api/forecast/BTC').flush(null);
    http.expectOne('/api/ledger').flush(full ? [{ accountId: 'a', account: 'Bitvavo', platform: 'Bitvavo', transactionCount: 9, lastUpdatedUtc: days(100) }, { accountId: 'b', account: 'Bitget', platform: 'Bitget', transactionCount: 9, lastUpdatedUtc: days(0.1) }] : []);
    fixture.detectChanges();
    return { http, fixture, href: (id: string) => el(fixture, id)?.getAttribute('href') };
  }

  it('fragt ohne Daten, wo das Geld liegt, nennt die drei Wege und zeigt nur den Markt', () => {
    const { fixture, href } = open();
    expect(text(fixture, 'first')).toContain('Wo liegt dein Geld?');
    expect(text(fixture, 'batch-what')).toContain('Käufen, Verkäufen und Einzahlungen');
    expect(el(fixture, 'batch-drop')).not.toBeNull();
    expect([href('to-accounts'), href('to-possession')]).toEqual(['/konten?neu=ja', '/cockpit?neu=ja']);
    for (const id of ['wealth', 'finance', 'free', 'tax', 'accounts', 'todo']) expect(el(fixture, id === 'todo' ? id : `start-${id}`), id).toBeNull();
    expect(text(fixture, 'btc-price')).toContain('50.000 $');
    const rows = [...fixture.nativeElement.querySelectorAll('ks-market-tile li')] as HTMLElement[];
    expect(rows.filter((r) => !r.querySelector('a[href]')).map((r) => r.textContent), 'jede Zeile führt irgendwohin').toEqual([]);
    expect(text(fixture, 'stocks-world')).toMatch(/Aktien weltweit.*in 30 Tagen[+−]/);
    expect(el(fixture, 'own')).toBeNull();
    expect(['wealth', 'plan', 'tax'].map((id) => href(`area-${id}`))).toEqual(['/cockpit', '/finanzplan', '/steuer']);
  });

  it('zeigt mit Daten die wichtigsten Zahlen, jede Kachel führt zu den Einzelheiten', () => {
    const { fixture } = open({ years: [year], accounts: 2, transactions: 18, accountStats: [account('b', 'Bitget'), account('a', 'Bitvavo')] });
    expect(el(fixture, 'first')).toBeNull();
    expect(text(fixture, 'start-wealth')).toContain('1.235 €');
    // Schlagzeilen stehen erst im Fenster, hier nur wie viele es gibt.
    expect(text(fixture, 'mood')).toBe('1 Meldung in 48 Stunden · für Kurse nichts Eindeutiges');
    expect(el(fixture, 'news-item')).toBeNull();
    expect(text(fixture, 'free-percent')).toBe('50 %');
    expect(text(fixture, 'free-details-BTC')).toContain('Alles ab02.01.2099');
    expect(text(fixture, 'start-tax')).toContain(`Steuer ${year}`);
    expect(el(fixture, 'next-step')?.getAttribute('href')).toBe(`/meldung/neu?jahr=${year}`);
    expect([...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid="tile-link"]')].map((a) => a.getAttribute('href'))).toEqual(['/cockpit', '/finanzplan', '/cockpit?ansicht=bestand', '/steuer', '/konten', '/markt']);
  });

  it('zeigt vom Finanzplan ohne Bank den Weg dorthin, mit Bank freies Geld und den letzten Monat', () => {
    const data = { years: [year], accounts: 1, transactions: 1, accountStats: [account('a', 'Bitvavo')] };
    const without = open(data);
    expect(without.href('finance-connect')).toBe('/konten?art=bank');
    expect(el(without.fixture, 'finance-free')).toBeNull();
    TestBed.resetTestingModule();
    const { fixture, href } = open(data, [], undefined, { bank: true, free: 1256.7, last: { month: '2026-11-01', left: -80 }, hints: [{ id: 'due:kfz:2027-01-04', kind: 'Due', name: 'Kfz', amount: 412, day: '2027-01-04', likely: false, idea: null }] });
    expect(text(fixture, 'finance-free')).toBe('1.257 €sind im üblichen Monat frei');
    expect(text(fixture, 'finance-last')).toContain('November 2026: 80 € mehr ausgegeben als eingenommen');
    expect(href('finance-last')).toBe('/finanzplan?ansicht=monat');
    expect(text(fixture, 'todo-due:kfz:2027-01-04')).toContain('Kfz wird bald abgebucht');
    expect(href('todo-due:kfz:2027-01-04')).toBe('/finanzplan?ansicht=regelmaessig&eintrag=regular:kfz');
    expect(el(fixture, 'finance-connect')).toBeNull();
  });

  it('nennt Konten nach Wert mit ihrem Stand und meldet veraltete unter „Zu erledigen“', () => {
    const { fixture } = open({ years: [year], accounts: 2, transactions: 18, accountStats: [account('b', 'Bitget'), account('a', 'Bitvavo')] });
    expect(text(fixture, 'start-accounts')).toMatch(/Bitvavo.*Stand vor 3 Monaten.*1\.000 €.*Bitget.*Stand heute.*235 €/);
    expect(text(fixture, 'todo')).toMatch(/Bitvavo: zuletzt vor 3 Monaten aktualisiert/);
  });

  it('trennt Besitz und Schulden und bündelt alles Offene', () => {
    const debt = { class: 'Debt', valueEur: -400, positions: [{ ...position('c', '', -400), class: 'Debt', name: 'Kredit' }], withoutValue: [] };
    const { http, fixture, href } = open({ years: [year], accounts: 2, transactions: 18, accountStats: [account('a', 'Bitvavo')] });
    expect(el(fixture, 'debt')).toBeNull();
    expect([href('todo-tax'), href('todo-bank')]).toEqual([`/meldung/neu?jahr=${year}`, '/konten?art=bank']);
    expect(text(fixture, 'todo-tax')).toContain(`Steuer ${year}: Krypto prüfen`);
    (fixture.componentInstance as unknown as { load(): void }).load();
    http.expectOne('/api/wealth').flush({ atUtc: days(0), totalEur: 834.5, groups: [{ class: 'Crypto', valueEur: 1234.5, positions: [position('a', 'BTC', 1234.5)], withoutValue: [] }, debt], cashHints: [], problems: [] });
    fixture.detectChanges();
    expect(text(fixture, 'debt')).toMatch(/Schulden.*−400 €/);
    expect(text(fixture, 'parts')).toMatch(/Besitz.*Krypto.*100 %.*Schulden/);
  });

  it('stellt Finanzplan und Offenes nur neben das Vermögen, wenn sie die Höhe füllen', () => {
    const data = { years: [year], accounts: 1, transactions: 1, accountStats: [account('a', 'Bitvavo')] };
    const flat = (f: ReturnType<typeof open>['fixture']) => el(f, 'start-wealth')!.closest('.top')!.classList.contains('flat');
    expect(flat(open(data).fixture)).toBe(true);
    TestBed.resetTestingModule();
    const hint = (id: string) => ({ id, kind: 'Due' as const, name: id, amount: 50, day: '2027-01-04', likely: false, idea: null });
    const full = open(data, [], undefined, { bank: true, free: 900, last: { month: '2026-11-01', left: 80 }, hints: [hint('due:a:1'), hint('due:b:1')] }).fixture;
    expect(flat(full)).toBe(false);
  });

  it('zeigt im Verlauf neben dem Wert auch das eingezahlte Geld', () => {
    const { http, fixture } = open({ years: [year], accounts: 1, transactions: 1, accountStats: [account('a', 'Bitvavo')] });
    expect(el(fixture, 'course')).toBeNull();
    (fixture.componentInstance as unknown as { load(): void }).load();
    http.match('/api/wealth/history').at(-1)!.flush({ start: '2026-12-01', classes: [{ class: 'Crypto', values: [1000, 1100, 1300], gain: [0, 100, 100] }], withoutPrice: [], incomplete: false });
    fixture.detectChanges();
    expect(text(fixture, 'course')).toMatch(/01\.12\.2026.*Wert.*Eingezahlt.*heute/);
    expect(el(fixture, 'course')!.querySelectorAll('polyline')).toHaveLength(2);
  });

  it('zeigt das Ergebnis des neuesten Reports und kennzeichnet einen Entwurf', () => {
    const report = (over: Partial<FilingListItem>): Partial<FilingListItem> => ({ id: 'f', year, createdAtUtc: days(1), isDraft: false, dataChanged: false, findings: 0, section23TaxableEur: 1500, section22TaxableEur: 0, futuresNetEur: -20.5, ...over });
    const { fixture } = open({ years: [year], accounts: 1, transactions: 1, accountStats: [account('a', 'Bitvavo')] }, [report({ id: 'alt', createdAtUtc: days(9), section23TaxableEur: 9 }), report({ isDraft: true })]);
    expect(text(fixture, 'tax-result')).toMatch(/\(vorläufig\).*Verkauf von Coins ?1\.500 €.*Futures ?−20,50 €/);
    expect(text(fixture, 'tax-result')).not.toContain('Staking');
  });

  it('zeigt die Lage aller fünf Märkte und sagt, wo Daten fehlen', () => {
    const { fixture, href } = open();
    expect(text(fixture, 'mark-bitcoin')).toContain('gemischt');
    expect(text(fixture, 'mark-og')).toContain('negativ');
    expect(text(fixture, 'mark-alts')).toContain('keine Daten');
    expect(href('mark-stocks')).toBe('/markt/aktien/lage');
  });

  it('zeigt die Kacheln erst, wenn alle da sind, und lässt sie beim Nachladen stehen', () => {
    const { http, create } = setup(StartPage);
    const fixture = create();
    const hidden = () => el(fixture, 'tiles')!.classList.contains('waiting');
    fixture.detectChanges();
    expect(hidden()).toBe(true);
    flushOverview(http, {});
    const answers = ['/api/tax/filings', '/api/tax-profiles', '/api/tax/holdings', '/api/wealth', '/api/finance/hints', '/api/wealth/history', '/api/market/worlds'].map((url) => http.expectOne(url));
    // Auch ein Fehler zählt als Antwort.
    answers.slice(1).forEach((a) => a.flush(null, { status: 500, statusText: 'x' }));
    fixture.detectChanges();
    expect(hidden()).toBe(true);
    answers[0].flush([]);
    fixture.detectChanges();
    fixture.detectChanges();
    expect(hidden()).toBe(false);
    (fixture.componentInstance as unknown as { load(): void }).load();
    fixture.detectChanges();
    expect(hidden()).toBe(false);
  });

  it('wartet höchstens eine Sekunde auf alle Kacheln', () => {
    vi.useFakeTimers();
    try {
      const { create } = setup(StartPage);
      const fixture = create();
      fixture.detectChanges();
      vi.advanceTimersByTime(1000);
      fixture.detectChanges();
      expect(el(fixture, 'tiles')!.classList.contains('waiting')).toBe(false);
    } finally {
      vi.useRealTimers();
    }
  });

  it('fragt nur nach, solange Marktdaten laden', () => {
    vi.useFakeTimers();
    try {
      const { http } = open({}, [], { worlds: [], refreshing: true });
      vi.advanceTimersByTime(5000);
      http.expectOne('/api/market/worlds').flush({ worlds: worldsOf(), refreshing: false });
      vi.advanceTimersByTime(10_000);
      http.expectNone('/api/market/worlds');
    } finally {
      vi.useRealTimers();
    }
  });
});
