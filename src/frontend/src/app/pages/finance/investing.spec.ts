import { AllocationView, InvestingView, MixRecord } from '../../core/api/finance-api';
import { el, setup, text } from '../../testing';
import { Investing } from './investing/investing';
import { conductTexts, formText, limitText, marketRow, monthsNote, pastText } from './investing/investing-view';
import { RiskProfile } from './risk-profile/risk-profile';

const mix = (extra: Partial<MixRecord> = {}): MixRecord => ({ level: 'Balanced', weights: { stocks: 0.4, bonds: 0.35, cash: 0.15, gold: 0.1 }, growth: 0.05, swing: 0.06, fall: 0.18, losses: [0.21, 0.08, 0, 0], oneOff: { better: 0.72, worstNow: -0.13, worstSplit: -0.06 }, ...extra });
const plan = (extra: Partial<AllocationView> = {}): AllocationView => ({
  base: 20000, rows: [{ kind: 'Cash', value: 0, share: 0, target: 0.15, once: 0, perMonth: 50 }, { kind: 'Stocks', value: 20000, share: 1, target: 0.4, once: 0, perMonth: 0 }, { kind: 'Bonds', value: 0, share: 0, target: 0.35, once: 0, perMonth: 250 }],
  simple: false, repay: 0, forGoals: 0, once: 0, perMonth: 300, from: '2026-01-01', off: 'Stocks', months: 34, ...extra,
});
const investing = (extra: Partial<InvestingView> = {}): InvestingView => ({
  profile: { answers: { horizon: 'Long', reaction: 'Wait', bearable: 'Fifth', experience: 'Years', income: 'Safe' }, suggested: 'Balanced', limits: ['Bearable'], own: null, level: 'Balanced' },
  crypto: null, conduct: null, mixes: { from: '2000-07-01', to: '2026-11-01', months: 316, mixes: [mix()] }, plan: plan(), goals: [], markets: [], ...extra,
});
const none = { answers: null, suggested: null, limits: [], own: null, level: null };

describe('Wie lege ich an?', () => {
  it('sagt, was die Stufe begrenzt und was sie früher bedeutete', () => {
    expect(limitText(['Horizon', 'Bearable'])).toBe('Entscheidend war: wann du das Geld brauchst und welchen Rückschlag du aushältst.');
    expect(limitText([])).toBeNull();
    expect(pastText(mix())).toBe('Früher kamen im Schnitt 5,0 % im Jahr dazu. In der schlimmsten Zeit wurden aus 10.000 € vorübergehend 8.200 €. Nach fünf Jahren stand nie weniger da als am Anfang.');
    expect(pastText(mix({ losses: [0.2, 0.2, 0.06, 0] }))).toContain('in 6 % der Fälle');
    expect(pastText(mix({ fall: 0, growth: 0.015 }))).toContain('ohne Rückschlag');
  });

  it('spricht Widersprüche an, ohne zu tadeln', () => {
    expect(conductTexts(null)).toEqual([]);
    expect(conductTexts({ futuresMonths: 0, dipMonths: 3, bought: 300, sold: 900, contradicts: true })[0]).toMatchObject({ warn: true });
    expect(conductTexts({ futuresMonths: 0, dipMonths: 3, bought: 900, sold: 0, contradicts: false })[0].text).toContain('Du bleibst also ruhig');
    expect(conductTexts({ futuresMonths: 1, dipMonths: 0, bought: 0, sold: 0, contradicts: false })[0].text).toContain('In einem der letzten zwölf Monate');
  });

  it('nennt den Weg ans Ziel ohne Verkauf', () => {
    expect(monthsNote(investing())).toBe('Aktien: 100 % statt 40 %. Allein über neue Beträge bist du in etwa 2 Jahren und 10 Monaten am Ziel, ohne etwas zu verkaufen.');
    expect(monthsNote(investing({ plan: plan({ months: null }) }))).toContain('sehr lange');
    expect(monthsNote(investing({ plan: plan({ off: null }) }))).toBeNull();
  });

  it('ordnet Ziele und Märkte ein', () => {
    const goal = { id: 'a', name: 'Reise', by: '2027-12-01', months: 12, level: 'Savings' as const };
    expect(formText(goal)).toContain('noch 1 Jahr: auf Tagesgeld');
    expect(formText({ ...goal, months: 130, level: null })).toContain('sobald du eine Stufe hast');
    const m = { kind: 'Stocks' as const, mood: 'Far' as const, toAverage: 0.33, fromHigh: 0, year: { low: -0.13, high: 0.27, up: 0.72 }, rate: null };
    expect(marketRow(m)).toMatchObject({ word: 'Weit gelaufen', text: '33 % über dem Schnitt der letzten vier Jahre, nahe am Höchststand. In einem Jahr in acht von zehn Fällen zwischen −13 % und +27 %.' });
    expect(marketRow({ ...m, year: null }).text).toContain('nicht verlässlich genug');
    expect(marketRow({ ...m, kind: 'Bonds', mood: null, rate: 3.3 }).word).toBe('3,3 %');
  });

  it('fragt erst alles und meldet dann die Antworten', async () => {
    const fixture = setup(RiskProfile).create();
    fixture.componentRef.setInput('view', investing({ profile: none }));
    await fixture.whenStable();
    expect(el(fixture, 'risk-level')).toBeNull();
    const save = el(fixture, 'risk-save') as HTMLButtonElement;
    expect(save.disabled).toBe(true);
    let sent: unknown;
    fixture.componentInstance.answered.subscribe((a) => (sent = a));
    for (const q of ['horizon', 'reaction', 'bearable', 'experience', 'income']) el(fixture, 'risk-' + q)!.querySelector('button')!.click();
    await fixture.whenStable();
    save.click();
    expect(sent).toEqual({ horizon: 'Short', reaction: 'SellAll', bearable: 'Nothing', experience: 'Nothing', income: 'Shaky' });
  });

  it('behält angefangene Antworten, wenn neue Daten kommen', async () => {
    const fixture = setup(RiskProfile).create();
    fixture.componentRef.setInput('view', investing({ profile: none }));
    await fixture.whenStable();
    el(fixture, 'risk-horizon')!.querySelectorAll('button')[2].click();
    fixture.componentRef.setInput('view', investing({ profile: { ...none } }));
    await fixture.whenStable();
    expect(el(fixture, 'risk-horizon')!.querySelectorAll('button')[2].getAttribute('aria-pressed')).toBe('true');
  });

  it('nimmt die eigene Stufe zurück, wenn die vorgeschlagene gewählt wird', async () => {
    const fixture = setup(RiskProfile).create();
    fixture.componentRef.setInput('view', investing({ profile: { ...investing().profile, own: 'Cautious', level: 'Cautious' } }));
    await fixture.whenStable();
    expect(text(fixture, 'risk-why')).toContain('ergäbe sich „Ausgewogen“');
    const sent: unknown[] = [];
    fixture.componentInstance.chosen.subscribe((l) => sent.push(l));
    el(fixture, 'level-Balanced')!.click();
    el(fixture, 'level-Bold')!.click();
    expect(sent).toEqual([null, 'Bold']);
  });

  it('zeigt Beträge je Klasse, und ohne Stufe nur die Märkte', async () => {
    const fixture = setup(Investing).create();
    fixture.componentRef.setInput('view', investing({ plan: plan({ repay: 1000, once: 1200, rows: [...plan().rows.slice(0, 2), { ...plan().rows[2], once: 1200 }] }) }));
    await fixture.whenStable();
    expect(text(fixture, 'invest-monthly')).toBe('300 € im Monat zum Anlegen');
    expect(text(fixture, 'alloc-Bonds')).toContain('250 € im Monat');
    expect(text(fixture, 'alloc-Stocks')).toContain('nichts dazu');
    expect(text(fixture, 'invest-once')).toContain('2.200 € liegen über deiner Reserve');
    expect(text(fixture, 'invest-split')).toContain('zwölf Raten von je 100 €');
    fixture.componentRef.setInput('view', investing({ plan: null }));
    await fixture.whenStable();
    expect(el(fixture, 'invest-open')).not.toBeNull();
    expect(text(fixture, 'alloc-Stocks')).toContain('40 %');
    fixture.componentRef.setInput('view', investing({ profile: none, plan: null, markets: [{ kind: 'Crypto', mood: 'Usual', toAverage: 0, fromHigh: 0, year: null, rate: null }, { kind: 'Gold', mood: 'Usual', toAverage: 0, fromHigh: 0, year: null, rate: null }] }));
    await fixture.whenStable();
    expect(el(fixture, 'allocation')).toBeNull();
    // Wer kein Krypto hat und keins will, sieht Bitcoin hier nicht.
    expect([el(fixture, 'market-Gold') !== null, el(fixture, 'market-Crypto')]).toEqual([true, null]);
  });
});
