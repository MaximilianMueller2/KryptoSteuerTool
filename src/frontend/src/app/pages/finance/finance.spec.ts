import { signal } from '@angular/core';
import { Payment, PaymentCategory, SpendingMonth, SpendingView } from '../../core/api/finance-api';
import { AccountStats, Connection } from '../../core/api/models';
import { ConnectionStore } from '../../core/stores/connection-store';
import { OverviewStore } from '../../core/stores/overview-store';
import { el, emptyOverview, setup, text } from '../../testing';
import { FinancePage } from './finance-page/finance-page';
import { isWhole, summaryOf, usualOf } from './spending-view';

let ids = 0;
const pay = (day: string, amount: number, category: PaymentCategory, merchant: string | null = 'Laden', extra: Partial<Payment> = {}): Payment => ({ id: `p${ids++}`, accountId: 'a', day, amount, merchant, purpose: null, category, basis: 'Name', alike: 1, ...extra });
/** Monate mit Summen aus den Zahlungen, wie der Server sie liefert. */
function viewOf(payments: Payment[], months: string[], extra: Partial<SpendingView> = {}): SpendingView {
  return {
    months: months.map((month): SpendingMonth => {
      const spent: SpendingMonth['spent'] = {};
      for (const p of payments.filter((x) => x.day.startsWith(month) && !['Income', 'Moved'].includes(x.category))) spent[p.category] = (spent[p.category] ?? 0) - p.amount;
      return { month: `${month}-01`, spent, income: 0 };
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

describe('Finanzplan', () => {
  const account = (id: string, type: AccountStats['type'], name: string): AccountStats => ({ id, name, platform: name, type, transactions: 0, years: [], imports: 0, lastImportAtUtc: null });
  const finished = signal(0);
  async function open(view: SpendingView | null, accounts: AccountStats[] = [], connected: Partial<Connection>[] = []) {
    const { http, create } = setup(FinancePage, [
      { provide: ConnectionStore, useValue: { finished, of: (id: string) => connected.find((c) => c.accountId === id), all: () => connected } },
      { provide: OverviewStore, useValue: { overview: signal({ ...emptyOverview, accountStats: accounts }), refresh: () => undefined } },
    ]);
    const fixture = create();
    await fixture.whenStable();
    http.expectOne('/api/finance/spending').flush(view);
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

  it('führt ohne Bankkonto zuerst dorthin, auch wenn es noch gar nichts gibt', async () => {
    const { fixture } = await open(null);
    expect(text(fixture, 'bank-step')).toContain('Verbinde zuerst dein Bankkonto');
    expect(el(fixture, 'connect')!.getAttribute('href')).toBe('/konten?art=bank');
    expect(el(fixture, 'spending')).toBeNull();
  });

  it('zeigt Kartenzahlungen schon ohne Bank und sagt, was fehlt', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS), [account('g', 'Bank', 'Giro')]);
    expect(el(fixture, 'connect')!.getAttribute('href')).toBe('/konten?konto=g');
    expect(text(fixture, 'spending-gap')).toContain('Miete, Lastschriften und Überweisungen fehlen');
    expect(text(fixture, 'spending-figures')).toContain('790 €');
  });

  it('mit Bank bleibt nur der Hinweis auf weitere Konten und auf gestörte Verbindungen', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01' }), [account('g', 'Bank', 'Giro'), account('t', 'Bank', 'Tagesgeld')], [{ accountId: 'g', error: null }, { accountId: 't', error: 'abgelaufen' }]);
    expect(el(fixture, 'bank-step')).toBeNull();
    expect(text(fixture, 'bank-known')).toContain('Giro, Tagesgeld');
    expect(text(fixture, 'bank-broken')).toContain('Tagesgeld');
    expect(el(fixture, 'spending-gap')).toBeNull();
  });

  it('wartet nach dem Verbinden auf die ersten Umsätze', async () => {
    const { fixture } = await open(null, [account('g', 'Bank', 'Giro')], [{ accountId: 'g', error: null }]);
    expect(el(fixture, 'bank-step')).toBeNull();
    expect(el(fixture, 'bank-waiting')).not.toBeNull();
  });

  it('ordnet einen Händler neu zu; Monat, Aufgeklapptes und Auswahl bleiben dabei stehen', async () => {
    const shop = pay('2026-05-07', -40, 'Unknown', 'Blumen Fantasie', { alike: 3, basis: 'None' });
    const { http, fixture } = await open(viewOf([...steady(), shop], MONTHS));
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

  it('nennt den laufenden Monat unvollständig', async () => {
    const { fixture } = await open(viewOf(steady(), MONTHS, { bankSince: '2025-01-01' }));
    await click(fixture, 'bar-2026-06');
    expect(text(fixture, 'spending-title')).toBe('Juni 2026 (bisher)');
    expect(text(fixture, 'spending-gap')).toContain('Vollständig bis 10.06.2026.');
  });
});
