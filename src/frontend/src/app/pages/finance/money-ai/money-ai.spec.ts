import { ComponentFixture } from '@angular/core/testing';
import { AiConsent, MoneyAiInput, MoneyAiView, MoneyAnswer } from '../../../core/api/money-ai-api';
import { el, setup, text } from '../../../testing';
import { MoneyAi } from './money-ai';

const consent: AiConsent = { provider: 'claude', version: 1, givenAtUtc: '2026-12-29T10:00:00Z' };
const view = (extra: Partial<MoneyAiView> = {}): MoneyAiView => ({ providers: [{ id: 'claude', name: 'Claude', hasKey: true }, { id: 'gemini', name: 'Gemini', hasKey: false }], terms: 1, consent: null, running: false, error: null, answers: [], ...extra });
const input = (extra: Partial<MoneyAiInput> = {}): MoneyAiInput => ({ instructions: 'Auftrag', data: 'Einkommen: 2.300 €', mark: 'm1', refreshing: false, ...extra });
const answer: MoneyAnswer = { id: 'a1', atUtc: '2026-12-29T10:00:00Z', provider: 'claude', model: 'claude-x', question: 'Reicht es?', answer: 'Ja.', steps: ['Warte noch.'], missing: null, unproven: ['777 €'], costUsd: 0.03, sent: 'Damals gesendet' };

describe('Fragen an die KI', () => {
  async function open(v: MoneyAiView) {
    const { http, create } = setup(MoneyAi);
    const fixture = create();
    await fixture.whenStable();
    http.expectOne('/api/finance/ai').flush(v);
    await fixture.whenStable();
    return { http, fixture };
  }
  const click = async (f: ComponentFixture<unknown>, id: string, inner = '') => {
    (inner ? el(f, id)!.querySelector<HTMLElement>(inner)! : el(f, id)!).click();
    await f.whenStable();
  };
  const isOff = (f: ComponentFixture<unknown>, id: string) => (el(f, id) as HTMLButtonElement).disabled;

  it('ist ausgeschaltet, auch wenn schon ein Schlüssel da ist, und lädt dann nicht einmal die Zahlen', async () => {
    const { http, fixture } = await open(view());
    expect(text(fixture, 'money-ai-off')).toContain('Ausgeschaltet');
    expect(el(fixture, 'money-ai-question')).toBeNull();
    http.expectNone((r) => r.url.includes('input'));
    http.verify();
  });

  it('schaltet erst mit gewähltem Anbieter und eigenem Häkchen ein; nichts ist vorbelegt', async () => {
    const { http, fixture } = await open(view());
    await click(fixture, 'money-ai-decide');
    http.expectOne('/api/finance/ai/input').flush(input());
    await fixture.whenStable();
    const box = (id: string) => el(fixture, id)!.querySelector('input')!;
    expect([box('money-ai-agree').checked, box('money-ai-agree').disabled, isOff(fixture, 'money-ai-enable')]).toEqual([false, true, true]);
    // Vermögen und Geldanlage gehen nie hinaus, auch nicht auf Wunsch.
    expect(el(fixture, 'money-ai-wealth')).toBeNull();
    await click(fixture, 'money-ai-claude', 'button');
    expect(text(fixture, 'money-ai-keeps')).toContain('Anthropic');
    expect(isOff(fixture, 'money-ai-enable')).toBe(true);
    await click(fixture, 'money-ai-agree', 'input');
    expect(isOff(fixture, 'money-ai-enable')).toBe(false);

    // Ein anderer Empfänger: Die Zustimmung gilt nicht einfach weiter.
    await click(fixture, 'money-ai-gemini', 'button');
    expect(isOff(fixture, 'money-ai-enable')).toBe(true);
    http.expectNone('/api/finance/ai/consent');

    await click(fixture, 'money-ai-agree', 'input');
    await click(fixture, 'money-ai-enable');
    const put = http.expectOne('/api/finance/ai/consent');
    expect([put.request.method, put.request.body]).toEqual(['PUT', { provider: 'gemini', terms: 1, agreed: true }]);
  });

  it('lässt sich abbrechen, ohne etwas zu speichern', async () => {
    const { http, fixture } = await open(view());
    await click(fixture, 'money-ai-decide');
    http.expectOne('/api/finance/ai/input').flush(input());
    await click(fixture, 'money-ai-cancel');
    expect(el(fixture, 'money-ai-off')).not.toBeNull();
    http.verify();
  });

  it('zeigt vor dem Senden den genauen Text und schickt dessen Kennzeichen mit; haben sich die Zahlen geändert, bleibt die Frage stehen', async () => {
    const { http, fixture } = await open(view({ consent }));
    http.expectOne('/api/finance/ai/input').flush(input());
    await fixture.whenStable();
    expect((el(fixture, 'money-ai-input') as HTMLDetailsElement).open).toBe(true);
    expect(text(fixture, 'money-ai-data')).toContain('2.300 €');
    expect(isOff(fixture, 'money-ai-send')).toBe(true);
    await click(fixture, 'money-ai-example');
    await click(fixture, 'money-ai-send');
    const post = http.expectOne('/api/finance/ai/questions');
    expect(post.request.body).toEqual({ question: 'Kann ich mir ein Auto für 12.000 € leisten?', mark: 'm1' });
    post.flush({ detail: 'Deine Zahlen haben sich gerade geändert.' }, { status: 409, statusText: 'x' });
    http.expectOne('/api/finance/ai').flush(view({ consent }));
    http.expectOne('/api/finance/ai/input').flush(input({ data: 'Einkommen: 2.400 €', mark: 'm2' }));
    await fixture.whenStable();
    expect(text(fixture, 'money-ai-error')).toContain('geändert');
    expect((el(fixture, 'money-ai-question') as HTMLTextAreaElement).value).toContain('Auto');
    await click(fixture, 'money-ai-send');
    expect(http.expectOne('/api/finance/ai/questions').request.body.mark).toBe('m2');
  });

  it('fragt nach, bevor dieselbe Frage mit denselben Zahlen noch einmal Geld kostet', async () => {
    const { http, fixture } = await open(view({ consent, answers: [{ ...answer, question: 'kann ich mir ein Auto für 12.000 € leisten', sent: input().data }] }));
    http.expectOne('/api/finance/ai/input').flush(input());
    await fixture.whenStable();
    const ask = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await click(fixture, 'money-ai-example');
    await click(fixture, 'money-ai-send');
    http.expectNone('/api/finance/ai/questions');
    ask.mockReturnValue(true);
    await click(fixture, 'money-ai-send');
    http.expectOne('/api/finance/ai/questions');
    ask.mockRestore();
  });

  it('kennzeichnet selbst gerechnete Beträge und zeigt, was gesendet wurde', async () => {
    const { http, fixture } = await open(view({ consent, answers: [answer, { ...answer, id: 'a2', question: 'Früher?', unproven: [] }] }));
    http.expectOne('/api/finance/ai/input').flush(input());
    await fixture.whenStable();
    expect(text(fixture, 'answer-a1')).toContain('bitte nachprüfen: 777 €');
    expect(text(fixture, 'answer-a1')).toContain('Damals gesendet');
    expect(text(fixture, 'answer-a2')).not.toContain('nachprüfen');
    expect((el(fixture, 'money-ai-input') as HTMLDetailsElement).open).toBe(false);
  });

  it('widerruft nach Rückfrage; die Antworten bleiben', async () => {
    const { http, fixture } = await open(view({ consent, answers: [answer] }));
    http.expectOne('/api/finance/ai/input').flush(input());
    await fixture.whenStable();
    const ask = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    await click(fixture, 'money-ai-revoke');
    http.expectNone('/api/finance/ai/consent');
    await click(fixture, 'money-ai-revoke');
    const del = http.expectOne('/api/finance/ai/consent');
    expect(del.request.method).toBe('DELETE');
    del.flush(null);
    http.expectOne('/api/finance/ai').flush(view({ answers: [answer] }));
    await fixture.whenStable();
    expect(el(fixture, 'money-ai-off')).not.toBeNull();
    expect(el(fixture, 'answer-a1')).not.toBeNull();
    expect(ask).toHaveBeenCalledTimes(2);
    ask.mockRestore();
  });

  it('fragt ohne Schlüssel danach, statt senden zu lassen', async () => {
    const { http, fixture } = await open(view({ consent: { ...consent, provider: 'gemini' } }));
    http.expectOne('/api/finance/ai/input').flush(input());
    await fixture.whenStable();
    expect(el(fixture, 'ai-key')).not.toBeNull();
    expect(el(fixture, 'money-ai-send')).toBeNull();
  });
});
