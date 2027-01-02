import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { AdviceView, BudgetView, Hint, HintsView, IdeasView, Payment, PaymentCategory, SpendingMonth, SpendingView } from '../../core/api/finance-api';
import { AccountStats, Connection } from '../../core/api/models';
import { ConnectionStore } from '../../core/stores/connection-store';
import { OverviewStore } from '../../core/stores/overview-store';
import { el, emptyOverview, setup, showView, text } from '../../testing';
import { FinancePage } from './finance-page/finance-page';
import { ShopSort } from './shop-sort/shop-sort';
import { Unclear } from './unclear/unclear';
import { detailOf, isWhole, shopsOf, summaryOf, usualOf } from './spending-view';

let ids = 0;
const pay = (day: string, amount: number, category: PaymentCategory, merchant: string | null = 'Laden', extra: Partial<Payment> = {}): Payment => ({ id: `p${ids++}`, accountId: 'a', day, amount, merchant, purpose: null, category, basis: 'Name', alike: 1, ...extra });
/** Monate mit Summen aus den Zahlungen, wie der Server sie liefert. */
function viewOf(payments: Payment[], months: string[], extra: Partial<SpendingView> = {}): SpendingView {
  return {
    months: months.map((month): SpendingMonth => {
      const spent: SpendingMonth['spent'] = {};
      for (const p of payments.filter((x) => x.day.startsWith(month) && !['Income', 'Moved', 'Saving'].includes(x.category))) spent[p.category] = (spent[p.category] ?? 0) - p.amount;
      return { month: `${month}-01`, spent, income: 0, saved: payments.filter((x) => x.day.startsWith(month) && x.category === 'Saving').reduce((s, x) => s - x.amount, 0) };
    }),
    payments, knownUntil: '2026-06-10', bankSince: null, withoutValue: 0, regular: [], doubles: [], dismissed: [], ...extra,
  };
}
const eur = (v: number) => `${v} €`;
const MONTHS = ['2026-01', '2026-02', '2026-03', '2026-04', '2026-05', '2026-06'];
const steady = () => MONTHS.flatMap((m, i) => [pay(`${m}-05`, -100, 'Groceries'), pay(`${m}-06`, i === 4 ? -90 : -20, 'Leisure')]);

describe('Ausgaben zusammenfassen', () => {
  it('kennt nur volle Monate: nicht den ersten und nicht den laufenden', () => {
    const v = viewOf(steady(), MONTHS);
    expect(v.months.map((m) => isWhole(m, v))).toEqual([false, true, true, true, true, false]);
  });

  it('vergleicht einen vollen Monat mit der Mitte der Monate davor', () => {
    const v = viewOf(steady(), MONTHS);
    expect(usualOf(v, '2026-05-01', (m) => m.spent.Leisure ?? 0)).toBe(20);
    expect(usualOf(v, '2026-04-01', (m) => m.spent.Leisure ?? 0)).toBeNull();
    const may = summaryOf(v, [v.months[4]], eur);
    expect(may.rows.map((r) => [r.id, r.spent, r.note?.text])).toEqual([['Groceries', 100, 'wie üblich'], ['Leisure', 90, '70 € mehr als üblich']]);
    expect(summaryOf(v, [v.months[5]], eur).rows.every((r) => r.note === null)).toBe(true);
  });

  it('vergleicht Monate mit Bank nie mit Monaten ohne', () => {
    const v = viewOf(steady(), MONTHS, { bankSince: '2026-05-01' });
    expect(usualOf(v, '2026-05-01', (m) => m.spent.Leisure ?? 0)).toBeNull();
  });

  it('nennt über mehrere Monate den Schnitt der vollen und stellt nicht Zugeordnetes ans Ende', () => {
    const v = viewOf([...steady(), pay('2026-03-01', -900, 'Unknown'), pay('2026-03-02', 2000, 'Income'), pay('2026-03-02', 30, 'Health')], MONTHS);
    const s = summaryOf(v, v.months, eur);
    expect(s.rows.map((r) => r.id)).toEqual(['Groceries', 'Leisure', 'Health', 'Unknown']);
    expect(s.rows[0].note!.text).toBe('im Schnitt 100 € im Monat');
    // Nur Erstattung: kein Balken.
    expect(s.rows[2]).toMatchObject({ spent: -30, bar: 0 });
    expect(s.rows[3].bar).toBe(100);
    expect(s.others.map((r) => [r.id, r.spent])).toEqual([['Income', 2000]]);
    expect(s.unknown).toBe(1);
  });
});

describe('Gespartes', () => {
  const names = new Map([['t', 'Tagesgeld']]);
  const saved = (day: string, amount: number, move: Payment['move'], merchant: string | null = 'Ich') => pay(day, amount, 'Saving', merchant, { move });

  it('steht getrennt von den Ausgaben und zieht Zurückgeholtes ab', () => {
    const v = viewOf([...steady(), saved('2026-03-02', -500, null), saved('2026-05-02', 200, null)], MONTHS);
    const s = summaryOf(v, v.months, eur);
    expect(s.saved).toMatchObject({ spent: 300, note: { text: 'im Schnitt 75 € im Monat' } });
    expect(s.rows.map((r) => r.id)).toEqual(['Groceries', 'Leisure']);
    expect(s.others).toEqual([]);
  });

  it('nennt das andere Konto und woran die Überweisung erkannt ist', () => {
    const [iban, same, later] = [{ other: 't', otherDay: '2026-05-04', basis: 'Iban', likely: false }, { other: 't', otherDay: '2026-05-03', basis: 'SameDay', likely: false }, { other: 't', otherDay: '2026-05-06', basis: 'Later', likely: true }] as const;
    expect(detailOf(saved('2026-05-03', -500, iban), names)).toBe('auf „Tagesgeld“, dort am 04.05.');
    expect(detailOf(saved('2026-05-03', -500, same), names)).toBe('auf „Tagesgeld“: gleicher Betrag am selben Tag');
    expect(detailOf(saved('2026-05-03', 500, later), names)).toBe('vermutlich von „Tagesgeld“: gleicher Betrag, dort am 06.05.');
    expect(shopsOf([saved('2026-05-03', -500, same), saved('2026-05-02', -1, iban, null), saved('2026-05-01', -9, null, 'Trade Republic')], eur, names).map((g) => [g.name, g.payments.length])).toEqual([['Tagesgeld', 2], ['Trade Republic', 1]]);
  });
});

describe('Zahlungen je Laden', () => {
  const shop = { key: 'REWE', name: 'REWE' };
  const rewe = (day: string, amount: number, merchant: string, purpose: string | null = null) => pay(day, amount, 'Groceries', merchant, { shop, purpose });

  it('fasst Filialen zusammen, größter Betrag zuerst', () => {
    const groups = shopsOf([rewe('2026-05-03', -4, 'REWE 1/Weg/Ort/DE'), pay('2026-05-02', -20, 'Groceries', 'Hofladen'), rewe('2026-05-01', -30, 'REWE 2'), pay('2026-05-01', -1, 'Groceries', null)], eur);
    expect(groups.map((g) => [g.name, g.payments.length, g.total])).toEqual([['REWE', 2, -34], ['Hofladen', 1, -20], ['Ohne Namen', 1, -1]]);
    expect(groups[0].note).toBe('2 Zahlungen, im Schnitt 17 €');
  });

  it('macht aus dem Text der Bank etwas Lesbares', () => {
    expect(detailOf(rewe('2026-05-03', -4, 'REWE SAGT DANKE. 1/Beispielweg/Musterhausen /DE', '2026-05-02T07:45 Debitk.22 2030-12'))).toBe('Beispielweg, Musterhausen · Karte 02.05., 07:45 Uhr');
    expect(detailOf(rewe('2026-05-03', -4, 'REWE Muster//Musterhausen/DE'))).toBe('Musterhausen');
    expect(detailOf(rewe('2026-05-03', -4, 'REWE Markt 7', 'Rechnung 12'))).toBe('REWE Markt 7 · Rechnung 12');
    expect(detailOf(pay('2026-05-03', -4, 'Groceries', 'Hofladen'))).toBe('');
  });

  it('lässt Nummern von PayPal, Doppeltes und eine erfundene Uhrzeit weg', () => {
    expect(detailOf(rewe('2026-05-03', -4, 'PayPal Europe', '1000000000001/PP.1234.PP/. , Ihr Einkauf bei Beispielshop'))).toBe('PayPal Europe · Ihr Einkauf bei Beispielshop');
    expect(detailOf(rewe('2026-05-03', -4, 'REWE MUSTER DANKT', 'REWE Muster dankt'))).toBe('REWE MUSTER DANKT');
    expect(detailOf(rewe('2026-05-03', -4, 'REWE', '2026-05-02T00:00      Debitk.22 2030-12 Zahlung mit Karte'))).toBe('Karte 02.05. · Zahlung mit Karte');
  });
});

describe('Finanzplan', () => {
  const account = (id: string, type: AccountStats['type'], name: string): AccountStats => ({ id, name, platform: name, type, transactions: 0, years: [], imports: 0, lastImportAtUtc: null });
  const finished = signal(0);
  const budget: BudgetView = {
    months: 4, from: '2026-02-01', to: '2026-05-01', readyFrom: null, income: 2000, incomeStated: false, measuredIncome: 2000, fixed: 0, everyday: 120, rare: 0, costs: 120, free: 1880, saving: 0, reserveMonths: 3, reserve: null, goals: [], refreshing: false, steps: [], outlook: null,
  };
  const NO_HINTS: HintsView = { bank: true, free: 1880, readyFrom: null, last: null, hints: [], refreshing: false };
  const advice: AdviceView = {
    checkup: { checks: [{ topic: 'Safety', state: 'Open', reason: 'NotKnown', value: null, target: null, name: null, readyFrom: null }], next: ['Safety'] },
    balance: { cash: 5000, invested: 0, tied: 0, debts: 0, net: 5000, kinds: [{ kind: 'Cash', value: 5000 }], unpriced: [] }, protection: { covers: [{ kind: 'Liability', state: 'Unknown', stated: false, seen: null, perYear: null }], small: [], perYear: 0, debts: [] }, refreshing: false,
    reviews: [],
  };
  const NO_IDEAS: IdeasView = { open: [], accepted: [], hidden: [], refreshing: false };
  async function open(view: SpendingView | null, accounts: AccountStats[] = [], connected: Partial<Connection>[] = [], ideas = NO_IDEAS, hints = NO_HINTS) {
    const { http, create } = setup(FinancePage, [
      { provide: ConnectionStore, useValue: { finished, of: (id: string) => connected.find((c) => c.accountId === id), all: () => connected } },
      { provide: OverviewStore, useValue: { overview: signal({ ...emptyOverview, accountStats: accounts }), refresh: () => undefined } },
    ]);
    const fixture = create();
    await fixture.whenStable();
    http.expectOne('/api/finance/spending').flush(view);
    http.expectOne('/api/finance/ideas').flush(ideas);
    await fixture.whenStable();
    if (view?.bankSince) {
      http.expectOne('/api/finance/plan').flush(budget);
      http.expectOne('/api/finance/hints').flush(hints);
      http.expectOne('/api/finance/advice').flush(advice);
    } else for (const url of ['/api/finance/plan', '/api/finance/hints', '/api/finance/advice']) http.expectNone(url);
    await fixture.whenStable();
    return { http, fixture };
  }
  const click = async (fixture: Awaited<ReturnType<typeof open>>['fixture'], id: string) => {
    (el(fixture, id) as HTMLElement).click();
    await fixture.whenStable();
  };
  /** Klappt eine Kategorie auf; jsdom meldet das nicht von selbst. */
  const unfold = async (fixture: Awaited<ReturnType<typeof open>>['fixture'], id: string) => {
    const d = el(fixture, id) as HTMLDetailsElement;
    d.open = true;
    d.dispatchEvent(new Event('toggle'));
    await fixture.whenStable();
  };

  it('lässt das Hauptkonto wählen und zeigt Gespartes', async () => {
    const [giro, joint] = [account('a', 'Bank', 'Giro Beispiel'), account('b', 'Bank', 'Zweitkonto')];
    const move = { other: 'b', otherDay: '2026-05-05', basis: 'SameDay', likely: false } as const;
    const view = viewOf([...steady(), pay('2026-05-05', -500, 'Saving', null, { move })], MONTHS, { bankSince: '2025-01-01', main: { accountId: 'a', chosen: false, banks: ['a', 'b'] } });
    const { http, fixture } = await open(view, [giro, joint], [{ accountId: 'a' }, { accountId: 'b' }]);
    expect(text(fixture, 'main-account')).toContain('Giro Beispiel (erkannt)');
    el(fixture, 'main-account')!.querySelector<HTMLElement>('[data-testid="page-info"]')!.click();
    await fixture.whenStable();
    expect(document.querySelector('[data-testid="page-info-text"]')!.textContent).toContain('zählt als gespart');
    (el(fixture, 'main-select')!.querySelector('.mat-mdc-select-trigger') as HTMLElement).click();
    await fixture.whenStable();
    ([...document.querySelectorAll('mat-option')].find((o) => o.textContent!.includes('Zweitkonto')) as HTMLElement).click();
    const put = http.expectOne('/api/finance/main-account');
    expect(put.request.body).toEqual({ accountId: 'b' });
    put.flush(null);
    http.match(() => true);
    await showView(fixture, 'ausgaben');
    (el(fixture, 'all-months')!.querySelector('button') as HTMLElement).click();
    await fixture.whenStable();
    expect(text(fixture, 'saved')).toContain('500 €');
    await unfold(fixture, 'spent-Saving');
    expect(text(fixture, 'saved')).toContain('auf „Zweitkonto“: gleicher Betrag am selben Tag');
  });

  it('nennt ein einziges Bankkonto nur, statt eine Wahl anzubieten', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01', main: { accountId: 'a', chosen: false, banks: ['a'] } }), [account('a', 'Bank', 'Giro Beispiel')], [{ accountId: 'a' }]);
    expect(text(fixture, 'main-account')).toMatch(/Dein Hauptkonto.*Giro Beispiel$/);
    expect(el(fixture, 'main-select')).toBeNull();
  });

  it('führt ohne Bankkonto zuerst dorthin, auch wenn es noch gar nichts gibt', async () => {
    const { fixture } = await open(null);
    expect(text(fixture, 'bank-step')).toContain('Verbinde zuerst dein Bankkonto');
    expect(el(fixture, 'connect')!.getAttribute('href')).toBe('/konten?art=bank');
    expect(el(fixture, 'spending')).toBeNull();
  });

  it('zeigt Kartenzahlungen schon ohne Bank und sagt, was fehlt', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS), [account('g', 'Bank', 'Giro')]);
    expect(text(fixture, 'already')).toContain('Kartenzahlungen ansehen');
    await showView(fixture, 'ausgaben');
    expect(el(fixture, 'connect')!.getAttribute('href')).toBe('/konten?konto=g&verbinden=ja');
    expect(text(fixture, 'spending-gap')).toContain('Miete, Lastschriften und Überweisungen fehlen');
    expect(text(fixture, 'year-figures')).toContain('790 €');
    expect(text(fixture, 'spending-title')).toBe('Juni 2026 (bisher)');
    expect(text(fixture, 'spending-figures')).toContain('120 €');
    expect(el(fixture, 'saving')).toBeNull();
    expect(text(fixture, 'shares-of')).toBe('Anteil an den Ausgaben');
  });

  it('mit Bank bleibt nur der Hinweis auf weitere Konten und auf gestörte Verbindungen', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01' }), [account('g', 'Bank', 'Giro'), account('t', 'Bank', 'Tagesgeld')], [{ accountId: 'g', error: null }, { accountId: 't', error: 'abgelaufen' }]);
    expect(el(fixture, 'bank-step')).toBeNull();
    expect(text(fixture, 'bank-known')).toContain('Giro, Tagesgeld');
    expect(text(fixture, 'bank-broken')).toContain('Tagesgeld');
    await showView(fixture, 'ausgaben');
    expect(el(fixture, 'spending-gap')).toBeNull();
  });

  it('nennt die Bank auch dann, wenn die Verbindung getrennt ist und nur ihre Umsätze noch da sind', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01', main: { accountId: 'g', chosen: false, banks: ['g'] } }), [account('g', 'Bank', 'Giro'), account('t', 'Bank', 'Tagesgeld')]);
    expect(text(fixture, 'bank-known')).toMatch(/Bankkonten.*Giro$/);
    // Sie soll wieder verbunden werden, statt als „weiteres Konto“ zu gelten; das zweite Konto bleibt der nächste Schritt.
    expect(text(fixture, 'bank-cut')).toContain('Giro ist nicht mehr verbunden');
    expect(text(fixture, 'connect')).toBe('Tagesgeld verbinden');
  });

  it('wartet nach dem Verbinden auf die ersten Umsätze', async () => {
    const { fixture } = await open(null, [account('g', 'Bank', 'Giro')], [{ accountId: 'g', error: null }]);
    expect(el(fixture, 'bank-step')).toBeNull();
    expect(el(fixture, 'bank-waiting')).not.toBeNull();
  });

  it('ordnet einen Händler neu zu; Monat, Aufgeklapptes und Auswahl bleiben dabei stehen', async () => {
    const shop = pay('2026-05-07', -40, 'Unknown', 'Blumen Fantasie', { alike: 3, basis: 'None' });
    const { http, fixture } = await open(viewOf([...steady(), shop], MONTHS));
    await showView(fixture, 'ausgaben');
    await click(fixture, 'bar-2026-05');
    expect(text(fixture, 'spending-title')).toBe('Mai 2026');
    await unfold(fixture, 'spent-Unknown');
    await click(fixture, 'edit');
    expect(text(fixture, 'editor')).toContain('Für alle bei „Blumen Fantasie“ (3 Zahlungen)');
    expect(el(fixture, 'auto')).toBeNull();
    await click(fixture, 'save');
    const put = http.expectOne('/api/finance/categories');
    expect(put.request.body).toEqual({ paymentId: shop.id, category: 'Unknown', all: true });
    put.flush(null);
    http.expectOne('/api/finance/spending').flush(viewOf([...steady(), { ...shop, category: 'Shopping', basis: 'Merchant' }], MONTHS));
    await fixture.whenStable();
    expect(text(fixture, 'spending-title')).toBe('Mai 2026');
    expect(el(fixture, 'spent-Unknown')).toBeNull();
    await unfold(fixture, 'spent-Shopping');
    await click(fixture, 'edit');
    await click(fixture, 'auto');
    expect(http.expectOne('/api/finance/categories').request.body).toEqual({ paymentId: shop.id, category: null, all: true });
  });

  it('fragt unbekannte Ausgaben einmal je Laden ab und lässt Beantwortetes stehen', async () => {
    const shop = { key: 'FNTS NORD', name: 'FNTS 4711 Nord' }, paypal = { key: 'PAYPAL', name: 'PayPal', service: true };
    const list = [
      pay('2026-05-07', -60, 'Unknown', 'FNTS 4711 Nord', { id: 'g1', shop }), pay('2026-04-07', -60, 'Unknown', 'FNTS 4711 Nord', { id: 'g2', shop }),
      pay('2026-05-06', -30, 'Unknown', 'PayPal', { id: 'p1', shop: paypal }), pay('2026-05-05', -10, 'Unknown', 'PayPal', { id: 'p2', shop: paypal }), pay('2026-05-04', 25, 'Unknown', 'Gutschrift'),
    ];
    const { http, fixture } = await open(viewOf(list, MONTHS));
    await showView(fixture, 'ungeklaert');
    expect(text(fixture, 'unclear-summary')).toBe('3 Ausgaben über zusammen 160,00 €');
    expect(text(fixture, 'unclear-FNTS NORD')).toContain('2 Zahlungen zusammen, zuletzt am 07.05.2026');
    // Nur der Name geht hinaus, und nur, wenn der Nutzer tippt; hinter PayPal gibt es nichts zu suchen.
    expect(el(fixture, 'unclear-FNTS NORD')!.querySelector('a')!.getAttribute('href')).toBe('https://duckduckgo.com/?q=FNTS%204711%20Nord');
    expect(el(fixture, 'unclear-p1')!.querySelector('a')).toBeNull();

    const page = fixture.debugElement.query(By.directive(Unclear)).componentInstance as Unclear;
    const answer = async (key: string, category: PaymentCategory, body: object, next: Payment[]) => {
      page['answer'](page['rows']().find((r) => r.key === key)!, category);
      const put = http.expectOne('/api/finance/categories');
      expect(put.request.body).toEqual(body);
      put.flush(null);
      http.expectOne('/api/finance/spending').flush(viewOf(next, MONTHS));
      await fixture.whenStable();
    };
    const housed = list.map((p) => (p.shop === shop ? { ...p, category: 'Housing' as const, basis: 'Merchant' as const } : p));
    await answer('FNTS NORD', 'Housing', { paymentId: 'g1', category: 'Housing', all: true }, housed);
    expect(text(fixture, 'unclear-summary')).toBe('2 Ausgaben über zusammen 40,00 €');
    expect(text(fixture, 'answered')).toBe('Wohnen und Garten');
    await click(fixture, 'rename');
    (el(fixture, 'name') as HTMLInputElement).value = ' Garage ';
    await click(fixture, 'name-save');
    expect(http.expectOne('/api/finance/categories').request.body).toEqual({ paymentId: 'g1', category: 'Housing', all: true, name: 'Garage' });
  });

  it('lässt stehen, was die KI gerade zugeordnet hat, sagt es dazu und lässt es ändern', async () => {
    const one = pay('2026-05-07', -60, 'Unknown', 'Zwirbelix', { id: 'g1', shop: { key: 'ZWIRBELIX', name: 'Zwirbelix' } });
    const { http, fixture } = await open(viewOf([one], MONTHS));
    await showView(fixture, 'ungeklaert');
    (fixture.debugElement.query(By.directive(ShopSort)).componentInstance as ShopSort).sorted.emit();
    http.expectOne('/api/finance/spending').flush(viewOf([{ ...one, category: 'Leisure', basis: 'Ai' }], MONTHS));
    await fixture.whenStable();
    expect(text(fixture, 'unclear-ZWIRBELIX')).toMatch(/von der KI zugeordnet.*Freizeit/);
    expect(el(fixture, 'change')).not.toBeNull();
  });

  it('fragt bei Menschen jede Zahlung einzeln, außer es ist immer derselbe Betrag', async () => {
    const shop = { key: 'ANNA BEISPIEL', name: 'Anna Beispiel' };
    const to = (id: string, day: string, amount: number, extra: Partial<Payment> = {}) => pay(day, amount, 'Unknown', 'Anna Beispiel', { id, shop, private: true, basis: 'None', ...extra });
    const list = [to('a', '2026-05-07', -400, { purpose: 'Danke' }), to('b', '2026-04-07', -520), to('m1', '2026-05-03', -300, { series: true, purpose: 'Mai' }), to('m2', '2026-04-03', -300, { series: true, purpose: 'April' })];
    const { http, fixture } = await open(viewOf(list, MONTHS));
    await showView(fixture, 'ungeklaert');
    expect(text(fixture, 'unclear-summary')).toBe('3 Ausgaben über zusammen 1.520,00 €');
    expect(text(fixture, 'unclear-a')).toMatch(/07\.05\.2026 · Danke.*400,00 €/);
    // Der letzte Zweck erklärt nicht die Summe; jede Zahlung steht mit Tag, Zweck und Betrag darunter.
    const series = text(fixture, 'unclear-ANNA BEISPIEL=300.00');
    expect(series).toContain('2 Zahlungen zusammen, zuletzt am 03.05.2026');
    expect(series).toMatch(/03\.05\.2026\s*300,00 €\s*Mai\s*03\.04\.2026\s*300,00 €\s*April/);
    expect(el(fixture, 'search')).toBeNull();
    const page = fixture.debugElement.query(By.directive(Unclear)).componentInstance as Unclear;
    page['answer'](page['rows']().find((r) => r.key === 'a')!, 'Repayment');
    expect(http.expectOne('/api/finance/categories').request.body).toEqual({ paymentId: 'a', category: 'Repayment', all: false });
    page['answer'](page['rows']().find((r) => r.key.endsWith('=300.00'))!, 'Housing');
    expect(http.expectOne('/api/finance/categories').request.body).toEqual({ paymentId: 'm1', category: 'Housing', all: false, same: true });
  });

  it('zeigt zugeklappt, was die App selbst eingeschätzt hat, und lässt es ändern', async () => {
    const list = [pay('2026-05-07', -700, 'Unknown', 'Fantasie Nord', { id: 'g1' }), pay('2026-05-06', -30, 'Shopping', 'PayPal', { id: 'p1', basis: 'Likely' }), pay('2026-05-05', -20, 'Leisure', 'Kino Muster')];
    const { fixture } = await open(viewOf(list, MONTHS));
    await showView(fixture, 'ungeklaert');
    expect(text(fixture, 'unclear-summary')).toBe('1 Ausgabe über zusammen 700,00 €');
    expect((el(fixture, 'guessed') as HTMLDetailsElement).open).toBe(false);
    expect(text(fixture, 'guessed')).toContain('30,00 €');
    expect(text(fixture, 'unclear-p1')).toMatch(/vermutet.*Einkaufen/);
    await click(fixture, 'bar-2026-05');
    expect(text(fixture, 'likely-hint')).toContain('1 Zahlung hat die App selbst eingeschätzt');
  });

  it('gilt bei Menschen als Vorgabe nur für diese eine Zahlung', async () => {
    const shop = { key: 'ANNA BEISPIEL', name: 'Anna Beispiel' };
    const { http, fixture } = await open(viewOf([pay('2026-05-07', -40, 'Other', 'Anna Beispiel', { id: 'a', shop, private: true, basis: 'Likely' })], MONTHS));
    await showView(fixture, 'ausgaben');
    await click(fixture, 'bar-2026-05');
    await unfold(fixture, 'spent-Other');
    await click(fixture, 'edit');
    await click(fixture, 'save');
    expect(http.expectOne('/api/finance/categories').request.body).toEqual({ paymentId: 'a', category: 'Other', all: false });
  });

  it('zeigt nach der letzten Antwort, dass nichts mehr offen ist', async () => {
    const one = pay('2026-05-07', -60, 'Unknown', 'Fantasie Nord', { id: 'g1' });
    const { http, fixture } = await open(viewOf([one], MONTHS));
    await showView(fixture, 'ungeklaert');
    const page = fixture.debugElement.query(By.directive(Unclear)).componentInstance as Unclear;
    page['answer'](page['rows']()[0], 'Gifts');
    const put = http.expectOne('/api/finance/categories');
    expect(put.request.body).toEqual({ paymentId: 'g1', category: 'Gifts', all: false });
    put.flush(null);
    http.expectOne('/api/finance/spending').flush(viewOf([{ ...one, category: 'Gifts', basis: 'ThisPayment' }], MONTHS));
    await fixture.whenStable();
    expect(text(fixture, 'unclear-done')).toContain('Alles zugeordnet');
    expect(text(fixture, 'unclear-g1')).toContain('Geschenke, Familie und Spenden');
  });

  it('zeigt je Laden eine Zeile, auf Wunsch wieder jede Zahlung nach Datum', async () => {
    const shop = { key: 'REWE', name: 'REWE' };
    const list = [pay('2026-05-07', -40, 'Groceries', 'REWE 1', { shop }), pay('2026-05-06', -10, 'Groceries', 'REWE 2', { shop }), pay('2026-05-05', -5, 'Groceries', 'Hofladen')];
    const { http, fixture } = await open(viewOf(list, MONTHS));
    await showView(fixture, 'ausgaben');
    (el(fixture, 'all-months')!.querySelector('button') as HTMLElement).click();
    await fixture.whenStable();
    await unfold(fixture, 'spent-Groceries');
    const rows = () => text(fixture, 'spent-Groceries');
    expect(rows()).toContain('2 Zahlungen, im Schnitt 25,00 €');
    expect(rows()).toContain('Hofladen');
    expect(rows()).not.toContain('07.05.26');
    await unfold(fixture, 'shop');
    expect(rows()).toContain('07.05.26');
    expect(rows().match(/REWE(?! \d)/g), 'der Name steht nur in der Überschrift').toHaveLength(1);
    await click(fixture, 'edit');
    expect(text(fixture, 'editor')).toContain('Für alle bei „REWE“');
    await click(fixture, 'save');
    http.expectOne('/api/finance/categories').flush(null);
    http.expectOne('/api/finance/spending').flush(viewOf(list, MONTHS));
    await fixture.whenStable();
    expect((el(fixture, 'shop') as HTMLDetailsElement).open).toBe(true);
    (el(fixture, 'by-day')!.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(el(fixture, 'shop')).toBeNull();
    expect(rows()).toMatch(/07\.05\.26.*06\.05\.26.*05\.05\.26/s);
  });

  it('zeigt freies Geld nur mit Bank und lädt nach einer Angabe neu', async () => {
    const without = await open(viewOf(steady(), MONTHS));
    expect(el(without.fixture, 'budget')).toBeNull();
    expect(el(without.fixture, 'checkup')).toBeNull();
    TestBed.resetTestingModule();
    const view = viewOf(steady(), MONTHS, { bankSince: '2025-01-01' });
    const { http, fixture } = await open(view);
    expect(text(fixture, 'free')).toContain('1.880 €');
    expect(el(fixture, 'spending')).toBeNull();
    await click(fixture, 'income-edit');
    await click(fixture, 'income-save');
    const put = http.expectOne('/api/finance/plan');
    expect([put.request.method, put.request.body]).toEqual(['PUT', { income: 2000, reserveMonths: 3 }]);
    put.flush(null);
    http.expectOne('/api/finance/spending').flush(view);
    http.expectOne('/api/finance/plan').flush({ ...budget, incomeStated: true });
    await fixture.whenStable();
    expect(text(fixture, 'budget')).toContain('von dir angegeben');
  });

  it('nennt den nächsten Schritt und speichert Angaben zu Versicherungen', async () => {
    const { http, fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01' }));
    expect(text(fixture, 'checkup-next')).toContain('Reicht meine Reserve?');
    expect(el(fixture, 'checkup-next')!.querySelector('a')!.getAttribute('href')).toBe('/finanzplan?ansicht=ziele');
    await showView(fixture, 'absichern');
    await click(fixture, 'cover-no');
    const saved = http.expectOne('/api/finance/advice/covers');
    expect(saved.request.body).toEqual({ kind: 'Liability', has: false });
    saved.flush(null);
    // Wie jemand anlegen soll, sagt der Finanzplan nicht, auch nicht über eine alte Adresse.
    await showView(fixture, 'anlegen');
    expect((fixture.nativeElement as HTMLElement).textContent).not.toMatch(/Deine Stufe|Wie lege ich an/);
  });

  it('führt von den Ausgaben zur Vorhersage der Sparrate', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01' }));
    await showView(fixture, 'sparrate');
    expect(text(fixture, 'forecast-early')).toContain('fehlt dein Einkommen');
  });

  it('zeigt im Überblick, was wichtig ist, und nimmt ein Ausblenden zurück', async () => {
    const view = viewOf(steady(), MONTHS, { bankSince: '2025-01-01' });
    const hint: Hint = { id: 'double:a+b', kind: 'Double', name: 'Möbel', amount: 89, day: '2026-06-04', likely: false, idea: null };
    const { http, fixture } = await open(view, [], [], NO_IDEAS, { ...NO_HINTS, hints: [hint] });
    expect(text(fixture, 'double:a+b')).toContain('Vielleicht doppelt bezahlt: Möbel');
    expect(el(fixture, 'hint-open')!.getAttribute('href')).toBe('/finanzplan?ansicht=regelmaessig&eintrag=double:a%2Bb');
    const answer = async (dismissed: boolean, hints: Hint[]) => {
      const put = http.expectOne('/api/finance/dismissed');
      expect(put.request.body).toEqual({ id: 'double:a+b', dismissed });
      put.flush(null);
      http.expectOne('/api/finance/spending').flush(view);
      http.expectOne('/api/finance/hints').flush({ ...NO_HINTS, hints });
      await fixture.whenStable();
    };
    await click(fixture, 'hint-hide');
    expect(el(fixture, 'hint-gone')).toBeNull();
    await answer(true, []);
    expect(el(fixture, 'double:a+b')).toBeNull();
    expect(text(fixture, 'hint-gone')).toContain('Ausgeblendet: Vielleicht doppelt bezahlt');
    await click(fixture, 'hint-undo');
    await answer(false, [hint]);
    expect(el(fixture, 'double:a+b')).not.toBeNull();
    expect(el(fixture, 'hint-gone')).toBeNull();
  });

  it('hat vier Unterseiten, zeigt jede Auswertung nur einmal und führt am Ende weiter', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01' }));
    const seen = (id: string) => el(fixture, id) !== null;
    const sections = () => [...(fixture.nativeElement as HTMLElement).querySelectorAll('[data-testid^="section-"] h2')].map((h) => h.textContent);
    expect(text(fixture, 'title')).toBe('Finanzplan');
    expect(sections()).toEqual(['Bin ich abgesichert?']);
    expect([seen('bank-known'), seen('budget-bar'), seen('covers')]).toEqual([true, true, true]);
    // Zuerst die Antwort, dann, wie man mit dem Plan arbeitet.
    expect(el(fixture, 'budget')!.compareDocumentPosition(el(fixture, 'plan-path')!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    await showView(fixture, 'ausgaben');
    expect(el(fixture, 'bank-known')).toBeNull();
    expect([seen('spending'), seen('budget-bar'), seen('saving-rate')]).toEqual([true, false, false]);
    // Alte Adressen finden ihren Abschnitt an der neuen Stelle.
    await showView(fixture, 'reihenfolge');
    expect(text(fixture, 'title')).toBe('Sparen und Ziele');
    expect(sections().slice(0, 3)).toEqual(['Was lege ich zurück?', 'Wo kann ich weniger ausgeben?', 'Wofür spare ich?']);
    expect([seen('goals'), seen('budget-bar'), seen('covers')]).toEqual([true, false, false]);
    // Welche Banken zählen, steht nur einmal, unter „Dein Stand“.
    expect(el(fixture, 'bank-known')).toBeNull();
    expect(el(fixture, 'next-page')!.getAttribute('href')).toBe('/finanzplan?ansicht=monat');
    await showView(fixture, 'bilanz');
    expect(text(fixture, 'title')).toBe('Finanzplan');
  });

  it('zeigt die Sparrate mit und ohne erkannte feste Überweisung', async () => {
    const month = { month: '2026-05-01', income: 2000, spent: 1700, left: 300, target: 400, level: 'Close' };
    const standing = [{ accountId: null, name: 'Depot', since: '2026-03-01', perMonth: 450, kept: 400, bookedUntil: null, use: null }];
    for (const s of [[], standing]) {
      const saving = { percent: 20, eur: null, income: 2000, usual: 0.15, limit: 1600, months: [month], fixed: 0.3, drift: null, savesAfter: null, now: null, standing: s } as unknown as SpendingView['saving'];
      const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01', saving }));
      await showView(fixture, 'sparrate');
      expect([el(fixture, 'saving-rate') !== null, el(fixture, 'saving-now') !== null]).toEqual([true, true]);
      TestBed.resetTestingModule();
    }
  });

  it('zeigt den Rückblick und sagt ohne vollen Monat, dass noch Daten fehlen', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01' }));
    await showView(fixture, 'monat');
    expect(text(fixture, 'review-month')).toBe('Mai 2026');
    expect(text(fixture, 'year-name')).toBe('2026');
    TestBed.resetTestingModule();
    const early = (await open(viewOf(steady(), MONTHS, { bankSince: '2026-05-20' }))).fixture;
    await showView(early, 'monat');
    expect(el(early, 'review')).toBeNull();
    expect(text(early, 'section-empty')).toContain('noch nicht lange genug');
  });

  it('zeigt Vorschläge aus Gebühren auch ohne Bank und Zahlungen', async () => {
    const fees = { id: 'idea:fees:x', kind: 'TradingFees' as const, name: 'Börse', amount: 90, gain: null, year: null, accountId: 'x', count: 9 };
    const { http, fixture } = await open(null, [], [], { ...NO_IDEAS, open: [fees] });
    await showView(fixture, 'sparen');
    expect(text(fixture, 'bank-step')).toContain('Verbinde zuerst dein Bankkonto');
    expect(text(fixture, 'idea:fees:x')).toContain('Handelsgebühren bei Börse');
    expect(el(fixture, 'spending')).toBeNull();
    await click(fixture, 'accept');
    const put = http.expectOne('/api/finance/accepted');
    expect(put.request.body).toEqual({ id: 'idea:fees:x', accepted: true });
    put.flush(null);
    http.expectOne('/api/finance/spending').flush(null);
    http.expectOne('/api/finance/ideas').flush({ ...NO_IDEAS, accepted: [{ id: 'idea:fees:x', kind: 'TradingFees', name: 'Börse', on: '2026-12-29', perYear: 90, outcome: 'TooEarly', saved: null }] });
    await fixture.whenStable();
    expect(text(fixture, 'accepted-idea:fees:x')).toContain('Messbar ab dem 29.03.2027');
  });

  it('nennt den laufenden Monat unvollständig', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01' }));
    await showView(fixture, 'ausgaben');
    expect(text(fixture, 'spending-title')).toBe('Juni 2026 (bisher)');
    expect(text(fixture, 'spending-known')).toContain('Vollständig bis 10.06.2026.');
  });
});
