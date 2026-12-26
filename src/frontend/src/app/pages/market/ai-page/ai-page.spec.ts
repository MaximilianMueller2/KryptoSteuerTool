import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AiView } from '../../../core/api/ai-api';
import { analysisOf } from '../testing';
import { AiPage } from './ai-page';

const view = (change: Partial<AiView> = {}): AiView => ({ hasKey: true, running: false, error: null, analyses: [], ...change });

describe('AiPage', () => {
  let fixture: ComponentFixture<AiPage>;
  let http: HttpTestingController;
  const root = () => fixture.nativeElement as HTMLElement;
  const find = <T extends HTMLElement>(id: string) => root().querySelector<T>(`[data-testid="${id}"]`);
  const at = (id: string) => find(id)?.textContent?.replace(/\s+/g, ' ');
  const answer = (v: AiView) => {
    http.expectOne('/api/ai').flush(v);
    fixture.detectChanges();
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AiPage);
    fixture.detectChanges();
  });

  afterEach(() => vi.useRealTimers());

  it('führt erst durch die Einrichtung und leert das Feld nach dem Speichern', async () => {
    answer(view({ hasKey: false }));
    await fixture.whenStable();
    expect(find('ai-start')).toBeNull();
    const field = find<HTMLInputElement>('ai-key')!;
    field.value = ' sk-ant-1 ';
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    find<HTMLButtonElement>('save-key')!.click();
    http.expectOne((r) => r.method === 'PUT' && r.body.key === 'sk-ant-1').flush({ detail: 'Nicht angenommen.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect(at('key-error')).toContain('Nicht angenommen.');

    find<HTMLButtonElement>('save-key')!.click();
    http.expectOne('/api/ai/key').flush(null);
    answer(view());
    expect(find('ai-key')).toBeNull();
    expect(find('ai-start')).not.toBeNull();
  });

  it('startet nur auf Knopfdruck und fragt nach, bis das Ergebnis da ist', () => {
    vi.useFakeTimers();
    answer(view());
    http.expectNone('/api/ai/analyses');
    find('ai-start')!.click();
    http.expectOne('/api/ai/analyses').flush(null);
    answer(view({ running: true }));
    expect(at('ai-running')).toContain('Die KI arbeitet');

    vi.advanceTimersByTime(5_000);
    answer(view({ analyses: [analysisOf()] }));
    expect(at('scenario-up')).toContain('40 %');
    expect(at('scenario-up')).toContain('Statistik: 36 %');
    expect(find('ai-news')!.querySelectorAll('a').length).toBe(1);
    expect(at('ai-news')).toContain('ohne geprüfte Quelle');
    expect(at('ai-latest')).toContain('etwa 0,42 $');
    vi.advanceTimersByTime(60_000);
    http.expectNone('/api/ai');
  });

  it('zeigt Fehler der Analyse, die Trefferquote und auf Wunsch den gesendeten Text', () => {
    answer(view({ error: 'Guthaben reicht nicht.', analyses: [analysisOf(), analysisOf({ id: 'a2', outcome: { direction: 'up', change: 12 } })] }));
    expect(at('ai-error')).toContain('Guthaben');
    expect(at('ai-record')).toContain('für 1 Analyse ');
    expect(at('ai-older')).toContain('so kam es');

    http.expectNone('/api/ai/input');
    const details = find<HTMLDetailsElement>('ai-input')!;
    details.open = true;
    details.dispatchEvent(new Event('toggle'));
    http.expectOne('/api/ai/input').flush({ instructions: 'Auftrag', input: 'Kursdaten' });
    fixture.detectChanges();
    expect(details.querySelector('pre')!.textContent).toContain('Kursdaten');
  });
});
