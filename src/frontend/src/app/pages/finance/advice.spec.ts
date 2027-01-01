import { AdviceView, BalanceView, Check, Cover, OpenDebt, ProtectionView } from '../../core/api/finance-api';
import { el, setup, text } from '../../testing';
import { BalanceSheet } from './balance/balance-sheet';
import { Checkup } from './checkup/checkup';
import { rowOf, rowsOf, textOf } from './checkup/checkup-view';
import { Protection } from './protection/protection';
import { coverRow, payoff, spanText } from './protection/protection-view';

const check = (topic: Check['topic'], state: Check['state'], reason: Check['reason'], extra: Partial<Check> = {}): Check => ({ topic, state, reason, value: null, target: null, name: null, readyFrom: null, ...extra });
const cover = (extra: Partial<Cover> = {}): Cover => ({ kind: 'Liability', state: 'Unknown', stated: false, seen: null, perYear: null, ...extra });
const debt = (name: string, remaining: number, rate: number, payment: number): OpenDebt => ({ name, remaining, rate, payment });

describe('Fahrplan', () => {
  it('sagt je Grund in einem Satz, woran es liegt', () => {
    expect(textOf(check('Safety', 'Urgent', 'DearDebt', { value: 11.9, target: 4000, name: 'Ratenkredit' }))).toBe('„Ratenkredit“ kostet 11,9 % Zinsen, 4.000 € sind offen. Jeder zusätzlich getilgte Euro spart dir diese Zinsen.');
    expect(textOf(check('Safety', 'Watch', 'ReserveShort', { value: 1.5, target: 3 }))).toBe('Deine Reserve reicht 1,5 Monate, dein Ziel sind 3 Monate.');
    expect(textOf(check('Surplus', 'Watch', 'BelowAgreement', { value: 0.12, target: 0.3 }))).toContain('12 % deines Einkommens, dein Sparziel sind 30 %');
    expect(textOf(check('Surplus', 'Watch', 'FromSavings', { value: 150, target: 400 }))).toBe('Du legst regelmäßig 400 € im Monat zurück, übrig bleiben im Schnitt aber nur 150 €. Der Rest kommt aus Geld, das schon da war.');
    expect(textOf(check('Surplus', 'Open', 'NotKnown', { readyFrom: '2027-02-01' }))).toContain('ab Februar 2027');
    expect(textOf(check('Goals', 'Watch', 'GoalLate', { name: 'Reise' }))).toBe('„Reise“ ist bis zum Termin so nicht zu schaffen.');
  });

  it('stellt den wichtigsten Schritt nach vorn und alle Fragen dahinter', async () => {
    const view: AdviceView['checkup'] = { checks: [check('Standing', 'Good', 'Fine', { value: 9000 }), check('Goals', 'Open', 'NoGoals'), check('Safety', 'Urgent', 'NoCushion')], next: ['Safety', 'Goals'] };
    expect(rowsOf(view)).toMatchObject({ good: 1, next: [{ topic: 'Safety', view: 'reihenfolge' }, { topic: 'Goals', view: 'ziele' }] });
    expect(rowOf(check('Safety', 'Urgent', 'DearDebt', { name: 'Ratenkredit' }))).toMatchObject({ question: 'Was kosten meine Schulden?', view: 'absichern' });
    const fixture = setup(Checkup).create();
    fixture.componentRef.setInput('view', view);
    await fixture.whenStable();
    expect(text(fixture, 'checkup-next')).toContain('Reicht meine Reserve?');
    expect(text(fixture, 'checkup-count')).toContain('1 von 3 in Ordnung');
    expect(text(fixture, 'check-Standing')).toContain('9.000 €');
    // Der Stand ist ein Wort. „Ansehen“ steht nur auf dem Knopf, sonst hieße beides gleich.
    expect(text(fixture, 'check-Standing')).toContain('In Ordnung');
    expect(rowOf(check('Surplus', 'Watch', 'LowRate')).word).toBe('Ausbaufähig');
    fixture.componentRef.setInput('view', { checks: [view.checks[0]], next: [] });
    await fixture.whenStable();
    expect(el(fixture, 'checkup-done')).not.toBeNull();
  });
});

describe('Vermögensbilanz', () => {
  const view: BalanceView = { cash: 5000, invested: 15000, tied: 0, debts: 40000, net: -20000, kinds: [{ kind: 'Cash', value: 5000 }, { kind: 'Crypto', value: 15000 }], unpriced: ['Beispiel AG'] };
  it('zeigt Besitz und Schulden im selben Maßstab und verschweigt nichts', async () => {
    const fixture = setup(BalanceSheet).create();
    fixture.componentRef.setInput('view', view);
    await fixture.whenStable();
    expect(text(fixture, 'balance-net')).toBe('−20.000 €');
    expect(el(fixture, 'balance-tied')).toBeNull();
    expect((fixture.nativeElement as HTMLElement).querySelector<HTMLElement>('.bar .owed')!.style.width).toBe('100%');
    expect(text(fixture, 'balance-kinds')).toContain('75 %');
    expect(text(fixture, 'balance-unpriced')).toContain('Beispiel AG');
  });
});

describe('Versicherungen und Schulden', () => {
  it('unterscheidet gefunden, angegeben, nicht vorhanden und unbekannt, ohne ein Urteil', () => {
    expect(coverRow(cover({ state: 'Has', seen: '2026-03-01', perYear: 60 })).note).toBe('In deinen Umsätzen gefunden: 60 € in zwölf Monaten, zuletzt März 2026');
    expect(coverRow(cover({ state: 'Has', stated: true })).note).toBe('Von dir angegeben');
    // Welche Versicherung jemand braucht, sagt die App nicht; darum steht hier nie eine Warnung.
    expect(coverRow(cover({ state: 'Missing', stated: true })).tone).toBe('');
    expect(coverRow(cover()).note).toBeNull();
  });

  it('tilgt mit dem Extra zuerst den teuersten Kredit', () => {
    const debts = [debt('Auto', 1000, 6, 100), debt('Dispo', 1000, 12, 100)];
    const [plain, faster] = [payoff(debts, 0)!, payoff(debts, 100)!];
    expect([plain.months, faster.months]).toEqual([11, 8]);
    expect(plain.interest).toBeGreaterThan(80);
    expect(faster.interest).toBeLessThan(plain.interest);
    // Eine Nachrechnung von Hand: 1.000 € zu 12 % mit 500 € im Monat kosten 10 + 5,10 + 0,15 €.
    expect(payoff([debt('x', 1000, 12, 500)], 0)).toMatchObject({ months: 3, interest: expect.closeTo(15.25, 2) });
    expect(payoff([debt('x', 100000, 12, 500)], 0)).toBeNull();
    expect([spanText(1), spanText(12), spanText(26), spanText(30, true), spanText(13, true)]).toEqual(['1 Monat', '1 Jahr', '2 Jahre und 2 Monate', '2 Jahren und 6 Monaten', '1 Jahr und 1 Monat']);
  });

  it('nimmt eine Angabe an und wieder zurück und rechnet das Tilgen vor', async () => {
    const fixture = setup(Protection).create();
    const view: ProtectionView = { covers: [cover({ state: 'Has', stated: true })], small: [{ name: 'Handyschutz', perYear: 48 }], perYear: 48, debts: [debt('Ratenkredit', 5000, 9, 150)] };
    const answers: unknown[] = [];
    fixture.componentInstance.answered.subscribe((a) => answers.push(a));
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('free', 400);
    await fixture.whenStable();
    // Noch einmal auf die eigene Angabe: Sie gilt nicht mehr.
    el(fixture, 'cover-yes')!.click();
    expect(answers).toEqual([{ kind: 'Liability', has: null }]);
    expect((el(fixture, 'debt-extra') as HTMLInputElement).value).toBe('200');
    expect(text(fixture, 'debt-result')).toMatch(/weniger Zinsen, und du bist .* früher schuldenfrei/);
  });
});
