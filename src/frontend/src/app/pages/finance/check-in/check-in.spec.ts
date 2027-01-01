import { ReviewPoint, ReviewSlot, WorthChange } from '../../../core/api/finance-api';
import { el, setup, text } from '../../../testing';
import { hintText } from '../hints/hint-view';
import { CheckIn, ReviewDone } from './check-in';
import { pointOf, slotOf, worthOf } from './check-in-view';

const point = (topic: ReviewPoint['topic'], ok: boolean | null, extra: Partial<ReviewPoint> = {}): ReviewPoint => ({ topic, ok, value: null, target: null, name: null, ...extra });
const slot = (span: ReviewSlot['span'], extra: Partial<ReviewSlot> = {}): ReviewSlot => ({ span, last: null, next: null, due: true, points: [], worth: null, ...extra });
const worth = (extra: Partial<WorthChange> = {}): WorthChange => ({ since: '2026-01-10', before: 20000, now: 25000, saved: 3500, new: [], ...extra });

describe('Prüftermine in Worten', () => {
  it('nennt je Punkt das Ergebnis und fragt, was die App nicht wissen kann', () => {
    expect(pointOf(point('Saved', false, { value: 300, target: 600, name: '2026-11-01' }))).toMatchObject({ text: 'Im November 2026 blieben 300 € übrig, vorgenommen waren 600 €.', word: 'Ansehen', view: 'monat' });
    expect(pointOf(point('Saved', false, { value: -80, name: '2026-11-01' })).text).toBe('Im November 2026 fehlten 80 €.');
    expect(pointOf(point('Goals', false, { value: 1, target: 2, name: 'Auto' })).text).toBe('„Auto“ wird so nicht rechtzeitig fertig; 1 von 2 Zielen sind im Plan.');
    expect(pointOf(point('Raised', false, { value: 156, target: 2, name: 'Strom' })).text).toBe('2 Verträge sind teurer geworden, zusammen 156 € im Jahr; am meisten Strom.');
    expect(pointOf(point('Raised', false, { value: 36, target: 1, name: 'Film' })).text).toBe('Film ist teurer geworden, zusammen 36 € im Jahr.');
    expect(pointOf(point('Covers', null, { value: 240 }))).toMatchObject({ word: 'Deine Frage', tone: '', view: 'absichern' });
    expect([pointOf(point('Covers', null, { value: 240 })).text.startsWith('Beiträge in zwölf Monaten: 240 €. '), pointOf(point('Covers', null)).text.startsWith('Hat sich etwas geändert')]).toEqual([true, true]);
  });

  it('spricht nie von einem Versäumnis', () => {
    expect(slotOf(slot('Month')).state).toBe('Noch nicht angesehen');
    expect(slotOf(slot('Month', { last: '2026-12-03', next: '2027-01-01', due: false }))).toMatchObject({ state: 'Wieder ab 01.01.2027', last: 'Zuletzt am 03.12.2026' });
    expect(slotOf(slot('Month', { last: '2026-10-03', next: '2026-11-01' })).state).toBe('Jetzt dran');
  });

  it('trennt Gespartes von Kursen und nennt neu Erfasstes', () => {
    expect(worthOf(worth(), 'Year')).toMatchObject({ change: 5000, widths: [80, 100], caution: null, text: 'Seit dem 10.01.2026. Selbst gespart hast du 3.500 €, der Rest (+1.500 €) kommt von Kursen und allem Übrigen.' });
    expect(worthOf(worth({ saved: null, new: ['Cash'] }), 'Quarter')).toMatchObject({ title: 'In drei Monaten', text: 'Seit dem 10.01.2026.', caution: 'Damals noch nicht erfasst: Geld. Dieser Teil ist kein echter Zuwachs.' });
    expect(worthOf(worth({ before: -4000 }), 'Year').widths).toBeNull();
  });

  it('kennt die neuen Hinweise', () => {
    const say = (kind: 'IncomeLow' | 'Slipping' | 'ReviewDue') => hintText({ id: 'x', kind, name: null, amount: 400, day: '2026-11-01', likely: false, idea: null });
    expect(say('IncomeLow')).toMatchObject({ title: 'Im November 2026 kam deutlich weniger herein', view: 'ausgaben' });
    expect(say('Slipping').text).toContain('400 €');
    expect(say('ReviewDue').view).toBe('kontrolle');
  });
});

describe('Bleibe ich dran?', () => {
  it('öffnet das Fällige nur, wenn ein Hinweis dorthin führt, merkt sich eigenes Auf- und Zuklappen und meldet Erledigtes', async () => {
    const fixture = setup(CheckIn).create();
    const done: ReviewDone[] = [];
    fixture.componentInstance.finished.subscribe((d) => done.push(d));
    const open = (id: string) => (el(fixture, id) as HTMLDetailsElement).open;
    const reviews = [slot('Month', { points: [point('Reserve', true, { value: 4, target: 3 })] }), slot('Quarter'), slot('Year', { worth: worth() })];
    fixture.componentRef.setInput('reviews', reviews);
    await fixture.whenStable();
    expect([open('review-Month'), open('review-Quarter')]).toEqual([false, false]);
    fixture.componentRef.setInput('wanted', true);
    await fixture.whenStable();
    expect([open('review-Month'), open('review-Quarter')]).toEqual([true, false]);
    expect(text(fixture, 'worth')).toContain('+5.000 €');
    (el(fixture, 'review-Quarter') as HTMLElement).querySelector('summary')!.click();
    fixture.componentRef.setInput('reviews', [...reviews]);
    await fixture.whenStable();
    expect([open('review-Month'), open('review-Quarter')]).toEqual([true, true]);
    (el(fixture, 'done-Month') as HTMLElement).click();
    fixture.componentRef.setInput('reviews', [slot('Month', { due: false, last: '2026-12-29', next: '2027-01-01' }), slot('Quarter'), slot('Year')]);
    await fixture.whenStable();
    expect([open('review-Month'), open('review-Quarter')]).toEqual([false, true]);
    expect(el(fixture, 'worth')).toBeNull();
    (el(fixture, 'undo-Month') as HTMLElement).click();
    expect(done).toEqual([{ span: 'Month', done: true }, { span: 'Month', done: false }]);
  });
});
