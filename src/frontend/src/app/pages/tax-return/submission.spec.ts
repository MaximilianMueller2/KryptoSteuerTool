import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { ComponentFixture } from '@angular/core/testing';
import { BehaviorSubject } from 'rxjs';
import { el, setup, text } from '../../testing';
import { ProfileDetail, Receipt, ReturnInputs, TaxReturnView } from '../../core/api/models';
import { CHAPTERS, Situation, answerOf, isOpen, shortAnswer, stepsFor, withoutReceipt } from './questions';
import { ElsterLines, Transfer } from './return-page/elster-lines/elster-lines';
import { IdentityCheck } from './return-page/identity-check/identity-check';
import { ReceiptBox } from './return-page/receipt-box/receipt-box';
import { ReturnHandover } from './return-page/return-handover/return-handover';
import { TaxNotice } from './return-page/tax-notice/tax-notice';
import { ReturnPage } from './return-page/return-page';
import { ProfilesPage } from './profiles-page/profiles-page';

const view = (over: Partial<TaxReturnView> = {}): TaxReturnView => ({
  id: 'r1', profileId: 'p1', profileName: 'Alex Muster', year: 2025, areas: [{ area: 'Expenses', selected: true, hasData: false, summary: '' }], inputs: {}, checks: [], estimate: null, estimateNote: '',
  benefits: [], ideas: [], forms: [], linesVerified: true, wages: { months: [], missing: [], values: {}, unrecognised: [], source: null, parallelJobs: false, notes: [], documents: [] },
  deadline: { mandatory: '2026-07-31', voluntary: '2029-12-31', likelyMandatory: true, mandatoryPassed: false, reason: 'Grund.' }, filingId: null, submittedAtUtc: null, updatedAtUtc: '2026-01-01T00:00:00Z', ...over,
});
const person: ProfileDetail = { id: 'p1', kind: 'Person', data: { firstName: 'Alex', lastName: 'Muster', street: 'Musterweg', houseNumber: '1', postalCode: '12345', city: 'Musterstadt', taxId: '86095742719' }, accountIds: [] } as unknown as ProfileDetail;
const receipt = (question: string, id = question): Receipt => ({ id, question, fileName: `${id}.pdf`, uploadedAtUtc: '2026-01-01T00:00:00Z' });
/** Legt eine Komponente mit ihren Eingaben an. */
const made = <T>(create: () => ComponentFixture<T>, values: Record<string, unknown>): ComponentFixture<T> => {
  const fixture = create();
  Object.entries(values).forEach(([k, v]) => fixture.componentRef.setInput(k, v));
  return fixture;
};
const situation = (inputs: ReturnInputs): Situation => ({ view: view(), inputs, areas: new Set(['Employment', 'Expenses']), profile: {} });
const question = (id: string) => CHAPTERS.flatMap((c) => c.questions).find((q) => q.id === id)!;

describe('Übernahme aus dem Vorjahr', () => {
  it('bleibt offen, bis jemand sie bestätigt', () => {
    const c = situation({ children: [{ name: 'Mia', birthDate: '2016-01-01', otherParent: 'Spouse' }], answers: { children: 'carried' } });
    expect(answerOf(question('children'), c)).toBe('carried');
    expect(isOpen(question('children'), c)).toBe(true);
    expect(shortAnswer(question('children'), c)).toContain('Vorjahr');
  });
});

describe('Belege', () => {
  it('nennt nur Ausgaben mit Betrag und ohne Beleg', () => {
    const c = situation({ donations: 50, craftsmenLabour: 200, commuteKilometres: 10, commuteDays: 100, answers: { medical: 'later' } });
    const open = (r: Receipt[]) => withoutReceipt(stepsFor(c, new Set()), c, r).map((q) => q.id);
    expect(open([])).toEqual(['craftsmen', 'donations']);
    expect(open([receipt('donations')])).toEqual(['craftsmen']);
  });

  it('lädt zu einer Frage hoch, meldet Abgelehntes und zeigt nur eigene Belege', async () => {
    const { http, create } = setup(ReceiptBox);
    const fixture = made(create, { returnId: 'r1', question: 'donations', label: 'Spenden', receipts: [receipt('medical')] });
    await fixture.whenStable();
    expect(el(fixture, 'receipts')).toBeNull();
    const got: Receipt[][] = [];
    fixture.componentInstance.updated.subscribe((r) => got.push(r));
    const box = el(fixture, 'receipt-files') as HTMLInputElement;
    Object.defineProperty(box, 'files', { value: [new File(['x'], 'a.pdf')], configurable: true });
    Object.defineProperty(box, 'value', { value: '', writable: true });
    box.dispatchEvent(new Event('change'));
    const request = http.expectOne('/api/tax-returns/r1/receipts');
    expect((request.request.body as FormData).get('question')).toBe('donations');
    request.flush({ receipts: [receipt('medical'), receipt('donations')], rejected: ['„b.txt“ ist weder PDF noch Foto.'] });
    await fixture.whenStable();
    expect(got[0].length).toBe(2);
    expect(text(fixture, 'receipt-error')).toContain('b.txt');
  });
});

describe('Abgabe', () => {
  it('zeigt die eigenen Daten gekürzt und nennt, was fehlt', async () => {
    const { create } = setup(IdentityCheck);
    const fixture = made(create, { person });
    await fixture.whenStable();
    const shown = text(fixture, 'identity');
    expect(shown).toContain('Musterweg 1, 12345 Musterstadt');
    expect(shown).toContain('•••• 719');
    expect(shown).not.toContain('86095742719');
    expect(shown).toContain('fehlt noch');
  });

  it('öffnet das nächste offene Formular und meldet Übertragenes', async () => {
    const line = { line: '4', label: 'Bruttolohn', value: '1', copy: '1', hint: null };
    const form = (name: string, over = {}) => ({ name, title: name, lines: [line], note: null, ...over });
    const { create } = setup(ElsterLines);
    const fixture = made(create, { forms: [form('Hauptvordruck', { done: true }), form('Anlage N', { changed: true }), form('Anlage SO')] });
    await fixture.whenStable();
    expect((el(fixture, 'form-Hauptvordruck') as HTMLDetailsElement).open).toBe(false);
    expect((el(fixture, 'form-Anlage N') as HTMLDetailsElement).open).toBe(true);
    expect(text(fixture, 'transferred')).toContain('1 von 3');
    expect(text(fixture, 'changed-note')).toContain('vergleiche');
    const got: Transfer[] = [];
    fixture.componentInstance.transferred.subscribe((t) => got.push(t));
    el(fixture, 'transferred-Anlage N')!.click();
    el(fixture, 'undo-Hauptvordruck')!.click();
    expect(got).toEqual([{ form: 'Anlage N', done: true }, { form: 'Hauptvordruck', done: false }]);
  });

  it('zeigt nach der Abgabe Stand und Bescheid statt Frist und Datenprüfung', async () => {
    const { create } = setup(ReturnHandover);
    const fixture = made(create, { view: view(), person, unproven: [{ id: 'donations', short: 'Spenden' }] });
    await fixture.whenStable();
    expect(el(fixture, 'identity')).not.toBeNull();
    expect(text(fixture, 'unproven')).toContain('Spenden');
    expect(el(fixture, 'phases')).toBeNull();
    fixture.componentRef.setInput('view', view({ submittedAtUtc: '2026-05-01T10:00:00Z', changedSinceSubmission: true }));
    await fixture.whenStable();
    expect(el(fixture, 'deadline')).toBeNull();
    expect(el(fixture, 'reset')).toBeNull();
    expect(text(fixture, 'phases')).toContain('01.05.2026');
    expect(el(fixture, 'changed-since')).not.toBeNull();
    expect(el(fixture, 'notice-start')).not.toBeNull();
  });
});

describe('Steuerbescheid', () => {
  it('nimmt eine Nachzahlung als Betrag ohne Vorzeichen und zeigt den Unterschied', async () => {
    const { http, create } = setup(TaxNotice);
    const fixture = made(create, { view: view({ submittedAtUtc: '2026-05-01T10:00:00Z' }), receipts: [] });
    await fixture.whenStable();
    el(fixture, 'notice-start')!.click();
    await fixture.whenStable();
    expect((el(fixture, 'notice-save') as HTMLButtonElement).disabled).toBe(true);
    const amount = el(fixture, 'notice-result') as HTMLInputElement;
    amount.value = '90,50';
    amount.dispatchEvent(new Event('change'));
    el(fixture, 'result-pays')!.click();
    // Neu gerechnet, während jemand abschreibt: Der Entwurf bleibt.
    fixture.componentRef.setInput('view', view({ submittedAtUtc: '2026-05-01T10:00:00Z', updatedAtUtc: '2026-05-02T00:00:00Z' }));
    await fixture.whenStable();
    el(fixture, 'notice-save')!.click();
    const request = http.expectOne('/api/tax-returns/r1/notice');
    expect(request.request.body).toEqual({ result: -90.5 });

    fixture.componentInstance.updated.subscribe((v) => fixture.componentRef.setInput('view', v));
    request.flush(view({ notice: { notice: { result: -90.5 }, rows: [{ label: 'Nachzahlung', own: -100, notice: -90.5, difference: 9.5 }], matches: false, objection: { received: '2026-06-08', until: '2026-07-08', passed: false } } }));
    await fixture.whenStable();
    expect(text(fixture, 'notice-rows')).toContain('+9,50 €');
    expect(text(fixture, 'objection')).toContain('08.07.2026');
    expect(text(fixture, 'notice-verdict')).toContain('weicht');
  });
});

describe('Jahre im Überblick', () => {
  it('rechnet nur offene Jahre nach und nimmt bei abgegebenen den Bescheid', async () => {
    const { http, create } = setup(ProfilesPage);
    const fixture = create();
    const item = (id: string, year: number, over = {}) => ({ id, year, updatedAtUtc: '2026-01-01T00:00:00Z', submittedAtUtc: null, progress: null, ...over });
    http.expectOne('/api/tax-profiles').flush({
      profiles: [{ id: 'p1', kind: 'Person', displayName: 'Alex Muster', readable: true, maskedTaxId: null, maskedTaxNumber: null, taxOffice: null, legalForm: null, missing: [], accounts: [],
        returns: [item('r3', 2026), item('r2', 2025, { progress: 60 }), item('r1', 2024, { submittedAtUtc: '2025-06-01T00:00:00Z', refund: -120, assessed: true, joint: true })] }],
      unassignedAccounts: [], years: [2026, 2025, 2024],
    });
    http.expectOne('/api/tax-returns/r2').flush(view({ estimate: { refund: 512.4, persons: 1 } as unknown as TaxReturnView['estimate'] }));
    http.expectNone('/api/tax-returns/r3');
    http.expectNone('/api/tax-returns/r1');
    await fixture.whenStable();
    expect(text(fixture, 'outcome-2025')).toContain('Voraussichtliche Erstattung512 €');
    expect(text(fixture, 'outcome-2024')).toContain('Nachzahlung laut Bescheid, gemeinsam120 €');
    expect(el(fixture, 'outcome-2026')).toBeNull();
  });
});

describe('Von vorn anfangen', () => {
  it('fragt nach und lädt danach die leeren Fragen', async () => {
    const params = new BehaviorSubject(convertToParamMap({ id: 'r1' }));
    const { http, create } = setup(ReturnPage, [{ provide: ActivatedRoute, useValue: { paramMap: params, snapshot: { paramMap: params.value, queryParamMap: convertToParamMap({}) } } }]);
    const fixture = create();
    http.expectOne('/api/tax-returns/r1/receipts').flush([]);
    http.expectOne('/api/tax-returns/r1').flush(view({ inputs: { donations: 50 } }));
    http.expectOne('/api/tax-profiles/p1').flush(person);
    await fixture.whenStable();
    el(fixture, 'part-2')!.click();
    await fixture.whenStable();
    const ask = vi.spyOn(window, 'confirm').mockReturnValue(false);
    el(fixture, 'reset')!.click();
    http.expectNone('/api/tax-returns/r1/reset');
    ask.mockReturnValue(true);
    el(fixture, 'reset')!.click();
    http.expectOne('/api/tax-returns/r1/reset').flush(view());
    http.expectOne('/api/tax-returns/r1').flush(view());
    ask.mockRestore();
  });
});
