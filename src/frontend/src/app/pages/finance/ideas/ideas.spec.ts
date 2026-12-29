import { AcceptedIdea, Idea, IdeaKind, IdeasView } from '../../../core/api/finance-api';
import { AccountStats } from '../../../core/api/models';
import { el, setup, text } from '../../../testing';
import { Dismissal } from '../regular/regular';
import { Acceptance, Ideas } from './ideas';
import { outcomeOf, textOf } from './ideas-view';

const idea = (kind: IdeaKind, amount: number, extra: Partial<Idea> = {}): Idea => ({ id: `idea:${kind}`, kind, name: 'Beispiel', amount, gain: null, part: null, year: null, accountId: null, count: null, uncertain: false, ...extra });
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

  it('nennt Hinweise zur Steuer nie eine Empfehlung und sagt, wenn der Betrag vorläufig ist', () => {
    for (const kind of ['LossSale', 'FreeLimit'] as const) {
      const t = textOf(idea(kind, 1500, { part: 500, year: 2026, uncertain: true }));
      expect(t.advice).toContain('keine Empfehlung zu verkaufen');
      expect([t.value, !!t.caution]).toEqual(['bis 500 €', true]);
      expect(textOf(idea(kind, 1500, { part: 500 })).caution).toBeNull();
    }
    const limit = textOf(idea('FreeLimit', 799.99, { part: 799.99, year: 2026 }));
    expect([limit.value, limit.fact.includes('799 € Gewinn')]).toEqual(['bis 799 €', true]);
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
});
