import { AcceptedIdea, Idea, IdeaKind, IdeasView } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { el, setup, text } from '../../../testing';
import { Dismissal } from '../regular/regular';
import { proofOf } from '../idea-proof/proof-view';
import { Acceptance, Ideas } from './ideas';
import { acceptedTitle, outcomeOf, textOf } from './ideas-view';

const idea = (kind: IdeaKind, amount: number, extra: Partial<Idea> = {}): Idea => ({ id: `idea:${kind}`, kind, name: 'Beispiel', amount, gain: null, year: null, accountId: null, count: null, ...extra });
const accepted = (outcome: AcceptedIdea['outcome'], saved: number | null = null): AcceptedIdea => ({ id: `a:${outcome}`, kind: 'Subscription', name: 'Film', on: '2026-08-20', perYear: 144, outcome, saved });

describe('Vorschläge', () => {
  it('nennt je Art den gemessenen Betrag und verspricht keine fremden Preise', () => {
    expect(textOf(idea('Subscription', 155.88, { gain: 155.88 }))).toMatchObject({ title: 'Brauchst du Beispiel noch?', value: '156 €', unit: 'im Jahr' });
    expect(textOf(idea('Compare', 480)).advice).toContain('kennt die App nicht');
    const fees = idea('TradingFees', 90, { count: 60, accountId: 'x' });
    expect(textOf(fees).fact).toBe('60 Gebühren, im Schnitt 1,50 €.');
    expect([textOf(fees).link, textOf(fees, true).link?.path]).toEqual([null, '/konten/finden']);
    expect(textOf(idea('TaxAllowance', 280, { gain: 263.75, year: 2026 }))).toMatchObject({ value: 'bis 264 €', fact: '2026 wurden 280 € Steuern einbehalten (Beispiel).' });
  });

  it('gibt keinen Rat zu Steuer oder Handel, der eine Fachperson braucht', () => {
    expect(textOf(idea('TaxAllowance', 280, { year: 2026 })).advice).toContain('Steuerberatung');
    for (const kind of ['TradingFees', 'Funding'] as const) expect(textOf(idea(kind, 90, { count: 9 })).advice).not.toMatch(/günstiger als|Kürzer halten|kleiner handeln/);
    // Früher angenommene Vorschläge behalten ihren Namen, auch wenn es die Art nicht mehr gibt.
    expect(acceptedTitle({ ...accepted('Done'), kind: 'LossSale' })).toBe('Verluste mit Gewinnen verrechnen');
  });

  it('sagt ehrlich, was ein angenommener Vorschlag gebracht hat', () => {
    expect(outcomeOf(accepted('Saved', 48))).toBe('48,00 € gespart seit dem 20.08.2026');
    expect(outcomeOf(accepted('TooEarly'))).toBe('Messbar ab dem 18.11.2026');
    expect(outcomeOf(accepted('Unchanged', 0))).toContain('noch nichts gespart');
  });

  it('zeigt drei, klappt den Rest ein und meldet die Entscheidung', async () => {
    const { create } = setup(Ideas);
    const fixture = create();
    const view: IdeasView = { open: [idea('Subscription', 155), idea('TradingFees', 90, { accountId: 'x', count: 9 }), idea('Funding', 40), idea('Compare', 480)], accepted: [accepted('Saved', 48), accepted('TooEarly')], hidden: [idea('BankFees', 24)], refreshing: false };
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('accounts', [{ id: 'x', type: 'Exchange' } as AccountStats]);
    const [taken, gone]: [Acceptance[], Dismissal[]] = [[], []];
    fixture.componentInstance.accepted.subscribe((a) => taken.push(a));
    fixture.componentInstance.dismissed.subscribe((d) => gone.push(d));
    await fixture.whenStable();
    expect(text(fixture, 'ideas-saved')).toContain('48,00 €');
    expect(el(fixture, 'ideas-rest')!.querySelectorAll('.item').length).toBe(1);
    const press = (part: string, id: string) => (el(fixture, part)!.querySelector(`[data-testid="${id}"]`) as HTMLButtonElement).click();
    expect(el(fixture, 'idea:TradingFees')!.querySelector('a')!.getAttribute('href')).toBe('/konten/finden');
    press('idea:Subscription', 'accept');
    press('idea:Funding', 'hide');
    press('ideas-hidden', 'show');
    press('accepted-a:Saved', 'undo');
    expect(taken).toEqual([{ id: 'idea:Subscription', accepted: true }, { id: 'a:Saved', accepted: false }]);
    expect(gone).toEqual([{ id: 'idea:Funding', dismissed: true }, { id: 'idea:BankFees', dismissed: false }]);
    fixture.componentRef.setInput('view', { open: [], accepted: [], hidden: [idea('Compare', 480)], refreshing: false });
    await fixture.whenStable();
    expect(el(fixture, 'ideas-none')).not.toBeNull();
  });

  const rise = idea('Rise', 2280, {
    name: null, gain: 840, category: 'Leisure', proof: {
      months: Array.from({ length: 10 }, (_, m) => ({ month: `2026-${String(m + 2).padStart(2, '0')}-01`, spent: m > 6 ? 190 : 120, marked: m > 6 })), more: 2,
      shops: [{ name: 'Therme Beispiel', now: 80, before: 0, count: 8, payments: [{ day: '2026-11-26', amount: 30 }, { day: '2026-11-12', amount: 50 }] }, { name: 'Kino Muster', now: 60, before: 50, count: 1, payments: [{ day: '2026-10-03', amount: 60 }] }],
    },
  });

  it('nennt bei einem Anstieg Läden, Tage und den Stand davor', () => {
    const p = proofOf(rise)!;
    expect(p.compare.map((c) => [c.label, c.value])).toEqual([['Davor üblich', '120 €'], ['Letzte drei Monate', '190 €']]);
    expect(p.rows.map((r) => [r.name, r.value, r.change, r.more])).toEqual([['Therme Beispiel', '80,00 € im Monat', 'vorher nichts', 6], ['Kino Muster', '60,00 € im Monat', 'vorher 50,00 €', 0]]);
    expect(p.rows[0].payments[0]).toEqual({ day: '26.11.26', amount: '30,00 €' });
    expect(p.rest).toBe('Dazu 2 weitere Läden mit kleineren Beträgen.');
    expect(proofOf(idea('OwnHabit', 240))).toBeNull();
  });

  it('öffnet den Vorschlag aus der Adresse, auch unter „Weitere“, und neue Daten klappen ihn nicht zu', async () => {
    const { create } = setup(Ideas);
    const fixture = create();
    const view: IdeasView = { open: [idea('Subscription', 155), idea('Funding', 40), idea('Compare', 480), rise], accepted: [], hidden: [], refreshing: false };
    fixture.componentRef.setInput('view', view);
    fixture.componentRef.setInput('wanted', 'idea:Rise');
    await fixture.whenStable();
    expect((el(fixture, 'ideas-rest') as HTMLDetailsElement).open).toBe(true);
    expect((el(fixture, 'idea:Rise') as HTMLDetailsElement).open).toBe(true);
    expect(text(fixture, 'idea:Rise')).toContain('Therme Beispiel');
    fixture.componentRef.setInput('view', { ...view, open: [...view.open] });
    await fixture.whenStable();
    expect((el(fixture, 'idea:Rise') as HTMLDetailsElement).open).toBe(true);
  });

  it('rechnet mit Haken in der Vorausschau mit, ohne etwas zu speichern, und nimmt Eigenes an', async () => {
    const { create } = setup(Ideas);
    const fixture = create();
    fixture.componentRef.setInput('view', { open: [rise, idea('OwnHabit', 480, { id: 'idea:own:abc', gain: 480, name: 'Kaffee' })], accepted: [], hidden: [], refreshing: false });
    fixture.componentRef.setInput('counting', true);
    fixture.componentRef.setInput('habits', true);
    await fixture.whenStable();
    expect(text(fixture, 'ideas-sum')).toContain('90 €');
    const [added, removed, taken]: unknown[][] = [[], [], []];
    fixture.componentInstance.added.subscribe((h) => added.push(h));
    fixture.componentInstance.removed.subscribe((h) => removed.push(h));
    fixture.componentInstance.accepted.subscribe((h) => taken.push(h));
    el(fixture, 'lever-idea:own:abc')!.querySelector('input')!.click();
    await fixture.whenStable();
    expect([fixture.componentInstance.off(), text(fixture, 'ideas-sum'), taken]).toEqual([['idea:own:abc'], expect.stringContaining('70 €'), []]);
    el(fixture, 'habit-remove')!.click();
    el(fixture, 'habit-add')!.click();
    await fixture.whenStable();
    for (const [id, value] of [['habit-name', 'Zigaretten'], ['habit-amount', '12']]) { const f = el(fixture, id) as HTMLInputElement; f.value = value; f.dispatchEvent(new Event('input')); }
    await fixture.whenStable();
    el(fixture, 'habit-save')!.click();
    expect([added, removed]).toEqual([[{ name: 'Zigaretten', perMonth: 52.14 }], ['abc']]);
  });
});
