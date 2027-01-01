import { signal } from '@angular/core';
import { BudgetView, GoalInput, GoalState, PlanSettings } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { OverviewStore } from '../../../core/stores/overview-store';
import { el, emptyOverview, setup, text } from '../../../testing';
import { Goals } from '../goals/goals';
import { Budget } from './budget';
import { goalText, monthsText, partsOf } from './budget-view';

const view = (extra: Partial<BudgetView> = {}): BudgetView => ({
  months: 6, from: '2026-06-01', to: '2026-11-01', readyFrom: null, income: 2600, incomeStated: false, measuredIncome: 2600, fixed: 850, everyday: 400, rare: 100, costs: 1350, free: 1250, saving: 300, reserveMonths: 3,
  reserve: { cash: 5000, forGoals: 950, available: 4050, months: 3, targetMonths: 3, target: 4050, missing: 0 }, goals: [], refreshing: false, steps: [], outlook: null, ...extra,
});
const goal = (name: string, extra: Partial<GoalState> = {}, own: Partial<GoalInput> = {}): GoalState => ({
  goal: { id: name, name, target: 1000, by: null, saved: 200, savedOn: '2026-12-01', accountId: null, ...own }, saved: 200, missing: 800, done: false, perMonth: null, fits: null, reached: null, overdue: false, ...extra,
} as GoalState);
const input = (e: HTMLElement | null, value: string) => {
  (e as HTMLInputElement).value = value;
  e!.dispatchEvent(new Event('input'));
};

describe('Freies Geld', () => {
  it('teilt den Balken nach Einkommen auf und lässt Leeres weg', () => {
    expect(partsOf(view({ everyday: 450, rare: 0, costs: 1300, free: 1300 }), 300).map((p) => [p.id, p.value, Math.round(p.width)])).toEqual([['fixed', 850, 33], ['everyday', 450, 17], ['kept', 300, 12], ['free', 1000, 38]]);
    // Zurückgelegtes nimmt nie mehr Platz ein, als übrig bleibt.
    expect(partsOf(view({ free: 200 }), 500).slice(-1).map((p) => [p.id, p.value])).toEqual([['kept', 200]]);
    expect(partsOf(view({ makeup: { fixed: 850, everyday: 400, travel: 60, trips: 2, large: 40, largeCount: 1, months: 10, largeFrom: 200 } })).find((p) => p.id === 'rare')).toMatchObject({ value: 100, note: 'etwa 2 Reisen und 1 Zahlung ab 200 € in 10 Monaten, gleichmäßig verteilt' });
    // Reicht das Geld nicht, füllen die Kosten den Balken allein.
    expect(partsOf(view({ free: -200 })).reduce((s, p) => s + p.width, 0)).toBeCloseTo(100, 5);
    expect(partsOf(view({ fixed: null, everyday: null, rare: null, costs: null, free: null }))).toEqual([]);
  });

  it('nennt die Reichweite der Reserve verständlich', () => {
    expect([0.4, 1, 2.34, 12.4, 80].map(monthsText)).toEqual(['weniger als 1 Monat', '1 Monat', '2,3 Monate', '12 Monate', 'über 5 Jahre']);
  });

  it('beschreibt jedes Ziel mit dem, was bekannt ist', () => {
    const says = (g: GoalState, known = true) => goalText(g, known).text + (goalText(g, known).chip ? ` [${goalText(g, known).chip}]` : '');
    expect(says(goal('a', { done: true, missing: 0 }))).toBe('Das Geld ist da. [Erreicht]');
    expect(says(goal('a', { missing: null, saved: null }))).toBe('Der Stand dieses Kontos ist gerade nicht bekannt.');
    expect(says(goal('a', { perMonth: 160, fits: true }, { by: '2027-05-01' }))).toBe('160 € im Monat bis Mai 2027 [Passt]');
    expect(says(goal('a', { perMonth: 160, fits: false }, { by: '2027-05-01' }))).toBe('160 € im Monat bis Mai 2027 [Reicht bis dahin nicht]');
    expect(says(goal('a', { perMonth: 160 }, { by: '2027-05-01' }), false)).toBe('160 € im Monat bis Mai 2027');
    expect(says(goal('a', { reached: '2027-04-01' }))).toContain('Etwa im April 2027');
    expect(says(goal('a'))).toContain('Zurzeit bleibt dafür nichts übrig');
    expect(says(goal('a', { overdue: true }, { by: '2026-10-01' }))).toContain('Der Termin Oktober 2026 ist vorbei, es fehlen noch 800 €.');
  });

  async function open(v: BudgetView) {
    const fixture = setup(Budget).create();
    fixture.componentRef.setInput('view', v);
    const sent: PlanSettings[] = [];
    fixture.componentInstance.saved.subscribe((s) => sent.push(s));
    await fixture.whenStable();
    return { fixture, sent };
  }

  it('zeigt frei, Aufteilung und Reserve; das eigene Einkommen lässt sich setzen und zurücknehmen', async () => {
    const { fixture, sent } = await open(view());
    expect(text(fixture, 'free')).toBe('1.250 € sind in einem üblichen Monat frei');
    expect(text(fixture, 'budget-kept')).toContain('300 €');
    expect(text(fixture, 'reserve-months')).toBe('3 Monate');
    expect(text(fixture, 'reserve-gap')).toBe('Dein Ziel ist erreicht.');
    (el(fixture, 'income-edit') as HTMLElement).click();
    await fixture.whenStable();
    input(el(fixture, 'income-input'), '2.800,50');
    // Neue Daten während der Eingabe setzen sie nicht zurück.
    fixture.componentRef.setInput('view', view({ income: 2500, measuredIncome: 2500 }));
    await fixture.whenStable();
    expect((el(fixture, 'income-input') as HTMLInputElement).value).toBe('2.800,50');
    (el(fixture, 'income-save') as HTMLElement).click();
    fixture.componentRef.setInput('view', view({ income: 2800.5, incomeStated: true }));
    await fixture.whenStable();
    expect(text(fixture, 'budget')).toContain('von dir angegeben, auf den Konten waren es 2.600 €');
    (el(fixture, 'income-edit') as HTMLElement).click();
    await fixture.whenStable();
    (el(fixture, 'income-measure') as HTMLElement).click();
    expect(sent).toEqual([{ income: 2800.5, reserveMonths: 3 }, { income: null, reserveMonths: 3 }]);
  });

  it('sagt, was fehlt, statt eine Zahl zu erfinden', async () => {
    const none = { fixed: null, everyday: null, rare: null, costs: null, free: null, income: null, measuredIncome: null };
    const early = await open(view({ ...none, months: 1, from: null, to: null, readyFrom: '2027-02-01', reserve: { cash: 500, forGoals: 0, available: 500, months: null, targetMonths: 3, target: null, missing: null } }));
    expect(text(early.fixture, 'budget-early')).toContain('1 von 3 vollen Monaten mit Bankumsätzen sind da. Voraussichtlich ab Februar 2027');
    expect(el(early.fixture, 'free')).toBeNull();
    expect(el(early.fixture, 'budget-bar')).toBeNull();
    expect(text(early.fixture, 'reserve')).toContain('500 € sind verfügbar');
    early.fixture.componentRef.setInput('view', view({ income: null, measuredIncome: null, free: null, reserve: null }));
    await early.fixture.whenStable();
    expect(text(early.fixture, 'no-income')).toContain('Ist dein Gehaltskonto verbunden?');
    expect(el(early.fixture, 'reserve')).toBeNull();
    early.fixture.componentRef.setInput('view', view({ free: -80 }));
    await early.fixture.whenStable();
    expect(text(early.fixture, 'free')).toBe('80 € fehlen dir in einem üblichen Monat');
  });
});

describe('Ziele', () => {
  const account = (id: string): AccountStats => ({ id, name: `Konto ${id}`, platform: 'Bank', type: 'Bank', transactions: 0, years: [], imports: 0, lastImportAtUtc: null });

  it('legt an, ändert und löscht erst nach Rückfrage', async () => {
    const { create } = setup(Goals, [{ provide: OverviewStore, useValue: { overview: signal({ ...emptyOverview, accountStats: [account('x'), account('y')] }) } }]);
    const fixture = create();
    fixture.componentRef.setInput('view', view());
    const [saved, removed]: [GoalInput[], string[]] = [[], []];
    fixture.componentInstance.saved.subscribe((g) => saved.push(g));
    fixture.componentInstance.removed.subscribe((id) => removed.push(id));
    await fixture.whenStable();
    const click = async (id: string) => {
      (el(fixture, id) as HTMLElement).click();
      await fixture.whenStable();
    };
    await click('goal-add');
    expect((el(fixture, 'goal-save') as HTMLButtonElement).disabled).toBe(true);
    input(el(fixture, 'goal-name'), ' Urlaub ');
    input(el(fixture, 'goal-target'), '1.500');
    input(el(fixture, 'goal-by'), '2027-06-01');
    await fixture.whenStable();
    await click('goal-save');
    expect(saved).toEqual([{ id: null, name: 'Urlaub', target: 1500, by: '2027-06-01', saved: 0, accountId: null }]);

    fixture.componentRef.setInput('view', view({ goals: [goal('Rad', { reached: '2027-03-01' }), goal('Haus', { saved: null, missing: null }, { accountId: 'x' })] }));
    await fixture.whenStable();
    expect(text(fixture, 'goal-Rad')).toContain('200 € von 1.000 €');
    expect(text(fixture, 'goal-Haus')).toContain('– von 1.000 €, Stand von Konto x');
    await click('goal-edit');
    input(el(fixture, 'goal-saved'), '450');
    // Neue Daten während der Eingabe setzen sie nicht zurück.
    fixture.componentRef.setInput('view', view({ goals: [goal('Rad'), goal('Haus')] }));
    await fixture.whenStable();
    expect((el(fixture, 'goal-saved') as HTMLInputElement).value).toBe('450');
    await click('goal-save');
    expect(saved[1]).toEqual({ id: 'Rad', name: 'Rad', target: 1000, by: null, saved: 450, accountId: null });
    await click('goal-remove');
    expect(removed).toEqual([]);
    await click('goal-remove-yes');
    expect(removed).toEqual(['Rad']);
  });
});
