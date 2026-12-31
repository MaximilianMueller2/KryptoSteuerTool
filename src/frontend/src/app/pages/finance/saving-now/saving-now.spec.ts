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
  it('zerlegt das ganze Einkommen und nennt, was noch ginge', () => {
    const v = savingNowOf(plan(), saving(standing()), accounts)!;
    expect(v.parts.map((p) => [p.id, p.value])).toEqual([['fixed', 1000], ['everyday', 500], ['seldom', 300], ['kept', 450], ['more', 250]]);
    expect(v.parts.reduce((s, p) => s + p.value, 0)).toBe(2500);
    expect(v.parts[2].note).toBe('etwa 2 Reisen und 1 Zahlung ab 200 € in 10 Monaten, gleichmäßig verteilt');
    expect([v.fixed, v.more, v.over, v.to]).toEqual([500, 250, 0, '„Mein Depot“']);
  });

  it('sagt, wenn mehr überwiesen wird, als übrig bleibt, und kommt ohne feste Überweisung aus', () => {
    const over = savingNowOf(plan({ free: 300 }), saving(standing()), accounts)!;
    expect([over.more, over.over, over.parts.find((p) => p.id === 'kept')!.value]).toEqual([0, 150, 300]);
    expect(savingNowOf(plan(), saving(), accounts)).toMatchObject({ fixed: 0, kept: 80, more: 620, places: [] });
    expect(savingNowOf(plan({ free: null }), saving(), accounts)).toBeNull();
  });

  it('sagt, was dort wieder ausgegeben wurde, statt nur ein Minus zu nennen', async () => {
    const f = await show(saving(standing({ perMonth: 800, kept: 600 })), plan({ free: 500 }));
    expect(text(f, 'now-returned')).toContain('200 € davon hast du im Schnitt dort wieder ausgegeben oder zurückgeholt. Zurückgelegt sind also 600 €');
    expect(text(f, 'now-over')).toContain('Auch ohne das wieder Ausgegebene sind das 100 € mehr');
  });

  it('nennt die Gewohnheit, wie sie ist: wöchentlich, vierteljährlich, als Anteil oder schwankend', () => {
    const how = (extra: Partial<StandingSaving>) => savingNowOf(plan(), saving(standing(extra)), accounts)!.how;
    expect(how({ rhythm: 'Weekly', each: 50 })).toBe('im Monat: Jede Woche gehen 50 €');
    expect(how({ rhythm: 'Quarterly', each: 600 })).toBe('im Monat: Alle drei Monate gehen 600 €');
    expect(how({ pattern: 'Share', each: 0.1 })).toContain('immer etwa 10 % von dem, was hereinkommt');
    expect(how({ pattern: 'Varying', each: 190 })).toContain('mal mehr, mal weniger');
  });

  async function show(s: SavingView, p = plan()) {
    const fixture = setup(SavingNow).create();
    for (const [k, v] of Object.entries({ plan: p, saving: s, accounts })) fixture.componentRef.setInput(k, v);
    await fixture.whenStable();
    return fixture;
  }

  it('zeigt, was aus dem Geld wurde, und nie, was es einmal wert sein könnte', async () => {
    const f = await show(saving(standing()));
    expect(text(f, 'now-fixed')).toContain('500 € gehen jeden Monat auf „Mein Depot“, seit August 2026. Das sind 20 % deines Einkommens.');
    expect(text(f, 'now-more')).toContain('250 € im Monat wären');
    expect(text(f, 'place-0')).toContain('Was auf „Mein Depot“ aus dem Geld wurde');
    expect([text(f, 'part-invested'), text(f, 'part-spent'), text(f, 'part-left')]).toEqual([expect.stringContaining('1.600 €'), expect.stringContaining('200 €'), expect.stringContaining('200 €')]);
    expect(text(f, 'place-0')).toContain('bis 30.11.2026');
    expect((f.nativeElement as HTMLElement).textContent).not.toMatch(/Rendite|in zehn Jahren|lohnt/);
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
