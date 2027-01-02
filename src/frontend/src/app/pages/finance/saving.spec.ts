import { AcceptedIdea, Idea, IdeasView, PaymentCategory, SavingMonth, SavingView, SpendingView } from '../../core/api/finance-api';
import { el, setup, text } from '../../testing';
import { textOf, acceptedTitle, outcomeOf } from './ideas/ideas-view';
import { leversOf, perMonth } from './ideas/levers-view';
import { choicesOf, driftOf, levelOf, positionOf, raiseOf, readingOf } from './saving-rate/saving-view';
import { SavingRate } from './saving-rate/saving-rate';
import { shareText, sharesOf } from './shares/shares-view';
import { Spending } from './spending/spending';

const month = (m: string, spent: number, income = 2000, target: number | null = 400): SavingMonth => ({ month: `${m}-01`, income, spent, left: income - spent, rate: income ? (income - spent) / income : null, target, level: target ? levelOf(income - spent, target) : null });
const saving = (extra: Partial<SavingView> = {}): SavingView => ({
  percent: 20, eur: null, income: 2000, usual: 0.25, limit: 1600, months: [month('2026-03', 1500), month('2026-04', 1500), month('2026-05', 1700)], fixed: 900, drift: null, savesAfter: null,
  now: { until: '2026-06-10', spent: 700, due: 100, everyday: 400, end: month('2026-06', 1200), room: 800, daysLeft: 20, spentUntil: 690, before: 650 }, ...extra,
});
const spent = (m: string, of: Partial<Record<PaymentCategory, number>>, saved = 0) => ({ month: `${m}-01`, spent: of, income: 0, saved });
const view = (extra: Partial<SpendingView> = {}): SpendingView => ({
  months: [spent('2026-02', { Groceries: 100 }), spent('2026-03', { Housing: 1000, Groceries: 500 }), spent('2026-04', { Housing: 1000, Groceries: 500 }, 300), spent('2026-05', { Housing: 1000, Groceries: 500, Travel: 200 }), spent('2026-06', { Housing: 500, Groceries: 200 })],
  payments: ([['Housing', '2026-06-02', -500], ['Groceries', '2026-06-04', -200], ['Housing', '2026-04-02', -1000], ['Groceries', '2026-04-04', -500], ['Saving', '2026-04-05', -300]] as const).map(([category, day, amount], i) => ({ id: `p${i}`, accountId: 'a', day, amount, merchant: 'Laden', purpose: null, category, basis: 'Name' as const, alike: 1 })),
  knownUntil: '2026-06-10', bankSince: '2026-02-01', withoutValue: 0, regular: [], doubles: [], dismissed: [], saving: saving(), ...extra,
});
const idea = (id: string, kind: Idea['kind'], amount: number, gain: number | null, extra: Partial<Idea> = {}): Idea => ({ id, kind, name: null, amount, gain, year: null, accountId: null, count: null, ...extra });
const ideas = (...open: Idea[]): IdeasView => ({ open, accepted: [], hidden: [], refreshing: false });

describe('Sparrate lesen', () => {
  it('stuft wie der Server ein und zeigt das Ziel am Anfang von Grün', () => {
    expect([400, 395, 330, 120, 90, -50].map((l) => levelOf(l, 400))).toEqual(['Kept', 'Kept', 'Close', 'Under', 'Missed', 'Missed']);
    expect([positionOf(-50, 400), positionOf(300, 400), positionOf(900, 400)]).toEqual([0, 0.5, 1]);
  });

  it('schlägt Sparraten rund um das Übliche vor', () => {
    expect([choicesOf(null), choicesOf(-0.1), choicesOf(0.42), choicesOf(0.95)]).toEqual([[5, 10, 15, 20, 25, 30], [5, 10, 15, 20, 25, 30], [30, 35, 40, 45, 50, 55], [65, 70, 75, 80, 85, 90]]);
  });

  it('nimmt den laufenden Monat nur für sich und fasst sonst volle Monate zusammen', () => {
    expect(readingOf(saving(), ['2026-06'])).toMatchObject({ rate: 0.4, running: true, level: 'Kept' });
    expect(readingOf(saving(), ['2026-02', '2026-03', '2026-04', '2026-05', '2026-06'])).toMatchObject({ left: 1300, income: 6000, months: 3, kept: 2, running: false, level: 'Kept' });
    expect(readingOf(saving(), ['2026-02'])).toBeNull();
    expect(readingOf(saving({ months: [month('2026-05', 1500, 2000, null)] }), ['2026-05'])).toMatchObject({ agreed: null, level: null });
  });

  it('nennt ein höheres Ziel erst nach drei gehaltenen Monaten und Veränderungen nur, wenn sie zählen', () => {
    expect(raiseOf(saving({ months: ['2026-03', '2026-04', '2026-05'].map((m) => month(m, 1400)) }))).toMatchObject({ to: 30 });
    expect(raiseOf(saving())).toBeNull();
    const drift = (incomeBefore: number, incomeNow: number, spentBefore: number, spentNow: number) => driftOf(saving({ drift: { incomeBefore, incomeNow, spentBefore, spentNow } }));
    expect(drift(2000, 2400, 1400, 1700)).toContain('Vom Mehr bleiben dir 100 €');
    expect(drift(2000, 2200, 1400, 1700)).toContain('blieb nichts übrig');
    expect(drift(2000, 2010, 1400, 1700)).toContain('bei etwa gleichem Einkommen');
    expect([drift(2000, 2010, 1400, 1430), driftOf(saving())]).toEqual([null, null]);
  });
});

describe('Anteile', () => {
  it('beziehen sich auf das Einkommen und rechnen nur mit Monaten, deren Einkommen bekannt ist', () => {
    const v = view();
    expect(sharesOf(v, [v.months[2]])!.of('Groceries')).toBe(0.25);
    expect(sharesOf(v, v.months)).toMatchObject({ months: 3, ofIncome: true });
    const cards = view({ saving: null });
    expect(sharesOf(cards, [cards.months[1]])).toMatchObject({ ofIncome: false });
    expect(sharesOf(cards, [spent('2026-01', {})])).toBeNull();
    expect([shareText(0.004), shareText(0.125), shareText(0)]).toEqual(['unter 1 %', '13 %', '0 %']);
  });
});

describe('Da geht noch was', () => {
  it('zählt Gewohnheiten halb, eigene Vergleiche ganz und lässt Unbezifferbares weg', () => {
    const levers = leversOf(ideas(idea('idea:habit:tobacco', 'Habit', 1200, 1200, { name: 'Zigaretten und Tabak' }), idea('idea:category:EatingOut', 'Rise', 2400, 720, { category: 'EatingOut' }), idea('idea:contract:x', 'Compare', 500, null, { name: 'x' }), idea('idea:own:abc', 'OwnHabit', 240, 240, { name: 'Kaffee' })));
    expect(levers.map((l) => [l.name, l.perMonth, l.habit])).toEqual([['Essen gehen: teurer geworden', 60, null], ['Zigaretten und Tabak', 50, null], ['Kaffee', 10, 'abc']]);
    expect([perMonth(8, 'day'), perMonth(12, 'week'), perMonth(30, 'month')]).toEqual([243.33, 52.14, 30]);
  });

  it('zählt Vorgenommenes mit, bis es sich in den Zahlungen zeigt', () => {
    const taken = (id: string, extra: Partial<AcceptedIdea>): AcceptedIdea => ({ id, kind: 'Habit', name: id, on: '2026-06-01', perYear: 1200, outcome: 'TooEarly', saved: null, gain: 1200, ...extra });
    const view: IdeasView = { ...ideas(idea('idea:own:abc', 'OwnHabit', 240, 240, { name: 'Kaffee' })), accepted: [
      taken('neu', {}), taken('abo', { kind: 'Subscription', outcome: 'Unchanged', gain: 120 }), taken('gemessen', { outcome: 'Saved', saved: 50 }), taken('alt', { on: '2026-01-05', outcome: 'Unchanged' }), taken('früher', { gain: undefined }),
    ] };
    expect(leversOf(view, '2026-07-01').map((l) => [l.id, l.perMonth, l.planned])).toEqual([['neu', 50, true], ['abo', 10, true], ['idea:own:abc', 10, false]]);
  });

  it('nennt in Vorschlägen Kategorie, Vergleich und was messbar ist', () => {
    const rise = textOf(idea('idea:category:Shopping', 'Rise', 2400, 600, { category: 'Shopping' }));
    expect(rise.fact).toContain('200 € im Monat, davor 150 €');
    expect(textOf(idea('idea:habit:taxi', 'Habit', 240, 240, { name: 'Taxi', count: 3 })).fact).toContain('Etwa 3 Zahlungen im Monat');
    const accepted = { id: 'idea:category:Shopping', kind: 'Rise' as const, name: null, on: '2026-06-01', perYear: 1, outcome: 'Done' as const, saved: null, category: 'Shopping' as const };
    expect(acceptedTitle(accepted)).toBe('Einkaufen');
    expect(outcomeOf({ ...accepted, kind: 'OwnHabit' })).toContain('nicht nachmessbar');
  });
});

describe('Ausgaben und Sparrate', () => {
  async function show<T extends Spending | SavingRate>(component: new (...args: never[]) => T, v: SpendingView | SavingView) {
    const fixture = setup<T>(component as never).create();
    fixture.componentRef.setInput('view', v);
    await fixture.whenStable();
    const click = async (id: string) => { (el(fixture, id) as HTMLElement).click(); await fixture.whenStable(); };
    const type = async (id: string, value: string) => { const f = el(fixture, id) as HTMLInputElement; f.value = value; f.dispatchEvent(new Event('input')); await fixture.whenStable(); };
    return { fixture, click, type };
  }

  it('beginnen mit dem laufenden Monat und nennen Anteile, aber nie die Sparrate oder die Aufteilung noch einmal', async () => {
    const { fixture, click } = await show(Spending, view());
    expect(text(fixture, 'spending-title')).toBe('Juni 2026 (bisher)');
    expect(text(fixture, 'month-left')).toContain('Bleibt voraussichtlich übrig800 € 40 % vom Einkommen');
    expect(el(fixture, 'bar-2026-06')!.getAttribute('aria-label')).toContain('bis Monatsende voraussichtlich 1.200 €');
    await click('bar-2026-04');
    expect(text(fixture, 'month-left')).toContain('Übrig geblieben500 € 25 % vom Einkommen');
    expect(text(fixture, 'spent-Groceries')).toContain('25 %');
    expect([el(fixture, 'saving-rate'), el(fixture, 'shares')]).toEqual([null, null]);
    // Neue Daten lassen die Wahl stehen.
    fixture.componentRef.setInput('view', view());
    await fixture.whenStable();
    expect(text(fixture, 'spending-title')).toBe('April 2026');
    (el(fixture, 'all-months')!.querySelector('button') as HTMLElement).click();
    await fixture.whenStable();
    expect(text(fixture, 'shares-of')).toBe('Anteil am Einkommen, aus 3 vollen Monaten');
    expect(text(fixture, 'year-table')).toContain('Mai 20262.000 €1.700 €15 %Knapp verfehlt');
  });

  it('lassen in der Karte selbst jeden Monat wählen, auch zurück von allen Monaten zusammen', async () => {
    const { fixture, click } = await show(Spending, view());
    const choose = async (id: string) => { (el(fixture, id)!.querySelector('button') as HTMLElement).click(); await fixture.whenStable(); };
    const title = () => text(fixture, 'spending-title');
    expect((el(fixture, 'month-after') as HTMLButtonElement).disabled).toBe(true);
    await click('month-before');
    expect(title()).toBe('Mai 2026');
    await choose('all-months');
    expect(title()).toBe('Alle 5 Monate');
    expect(el(fixture, 'month-before')).toBeNull();
    await choose('one-month');
    expect(title(), 'der Monat von vorhin').toBe('Mai 2026');
    // Noch einmal auf dieselbe Säule getippt bleibt es bei diesem Monat.
    await click('bar-2026-05');
    expect(title()).toBe('Mai 2026');
    await choose('all-months');
    await click('bar-2026-04');
    expect(title()).toBe('April 2026');
    await click('month-after');
    expect(title()).toBe('Mai 2026');
  });

  it('blättern in der Karte auch über die zwölf gezeigten Monate hinaus', async () => {
    const months = Array.from({ length: 15 }, (_, i) => spent(`${2025 + Math.floor((i + 3) / 12)}-${String(((i + 3) % 12) + 1).padStart(2, '0')}`, { Groceries: 100 }));
    const { fixture, click } = await show(Spending, view({ months }));
    for (let i = 0; i < 13; i++) await click('month-before');
    expect(text(fixture, 'spending-title')).toBe('Mai 2025');
    expect(el(fixture, 'bar-2025-05')).not.toBeNull();
    for (let i = 0; i < 13; i++) await click('month-after');
    expect(text(fixture, 'spending-title')).toBe('Juni 2026 (bisher)');
  });

  it('sagen, was im laufenden Monat noch geht', async () => {
    const { fixture } = await show(SavingRate, saving());
    expect([text(fixture, 'saving-value'), text(fixture, 'saving-word')]).toEqual(['40 %', 'Auf Kurs']);
    expect(text(fixture, 'saving-rate')).toContain('Sparrate im Juni 2026');
    expect(text(fixture, 'saving-room')).toContain('800 € kannst du bis Monatsende noch ausgeben und hältst dein Ziel, das sind 40 € am Tag.');
    expect(text(fixture, 'saving-before')).toBe('Bis zum 10. hast du 690 € ausgegeben, im Mai waren es bis dahin 650 €.');
    fixture.componentRef.setInput('view', saving({ now: null }));
    await fixture.whenStable();
    expect([text(fixture, 'saving-rate').includes('Sparrate im Mai 2026'), text(fixture, 'saving-word')]).toEqual([true, 'Knapp verfehlt']);
  });

  it('fragt nach, wenn eine große Zahlung ohne Zuordnung den Monat bestimmt', async () => {
    const v = view();
    const paid = (amount: number) => ({ ...v.payments[0], id: 'x', amount, day: '2026-06-05', merchant: 'Erika Muster', category: 'Unknown' as const });
    const { fixture } = await show(Spending, { ...v, payments: [...v.payments, paid(-600)] });
    expect(text(fixture, 'unclear')).toContain('Was waren die 600 € am 05.06.2026?');
    expect(el(fixture, 'unclear-open')!.getAttribute('href')).toBe('/finanzplan?ansicht=ungeklaert');
    fixture.componentRef.setInput('view', { ...v, payments: [...v.payments, paid(-90)] });
    await fixture.whenStable();
    expect(el(fixture, 'unclear')).toBeNull();
  });

  it('sagt es offen, wenn der Monat schon überzogen ist', async () => {
    const { fixture } = await show(SavingRate, saving({ now: { ...saving().now!, room: -130, end: month('2026-06', 2100) } }));
    expect([text(fixture, 'saving-value'), text(fixture, 'saving-word')]).toEqual(['−5 %', 'Weit unter Plan']);
    expect(text(fixture, 'saving-room')).toContain('130 € mehr als geplant');
  });

  it('nimmt die eigene Gewohnheit als Ziel, sagt das dazu und lässt sich abschalten', async () => {
    const standing = [{ accountId: 'd', name: null, since: '2026-03-01', perMonth: 450, kept: 400, bookedUntil: null, use: null }];
    const { fixture, click } = await show(SavingRate, saving({ percent: null, eur: 400, automatic: true, standing }));
    const sent: unknown[] = [];
    fixture.componentInstance.agreed.subscribe((a) => sent.push(a));
    expect(text(fixture, 'saving-basis')).toContain('dein Ziel 400 € im Monat');
    expect(text(fixture, 'saving-auto')).toContain('an deinen regelmäßigen Überweisungen erkannt');
    await click('saving-edit');
    expect(el(fixture, 'saving-found')).toBeNull();
    await click('saving-clear');
    fixture.componentRef.setInput('view', saving({ percent: null, off: true, limit: null, standing, months: [month('2026-05', 1500, 2000, null)], now: { ...saving().now!, room: null, end: month('2026-06', 1200, 2000, null) } }));
    await fixture.whenStable();
    expect(text(fixture, 'agree-found')).toBe('Wie erkannt: 400 €');
    await click('agree-found');
    expect(sent).toEqual([{ percent: null, eur: null, off: true }, { percent: null, eur: null }]);
  });

  it('fragt ohne Ziel nach einem und nimmt Prozent oder Betrag', async () => {
    const open = saving({ percent: null, limit: null, months: [month('2026-05', 1500, 2000, null)], now: { ...saving().now!, room: null, end: month('2026-06', 1200, 2000, null) } });
    const { fixture, click, type } = await show(SavingRate, open);
    const sent: unknown[] = [];
    fixture.componentInstance.agreed.subscribe((a) => sent.push(a));
    expect(text(fixture, 'saving-agree')).toContain('Zuletzt blieben im Schnitt 25 % übrig');
    expect(el(fixture, 'saving-word')).toBeNull();
    await click('agree-15');
    await click('saving-own');
    await type('saving-input', '95');
    expect((el(fixture, 'saving-save') as HTMLButtonElement).disabled).toBe(true);
    (el(fixture, 'saving-eur')!.querySelector('button') as HTMLButtonElement).click();
    await type('saving-input', '350');
    await click('saving-save');
    expect(sent).toEqual([{ percent: 15, eur: null }, { percent: null, eur: 350 }]);
  });
});
