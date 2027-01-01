import { BudgetView, SavingView, StandingSaving } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { el, setup, text } from '../../../testing';
import { SavingNow } from './saving-now';
import { savingNowOf } from './saving-now-view';

const plan = (extra: Partial<BudgetView> = {}) => ({ income: 2500, free: 700, saving: 80, makeup: { fixed: 1000, everyday: 500, travel: 200, trips: 2, large: 100, largeCount: 1, months: 10, largeFrom: 200 }, ...extra }) as BudgetView;
const standing = (extra: Partial<StandingSaving> = {}): StandingSaving => ({ accountId: 'depot', name: null, since: '2026-08-01', perMonth: 500, kept: 450, bookedUntil: '2026-11-30', use: { until: '2026-11-30', paidIn: 2000, invested: 1600, spent: 200, back: 0, left: 200 }, ...extra });
const saving = (...s: StandingSaving[]) => ({ standing: s }) as unknown as SavingView;
const accounts = [{ id: 'depot', name: 'Mein Depot' }] as AccountStats[];

describe('Was heute zurückgelegt wird', () => {
  it('rechnet vom festen Betrag zu dem, was bleibt, und verschmilzt nichts davon', () => {
    const v = savingNowOf(plan(), saving(standing({ perMonth: 800, extra: 40, returned: 90, kept: 750 })), accounts)!;
    expect([v.fixed, v.unit, v.about, v.kept]).toEqual([800, 'fest im Monat', 'auf „Mein Depot“', 750]);
    expect(v.lines.map((l) => [l.label, l.value])).toEqual([['Fest überwiesen', 800], ['Einzeln dazu, im Schnitt', 40], ['Dort wieder ausgegeben oder zurückgeholt', -90]]);
    // Kommt nichts dazu und geht nichts weg, braucht es keine Rechnung.
    expect(savingNowOf(plan(), saving(standing({ extra: 0, returned: 0, kept: 500 })), accounts)!.lines).toEqual([]);
    const two = savingNowOf(plan(), saving(standing(), standing({ accountId: null, name: 'Broker Muster', perMonth: 100, kept: 100 })), accounts)!;
    expect([two.fixed, two.about, two.lines.slice(0, 2).map((l) => l.label)]).toEqual([600, 'auf 2 eigene Konten', ['Auf „Mein Depot“', 'Auf „Broker Muster“']]);
  });

  it('sagt, wenn mehr zurückgelegt wird, als übrig bleibt, und kommt ohne feste Überweisung aus', () => {
    expect(savingNowOf(plan({ free: 300 }), saving(standing()), accounts)).toMatchObject({ more: 0, over: 150 });
    expect(savingNowOf(plan(), saving(standing()), accounts)).toMatchObject({ more: 250, over: 0 });
    expect(savingNowOf(plan(), saving(), accounts)).toMatchObject({ fixed: 0, kept: 80, more: 620, places: [] });
    expect(savingNowOf(plan({ free: null }), saving(), accounts)).toBeNull();
  });

  it('nennt die Gewohnheit, wie sie ist: wöchentlich, vierteljährlich, als Anteil oder schwankend', () => {
    const say = (extra: Partial<StandingSaving>) => { const v = savingNowOf(plan(), saving(standing(extra)), accounts)!; return `${v.unit}, ${v.about}`; };
    expect(say({ rhythm: 'Weekly', each: 50 })).toBe('fest im Monat, jede Woche 50 € auf „Mein Depot“');
    expect(say({ rhythm: 'Quarterly', each: 600 })).toBe('fest im Monat, alle drei Monate 600 € auf „Mein Depot“');
    expect(say({ pattern: 'Share', each: 0.1 })).toBe('im Schnitt im Monat, etwa 10 % von jedem Einkommen, auf „Mein Depot“');
    expect(say({ pattern: 'Varying', each: 190 })).toBe('im Schnitt im Monat, mal mehr, mal weniger, auf „Mein Depot“');
  });

  async function show(s: SavingView, p = plan()) {
    const fixture = setup(SavingNow).create();
    for (const [k, v] of Object.entries({ plan: p, saving: s, accounts })) fixture.componentRef.setInput(k, v);
    await fixture.whenStable();
    return fixture;
  }

  it('belegt den Betrag mit den Überweisungen und nennt nie, was er einmal wert sein könnte', async () => {
    const transfers = [{ day: '2026-11-17', amount: 45, regular: false }, { day: '2026-11-02', amount: 500, regular: true }];
    const f = await show(saving(standing({ extra: 20, returned: 70, transfers })));
    expect(text(f, 'now-fixed')).toBe('500 € fest im Monat');
    expect(text(f, 'now-about')).toBe('auf „Mein Depot“, seit August 2026');
    expect([text(f, 'line-extra'), text(f, 'line-returned'), text(f, 'now-kept')]).toEqual([expect.stringContaining('+20 €'), expect.stringContaining('−70 €'), expect.stringContaining('450 €')]);
    expect(text(f, 'transfers-0')).toMatch(/17\.11\.2026\s*einzeln\s*45,00 €\s*02\.11\.2026\s*fest\s*500,00 €/);
    expect(text(f, 'now-more')).toContain('250 € im Monat bleiben darüber hinaus');
    expect(text(f, 'place-0')).toContain('Was auf „Mein Depot“ aus dem Geld wurde');
    expect([text(f, 'part-invested'), text(f, 'part-spent'), text(f, 'part-left')]).toEqual([expect.stringContaining('1.600 €'), expect.stringContaining('200 €'), expect.stringContaining('200 €')]);
    expect(text(f, 'place-0')).toContain('bis zum 30.11.2026');
    expect((f.nativeElement as HTMLElement).textContent).not.toMatch(/Rendite|in zehn Jahren|lohnt/);
  });

  it('sagt, woher das Geld kommt, wenn weniger übrig bleibt', async () => {
    const over = await show(saving(standing()), plan({ free: 300 }));
    expect(text(over, 'now-over')).toContain('bleiben 300 € im Monat übrig. Die fehlenden 150 €');
  });

  it('nennt den fehlenden Schritt, wenn die Buchungen zu alt sind oder das Konto unbekannt ist', async () => {
    const old = await show(saving(standing({ use: null, bookedUntil: '2026-07-14' })));
    expect(text(old, 'place-0')).toContain('nur bis 14.07.2026');
    expect(el(old, 'place-0')!.querySelector('a')!.getAttribute('href')).toBe('/konten');
  });

  it('kennt das Konto nicht beim Namen des Nutzers, sondern beim Empfänger der Bank', async () => {
    const f = await show(saving(standing({ accountId: null, name: 'Broker Muster', use: null, bookedUntil: null })));
    expect(text(f, 'place-0')).toContain('Was auf „Broker Muster“ aus dem Geld wurde');
    expect(text(f, 'place-0')).toContain('kennt die App noch nicht');
  });
});
